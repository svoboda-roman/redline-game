using System.Collections.Generic;
using Redline.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Redline.Game
{
    /// <summary>
    /// The Replaced-style instrument-cluster HUD (design/ux/hud.md): thin orange line glyphs and
    /// pixel-terminal text sitting directly on the picture. No panels, brackets, fills or shadows.
    /// Everything is anchored to <see cref="LetterboxInfo.PictureRect"/> in HUD units (T = picture
    /// width / 480, LetterboxInfo.Texel): HP diamonds top-left, level/wave/foes top-right, chain + speed meter + tier +
    /// buffs bottom-left, banners centred, pickup toasts following the player. Text is rewritten only
    /// when its value changes (cached string tables) and styles only when they change, so a steady
    /// frame allocates nothing. Honours Reduced Motion and HUD Text Scale from <see cref="GameSettings"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// _hud = gameObject.AddComponent&lt;RedlineHud&gt;();
    /// _hud.Init(this);
    /// _hud.ShowPickup(OrbKind.Health);
    /// _hud.SetPaused(true);   // dim to 40 %
    /// </code>
    /// </example>
    /// <remarks>Added by <see cref="RedlineGame"/>. Main-thread only. Font: Departure Mono (SIL OFL 1.1, see Resources/Fonts).</remarks>
    public sealed class RedlineHud : MonoBehaviour
    {
        private const float M = 8f;          // safe margin in T
        private const float LevelTagSeconds = 3f;
        private const float ToastLife = 1.0f;
        private const float BuffBlinkBelow = 2f;
        private const int MarkerCount = 12;

        private RedlineGame _game;
        private PanelSettings _settings;
        private RedlineSim _shownSim;

        // layout state
        private VisualElement _pic;
        private float _texel;
        private int _scalePct;
        private Rect _picShown;
        private float _kShown;
        private readonly List<Label> _labels = new List<Label>(32);
        private readonly List<int> _labelT = new List<int>(32);
        private readonly List<System.Action> _relayout = new List<System.Action>(16);

        // zones
        private VisualElement _tl, _tr, _bl;

        // HP
        private VisualElement _hpRow, _hpHeart, _hpFrame, _hpGhost, _hpFill, _hpShine;
        private Texture2D _heartTex;
        private int _hpMax = -1;
        private int _shownHp = -1;
        private float _hpGhostValue;
        private int _hpFlashUntilFrame;
        private bool _hpBlinkOn = true;
        private float _shownHpFillPx = -1f, _shownGhostPx = -1f;

        // right column
        private Label _levelTag, _waveValue, _foesValue, _waveCaption, _foesCaption;
        private VisualElement _waveRow, _foesRow;
        // Endless: the run time under FOES. Story: the death counter (the only thing in the top-right column).
        private VisualElement _timeRow, _deathRow;
        // Endless score: SCORE / BEST rows, and the kill combo (streak towards the multiplier, with its time window).
        private VisualElement _scoreRow, _bestRow, _comboBox, _comboBar;
        private Label _scoreCaption, _scoreValue, _bestCaption, _bestValue, _comboLabel;
        private int _shownScore = -1, _shownBest = -1, _shownStreak = -1, _shownComboBarPx = -1, _comboFlashUntilFrame;
        private bool _shownScoreRows;
        private Label _timeCaption, _timeValue, _deathCaption, _deathValue;
        private int _shownSeconds = -1, _shownDeaths = -1;
        private bool? _shownStoryColumn;
        private float _levelAge = 99f;
        private int _shownLevelStep = -1;
        private int _shownWave = -1, _shownEnemies = -1;
        private int _foesFlashUntilFrame;

        // speed block
        private VisualElement _meterBox, _meterLine, _meterFill, _tick2, _tick3, _overRow, _overLine, _blade;
        private Label _tierNumeral, _speedValue, _overTag;
        private VisualElement[] _pips;
        private string[] _speedTexts;
        private float _overTop;
        private float _speedTextClock;
        private int _shownSpeed = -1, _shownTier = -1, _shownFillPx = -1, _shownOverPx = -1;
        private bool _shownOver;
        private int _tierFlashUntilFrame;
        private float _t2Frac, _t3Frac;

        // chain
        private VisualElement _chainBox, _chainDecay;
        private Label _chainLabel;
        private int _shownChain = -1, _shownDecayPx = -1;
        private int _chainFlashUntilFrame;
        private static readonly string[] ChainTexts = BuildNumbers("x", "", 100);

        // buffs
        private BuffChip _speedBuff, _hookBuff;
        private VisualElement _buffRow;

        // banner
        private VisualElement _bannerBox;
        private Label _banner, _subBanner, _prompt;
        private SimState _shownState = (SimState)(-1);
        private int _shownCountdown = -1, _shownBannerWave = -1;
        private bool _shownTraining;

        // toasts
        private Label[] _toasts;
        private float[] _toastAge;
        private string[] _toastTexts;
        private VisualElement[] _markers;

        /// <summary>The root element, exposed for screenshot tooling.</summary>
        public VisualElement Root { get; private set; }

        /// <summary>Builds the HUD for a game.</summary>
        public void Init(RedlineGame game)
        {
            if (_game != null) return;
            _game = game;
            var cfg = game.Sim.Config;
            BuildDocument();
            BuildZones();
            BuildHp(cfg);
            BuildRightColumn();
            BuildBottomLeft(cfg);
            BuildBanner();
            BuildToasts(cfg);
            BuildMarkers();
            BuildExtras();
            BuildDeathCard();
            BuildZoneTitle();
            BuildChapterCard();

            _overTop = Mathf.Max(cfg.airMaxSpeed, cfg.maxSpeed) * cfg.orbSpeedMultiplier;
            _speedTexts = new string[Mathf.CeilToInt(_overTop * 1.25f * 2f) + 1];
            for (int i = 0; i < _speedTexts.Length; i++) _speedTexts[i] = (i * 0.5f).ToString("0.0");
        }

        private bool _paused;

        /// <summary>Dims the whole HUD to 40 % while the game is paused (hud.md section 5); toast and level-tag ages freeze.</summary>
        public void SetPaused(bool paused)
        {
            _paused = paused;
            if (Root != null) Root.style.opacity = paused ? 0.4f : 1f;
        }

        // ------------------------------------------------------------------ building

        private void BuildDocument()
        {
            _settings = ScriptableObject.CreateInstance<PanelSettings>();
            _settings.name = "RedlinePanelSettings";
            _settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("RedlineTheme");
            _settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _settings.referenceResolution = new Vector2Int(1920, 1080);
            _settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _settings.match = 0.5f;

            var host = new GameObject("HUD");
            host.transform.SetParent(transform, false);
            host.SetActive(false);
            var doc = host.AddComponent<UIDocument>();
            doc.panelSettings = _settings;
            host.SetActive(true);

            Root = doc.rootVisualElement;
            Root.pickingMode = PickingMode.Ignore;
            Root.style.color = UiTheme.Orange;
            Root.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(UiTheme.Font));
        }

        private void BuildZones()
        {
            _pic = Abs(Root);
            _tl = Abs(_pic);
            _tr = Abs(_pic);
            _tr.style.alignItems = Align.FlexEnd;
            _bl = Abs(_pic);
            _bl.style.alignItems = Align.FlexStart;
            _relayout.Add(() =>
            {
                float m = M * _texel;
                _tl.style.left = m; _tl.style.top = m;
                _tr.style.right = m; _tr.style.top = m;
                _bl.style.left = m; _bl.style.bottom = m;
            });
        }

        /// <summary>HP bar: a pixel heart and a red bar with a dark outline (100-HP scale; the bar widens with max HP).</summary>
        private void BuildHp(RedlineConfig cfg)
        {
            _hpRow = new VisualElement { pickingMode = PickingMode.Ignore };
            // Row-reverse: the heart is the last child (drawn on top of the bar's end) but sits on the left.
            _hpRow.style.flexDirection = FlexDirection.RowReverse;
            _hpRow.style.alignItems = Align.Center;
            _hpRow.style.alignSelf = Align.FlexStart;
            _tl.Add(_hpRow);
            _heartTex = HeartTexture();
            _hpHeart = new VisualElement { pickingMode = PickingMode.Ignore };
            _hpHeart.style.backgroundImage = new StyleBackground(_heartTex);
            _hpFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            _hpFrame.style.backgroundColor = HpTrough;
            _hpFrame.style.overflow = Overflow.Hidden;
            _hpGhost = Abs(_hpFrame);
            _hpGhost.style.backgroundColor = HpGhost;
            _hpFill = Abs(_hpFrame);
            _hpFill.style.backgroundColor = HpRed;
            _hpShine = Abs(_hpFill);
            _hpShine.style.backgroundColor = HpShine;
            _hpRow.Add(_hpFrame);
            _hpRow.Add(_hpHeart);
            FillHp(cfg.playerMaxHp);
            _relayout.Add(LayoutHp);
        }

        private static readonly Color HpRed = new Color(0.86f, 0.09f, 0.17f), HpShine = new Color(0.98f, 0.42f, 0.45f),
            HpTrough = new Color(0.22f, 0.05f, 0.08f), HpGhost = new Color(0.98f, 0.86f, 0.86f), HpOutline = new Color(0.07f, 0.04f, 0.05f);

        /// <summary>Bar width in texels for a max HP (100 HP = 64 texels, capped so upgrades never run off-screen).</summary>
        private static float HpBarTexels(int maxHp) => Mathf.Clamp(maxHp * 0.64f, 40f, 112f);

        /// <summary>Max HP changes between runs (upgrades, perks): re-measure the bar.</summary>
        private void FillHp(int maxHp)
        {
            _hpMax = Mathf.Max(1, maxHp);
            _shownHp = -1;
            _hpGhostValue = -1f;
            if (_texel > 0f) LayoutHp();
        }

        private void LayoutHp()
        {
            float t = _texel;
            _hpHeart.style.width = Mathf.Round(11f * t); _hpHeart.style.height = Mathf.Round(10f * t);
            _hpHeart.style.marginRight = Mathf.Round(-3f * t);   // the heart overlaps the bar's left end, as in the art
            float w = Mathf.Round(HpBarTexels(_hpMax) * t), h = Mathf.Round(6f * t), b = Mathf.Max(1f, Mathf.Round(t));
            _hpFrame.style.width = w; _hpFrame.style.height = h;
            _hpFrame.style.borderTopWidth = b; _hpFrame.style.borderBottomWidth = b;
            _hpFrame.style.borderLeftWidth = b; _hpFrame.style.borderRightWidth = b;
            _hpFrame.style.borderTopColor = HpOutline; _hpFrame.style.borderBottomColor = HpOutline;
            _hpFrame.style.borderLeftColor = HpOutline; _hpFrame.style.borderRightColor = HpOutline;
            float r = Mathf.Round(2f * t);
            _hpFrame.style.borderTopRightRadius = r; _hpFrame.style.borderBottomRightRadius = r;
            _hpFrame.style.borderTopLeftRadius = Mathf.Round(t); _hpFrame.style.borderBottomLeftRadius = Mathf.Round(t);
            float inner = h - 2f * b;
            _hpGhost.style.top = 0; _hpGhost.style.height = inner;
            _hpFill.style.top = 0; _hpFill.style.height = inner;
            _hpShine.style.top = 0; _hpShine.style.left = 0; _hpShine.style.right = 0; _hpShine.style.height = Mathf.Max(1f, Mathf.Round(t));
            _shownHp = -1; _shownHpFillPx = -1f; _shownGhostPx = -1f;   // restyle
        }

        /// <summary>11x10 pixel heart: dark outline, red body, darker bottom, a white glint (point sampled).</summary>
        private static Texture2D HeartTexture()
        {
            string[] rows =
            {
                ".ooo...ooo.",
                "oRRRo.oRRRo",
                "oRWWRoRRRRo",
                "oRWRRRRRRRo",
                "oRRRRRRRRRo",
                ".oRRRRRRRo.",
                "..oDRRRDo..",
                "...oDRDo...",
                "....oDo....",
                ".....o.....",
            };
            int w = rows[0].Length, h = rows.Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "HudHeart" };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = rows[h - 1 - y][x];
                tex.SetPixel(x, y, c == 'o' ? HpOutline : c == 'R' ? HpRed : c == 'W' ? new Color(1f, 0.82f, 0.84f)
                    : c == 'D' ? new Color(0.62f, 0.05f, 0.12f) : Color.clear);
            }
            tex.Apply(false);
            return tex;
        }

        private void BuildRightColumn()
        {
            _levelTag = Lbl("", 8, UiTheme.Dim);
            _tr.Add(_levelTag);
            _waveRow = RowOf(_tr, Justify.FlexEnd);
            _waveCaption = Lbl("WAVE", 8, UiTheme.Orange);
            _waveRow.Add(_waveCaption);
            _waveValue = Lbl("1/1", 12, UiTheme.Bone);
            _waveRow.Add(_waveValue);
            _foesRow = RowOf(_tr, Justify.FlexEnd);
            _foesCaption = Lbl("FOES", 8, UiTheme.Orange);
            _foesRow.Add(_foesCaption);
            _relayout.Add(() =>
            {
                _waveCaption.style.marginRight = 3f * _texel;
                _foesCaption.style.marginRight = 3f * _texel;
                _foesRow.style.marginTop = _texel;
            });
            _foesValue = Lbl("0", 12, UiTheme.Bone);
            _foesRow.Add(_foesValue);
            _timeRow = RowOf(_tr, Justify.FlexEnd);
            _timeCaption = Lbl("TIME", 8, UiTheme.Orange);
            _timeRow.Add(_timeCaption);
            _timeValue = Lbl("0:00", 12, UiTheme.Bone);
            _timeRow.Add(_timeValue);
            _deathRow = RowOf(_tr, Justify.FlexEnd);
            _deathCaption = Lbl("DEATHS", 8, UiTheme.Orange);
            _deathRow.Add(_deathCaption);
            _deathValue = Lbl("0", 12, UiTheme.Bone);
            _deathRow.Add(_deathValue);
            _scoreRow = RowOf(_tr, Justify.FlexEnd);
            _scoreCaption = Lbl("SCORE", 8, UiTheme.Orange);
            _scoreRow.Add(_scoreCaption);
            _scoreValue = Lbl("0", 12, UiTheme.Bone);
            _scoreRow.Add(_scoreValue);
            _bestRow = RowOf(_tr, Justify.FlexEnd);
            _bestCaption = Lbl("BEST", 8, UiTheme.Dim);
            _bestRow.Add(_bestCaption);
            _bestValue = Lbl("0", 8, UiTheme.Dim);
            _bestRow.Add(_bestValue);
            _comboBox = new VisualElement { pickingMode = PickingMode.Ignore };
            _comboBox.style.alignItems = Align.FlexEnd;
            _comboLabel = Lbl("", 12, UiTheme.Bone);
            _comboBox.Add(_comboLabel);
            _comboBar = new VisualElement { pickingMode = PickingMode.Ignore };
            _comboBar.style.backgroundColor = UiTheme.Orange;
            _comboBox.Add(_comboBar);
            _comboBox.style.display = DisplayStyle.None;
            _tr.Add(_comboBox);
            _scoreRow.style.display = DisplayStyle.None;   // UpdateScore shows them in endless runs
            _bestRow.style.display = DisplayStyle.None;
            _relayout.Add(() =>
            {
                _timeCaption.style.marginRight = 3f * _texel;
                _deathCaption.style.marginRight = 3f * _texel;
                _timeRow.style.marginTop = _texel;
                _scoreCaption.style.marginRight = 3f * _texel;
                _bestCaption.style.marginRight = 3f * _texel;
                _scoreRow.style.marginTop = 3f * _texel;
                _comboBox.style.marginTop = 2f * _texel;
                _comboBar.style.height = Mathf.Max(1f, Mathf.Round(_texel));
            });
        }

        /// <summary>Endless only: score, best and the kill combo ("STREAK 5/8" until the multiplier starts, then "x2 COMBO").</summary>
        private void UpdateScore(RedlineSim sim)
        {
            bool show = sim.Endless && !sim.StoryMode;   // story levels run random waves too, but do not score
            if (show != _shownScoreRows)
            {
                _shownScoreRows = show;
                var d = show ? DisplayStyle.Flex : DisplayStyle.None;
                _scoreRow.style.display = d;
                _bestRow.style.display = d;
                if (!show) { _comboBox.style.display = DisplayStyle.None; _shownStreak = -1; }
            }
            if (!show) return;
            var score = sim.Score;
            if (score.Score != _shownScore)
            {
                _shownScore = score.Score;
                _scoreValue.text = FormatScore(score.Score);
            }
            int best = Mathf.Max(_game.HighScore, score.Score);
            if (best != _shownBest)
            {
                _shownBest = best;
                _bestValue.text = FormatScore(best);
            }
            int streak = score.Streak;
            if (streak != _shownStreak)
            {
                if (streak > _shownStreak && streak > 0) _comboFlashUntilFrame = Time.frameCount + (UiTheme.ReducedMotion ? 1 : 3);
                _shownStreak = streak;
                _comboBox.style.display = streak > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (streak > 0)
                {
                    int mult = score.Multiplier;
                    int step = Mathf.Max(1, sim.Config.scoreComboKillsPerStep);
                    _comboLabel.text = mult > 1 ? "x" + mult + " COMBO" : "STREAK " + streak + "/" + step;
                    _comboBar.style.backgroundColor = mult > 1 ? UiTheme.BloodBright : UiTheme.Orange;
                }
            }
            if (streak <= 0) return;
            var c = Time.frameCount < _comboFlashUntilFrame ? Color.white : score.Multiplier > 1 ? UiTheme.BloodBright : UiTheme.Bone;
            if (_comboLabel.resolvedStyle.color != c) _comboLabel.style.color = c;
            int px = Mathf.RoundToInt(Mathf.Clamp01(score.StreakTimer / sim.Config.scoreComboWindow) * 32f * _texel);
            if (px != _shownComboBarPx) { _shownComboBarPx = px; _comboBar.style.width = px; }
        }

        /// <summary>Score with thin spaces between thousands: 12350 -> "12 350".</summary>
        public static string FormatScore(int score) =>
            score.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');

        private void BindLevel(RedlineSim sim)
        {
            _shownSim = sim;
            if (_hpMax != sim.Config.playerMaxHp) FillHp(sim.Config.playerMaxHp);
            _shownWave = -1; _shownEnemies = -1; _shownBannerWave = -1; _shownSeconds = -1; _shownDeaths = -1;
            _shownScore = -1; _shownBest = -1; _shownStreak = -1; _shownComboBarPx = -1; _shownScoreRows = !(sim.Endless && !sim.StoryMode);   // the opposite of what UpdateScore wants, so it sets the rows once
            _shownState = (SimState)(-1);
            _shownHp = -1;
            _levelAge = 0f; _shownLevelStep = -1;
            _levelTag.text = "LEVEL " + _game.LevelNumber + "/" + _game.LevelCount + " " + _game.LevelName.ToUpperInvariant();
            _t2Frac = Mathf.Clamp01(sim.Config.tier2Speed / sim.Config.maxSpeed);
            _t3Frac = Mathf.Clamp01(sim.Config.tier3Speed / sim.Config.maxSpeed);
            _tick2.style.left = Length.Percent(_t2Frac * 100f);
            _tick3.style.left = Length.Percent(_t3Frac * 100f);
        }

        private void BuildBottomLeft(RedlineConfig cfg)
        {
            // chain on top
            _chainBox = new VisualElement { pickingMode = PickingMode.Ignore };
            _chainLabel = Lbl("", 12, UiTheme.Bone);
            _chainBox.Add(_chainLabel);
            _chainDecay = new VisualElement { pickingMode = PickingMode.Ignore };
            _chainDecay.style.backgroundColor = UiTheme.Orange;
            _chainBox.Add(_chainDecay);
            _chainBox.style.display = DisplayStyle.None;
            _bl.Add(_chainBox);

            // meter row: tier numeral, meter, pips
            var meterRow = RowOf(_bl, Justify.FlexStart);
            _tierNumeral = Lbl("1", 12, UiTheme.Tier[0]);
            meterRow.Add(_tierNumeral);
            _blade = new VisualElement { pickingMode = PickingMode.Ignore };
            _blade.style.backgroundColor = UiTheme.Tier[2];
            _blade.style.rotate = new StyleRotate(new Rotate(45f));
            _blade.style.display = DisplayStyle.None;
            meterRow.Add(_blade);
            _meterBox = new VisualElement { pickingMode = PickingMode.Ignore };
            meterRow.Add(_meterBox);
            _meterLine = Abs(_meterBox);
            _meterLine.style.backgroundColor = UiTheme.WithAlpha(UiTheme.Orange, 0.3f);
            _meterFill = Abs(_meterBox);
            _meterFill.style.backgroundColor = UiTheme.Tier[0];
            _tick2 = Abs(_meterBox); _tick2.style.backgroundColor = UiTheme.Orange;
            _tick3 = Abs(_meterBox); _tick3.style.backgroundColor = UiTheme.Orange;
            var pipRow = RowOf(meterRow, Justify.FlexStart);
            _pips = new VisualElement[3];
            for (int i = 0; i < 3; i++)
            {
                var p = new VisualElement { pickingMode = PickingMode.Ignore };
                pipRow.Add(p);
                _pips[i] = p;
            }
            _pipRow = pipRow;

            // overspeed strip under the meter
            _overRow = RowOf(_bl, Justify.FlexStart);
            _overLine = new VisualElement { pickingMode = PickingMode.Ignore };
            _overLine.style.backgroundColor = UiTheme.Orange;
            _overRow.Add(_overLine);
            _overTag = Lbl("OVER", 8, UiTheme.Orange);
            _overRow.Add(_overTag);
            _overRow.style.display = DisplayStyle.None;

            // value + buffs
            _buffRow = RowOf(_bl, Justify.FlexStart);
            _speedValue = Lbl("0.0", 12, UiTheme.Bone);
            _buffRow.Add(_speedValue);
            _speedBuff = new BuffChip(this, BuffGlyph.Chevron, cfg.orbSpeedDuration);
            _hookBuff = new BuffChip(this, BuffGlyph.Ring, cfg.orbHookDuration);
            _buffRow.Add(_speedBuff.Root);
            _buffRow.Add(_hookBuff.Root);

            _relayout.Add(LayoutBottomLeft);
        }

        private VisualElement _pipRow;

        private void LayoutBottomLeft()
        {
            float t = _texel;
            _chainBox.style.marginBottom = 2f * t;
            _chainDecay.style.height = t;
            _chainDecay.style.width = 24f * t;
            _tierNumeral.style.marginRight = 3f * t;
            _tierNumeral.style.minWidth = 8f * t;
            _meterBox.style.width = 80f * t;
            _meterBox.style.height = 6f * t;
            _meterLine.style.left = 0; _meterLine.style.right = 0;
            _meterLine.style.top = 2f * t; _meterLine.style.height = 2f * t;
            _meterFill.style.left = 0; _meterFill.style.top = 2f * t; _meterFill.style.height = 2f * t;
            _shownFillPx = -1;
            _tick2.style.top = t; _tick2.style.height = 4f * t; _tick2.style.width = t;
            _tick3.style.top = t; _tick3.style.height = 4f * t; _tick3.style.width = t;
            _blade.style.width = t; _blade.style.height = 6f * t;
            _blade.style.marginRight = 3f * t; _blade.style.marginLeft = 2f * t;
            _pipRow.style.marginLeft = 3f * t;
            for (int i = 0; i < 3; i++)
            {
                _pips[i].style.width = 4f * t; _pips[i].style.height = 4f * t;
                _pips[i].style.marginRight = 2f * t;
                Border(_pips[i], t);
            }
            _shownTier = -1;
            _overRow.style.marginTop = t;
            _overLine.style.height = t;
            _overTag.style.marginLeft = 2f * t;
            _shownOverPx = -1;
            _buffRow.style.marginTop = 2f * t;
            _speedBuff.Layout(t);
            _hookBuff.Layout(t);
        }

        private void BuildBanner()
        {
            _bannerBox = new VisualElement { pickingMode = PickingMode.Ignore };
            _bannerBox.style.position = Position.Absolute;
            _bannerBox.style.left = 0; _bannerBox.style.right = 0;
            _bannerBox.style.alignItems = Align.Center;
            _pic.Add(_bannerBox);
            _banner = Lbl("", 16, UiTheme.Bone);
            _banner.style.unityTextAlign = TextAnchor.MiddleCenter;
            _bannerBox.Add(_banner);
            _subBanner = Lbl("", 8, UiTheme.Orange);
            _subBanner.style.unityTextAlign = TextAnchor.MiddleCenter;
            _bannerBox.Add(_subBanner);
            _prompt = Lbl("", 8, UiTheme.Bone);
            _prompt.style.unityTextAlign = TextAnchor.MiddleCenter;
            _bannerBox.Add(_prompt);
            _bannerBox.style.display = DisplayStyle.None;
            _relayout.Add(() =>
            {
                _bannerBox.style.top = Length.Percent(_deathHeld ? 55f : 36f);
                _subBanner.style.marginTop = 4f * _texel;
                _prompt.style.marginTop = 4f * _texel;
            });
        }

        private void BuildToasts(RedlineConfig cfg)
        {
            _toastTexts = new string[3];
            _toastTexts[(int)OrbKind.Health] = "+" + cfg.orbHealAmount + " HP";
            _toastTexts[(int)OrbKind.Speed] = "> SPEED";
            _toastTexts[(int)OrbKind.Hook] = "O HOOK";
            _toasts = new Label[3];
            _toastAge = new[] { 99f, 99f, 99f };
            for (int i = 0; i < 3; i++)
            {
                var l = Lbl(_toastTexts[i], 8, UiTheme.Orange);
                l.style.position = Position.Absolute;
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.style.display = DisplayStyle.None;
                Root.Add(l);
                _toasts[i] = l;
            }
        }

        /// <summary>Shows the pickup toast (glyph + word) above the player; the same kind within 0.5 s merges into one.</summary>
        public void ShowPickup(OrbKind kind)
        {
            if (_toasts == null) return;
            int i = (int)kind;
            _toasts[i].style.display = DisplayStyle.Flex;
            if (_toastAge[i] > 0.5f || _toastAge[i] >= ToastLife) _toastAge[i] = 0f;
        }

        private void UpdateToasts(RedlineSim sim, float dt, float k)
        {
            var cam = _game.Camera;
            float w = Root.resolvedStyle.width, h = Root.resolvedStyle.height;
            bool rm = UiTheme.ReducedMotion;
            for (int i = 0; i < 3; i++)
            {
                if (_toastAge[i] >= ToastLife) continue;
                _toastAge[i] += dt;
                if (_toastAge[i] >= ToastLife) { _toasts[i].style.display = DisplayStyle.None; continue; }
                if (cam == null || float.IsNaN(w) || w <= 0f) continue;
                var p = sim.Player;
                var vp = cam.WorldToViewportPoint(_game.ToDraw(new Vector2(p.X, p.MaxY + 0.6f)));
                int step = rm ? 0 : Mathf.Min(3, (int)(_toastAge[i] / ToastLife * 4f)); // 3-step rise of 4 T
                _toasts[i].style.left = vp.x * w - 20f * _texel;
                _toasts[i].style.width = 40f * _texel;
                _toasts[i].style.top = (1f - vp.y) * h - 6f * _texel - step * (4f * _texel / 3f) - i * 10f * _texel;
                // vanish in the last 2 frames' worth of time
                _toasts[i].style.opacity = _toastAge[i] > ToastLife - 0.033f ? 0f : 1f;
            }
        }

        private void BuildMarkers()
        {
            _markers = new VisualElement[MarkerCount];
            for (int i = 0; i < MarkerCount; i++)
            {
                var m = new VisualElement { pickingMode = PickingMode.Ignore };
                m.style.position = Position.Absolute;
                m.style.rotate = new StyleRotate(new Rotate(45f));
                m.style.display = DisplayStyle.None;
                Root.Add(m);
                _markers[i] = m;
            }
            _relayout.Add(() =>
            {
                for (int i = 0; i < MarkerCount; i++)
                {
                    _markers[i].style.width = 4f * _texel; _markers[i].style.height = 4f * _texel;
                    Border(_markers[i], _texel);
                    SetBorderColor(_markers[i], UiTheme.Bone);
                }
            });
        }

        private void UpdateMarkers(RedlineSim sim, float k)
        {
            var cam = _game.Camera;
            float w = Root.resolvedStyle.width, h = Root.resolvedStyle.height;
            int used = 0;
            if (cam != null && !float.IsNaN(w) && w > 0f && (sim.State == SimState.Fighting || sim.State == SimState.Training || sim.State == SimState.Story))
            {
                float m = M * _texel;
                float top = _picShown.y + m, bottom = _picShown.yMax - m;
                var view = LetterboxInfo.ViewportRectIn(w, h);   // the world camera's viewport (integer upscale, bars)
                var enemies = sim.Enemies;                        // by index: foreach over IReadOnlyList boxes the enumerator
                for (int i = 0; i < enemies.Count; i++)
                {
                    var e = enemies[i];
                    if (used >= MarkerCount) break;
                    if (!e.Alive) continue;
                    var vp = cam.WorldToViewportPoint(_game.ToDraw(new Vector2(e.Center.X, e.Center.Y)));
                    if (vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f) continue;
                    var mk = _markers[used++];
                    mk.style.display = DisplayStyle.Flex;
                    mk.style.left = Mathf.Clamp(view.x + vp.x * view.width, _picShown.x + m, _picShown.xMax - m) - 2f * _texel;
                    mk.style.top = Mathf.Clamp(view.y + (1f - vp.y) * view.height, top, bottom) - 2f * _texel;
                }
            }
            for (int i = used; i < MarkerCount; i++)
                if (_markers[i].resolvedStyle.display != DisplayStyle.None) _markers[i].style.display = DisplayStyle.None;
        }

        // ------------------------------------------------------------------ per frame

        private void LateUpdate()
        {
            if (_game == null || _meterFill == null) return;
            float pw = Root.resolvedStyle.width;
            if (float.IsNaN(pw) || pw <= 0f || Screen.width <= 0) return;
            float k = pw / Screen.width;
            UpdateLayout(k);
            var sim = _game.Sim;
            // Toast and level-tag ages (and the 10 Hz speed readout) stand still while paused or behind the menu.
            bool frozen = _paused || Root.style.display.value == DisplayStyle.None;
            float dt = frozen ? 0f : Time.unscaledDeltaTime;
            if (sim != _shownSim) BindLevel(sim);

            var state = sim.State;
            bool training = state == SimState.Training || state == SimState.Story;   // story: no wave counter, foes or challenges either
            bool ended = state == SimState.GameOver || state == SimState.Victory;
            bool breakState = state == SimState.WaveBreak;
            ShowZones(training, ended, breakState);
            bool story = state == SimState.Story;
            if (!ended && story)
            {
                ShowStoryColumn(true);
                if (_tr.resolvedStyle.display == DisplayStyle.None) _tr.style.display = DisplayStyle.Flex;   // ShowZones hides it for "training"
                UpdateDeaths();
            }
            else if (!training) ShowStoryColumn(false);

            if (!ended)
            {
                UpdateSpeed(sim, dt);
                UpdateBuffs(sim);
                UpdateHp(sim);
                UpdateChain(sim);
                if (!training)
                {
                    UpdateRight(sim, dt);
                    UpdateScore(sim);
                }
            }
            UpdateToasts(sim, dt, k);
            if (!training) UpdateBanner(sim); else if (!_shownTraining || _bannerBox.resolvedStyle.display != DisplayStyle.None) HideBanner();
            _shownTraining = training;
            UpdateMarkers(sim, k);
            UpdateCallout(dt);
            UpdateDeathCard(dt);
            UpdateChapterCard(dt);
            UpdateZoneTitle(dt);
        }

        private bool _zonesInit;
        private bool _zTraining, _zEnded, _zBreak;

        private void ShowZones(bool training, bool ended, bool breakState)
        {
            if (_zonesInit && training == _zTraining && ended == _zEnded && breakState == _zBreak) return;
            _zonesInit = true; _zTraining = training; _zEnded = ended; _zBreak = breakState;
            _tl.style.display = ended ? DisplayStyle.None : DisplayStyle.Flex;
            _bl.style.display = ended ? DisplayStyle.None : DisplayStyle.Flex;
            _tr.style.display = ended || training ? DisplayStyle.None : DisplayStyle.Flex;
            _tr.style.opacity = breakState ? 0.5f : 1f;
            if (breakState) { _chainBox.style.display = DisplayStyle.None; _shownChain = -1; }
        }

        private void UpdateLayout(float k)
        {
            // Picture rect in panel units (proportional to the screen, so a capture render texture of a
            // different aspect still lines up).
            var rect = LetterboxInfo.PictureRectIn(Root.resolvedStyle.width, Root.resolvedStyle.height);
            int scale = UiTheme.HudTextScale;
            float texel = LetterboxInfo.Texel(rect.width);
            if (texel == _texel && scale == _scalePct && rect == _picShown) return;
            _texel = texel; _scalePct = scale; _picShown = rect; _kShown = k;
            _pic.style.left = rect.x; _pic.style.top = rect.y;
            _pic.style.width = rect.width; _pic.style.height = rect.height;
            for (int i = 0; i < _labels.Count; i++)
                _labels[i].style.fontSize = LetterboxInfo.FontPx(_labelT[i], texel, scale);
            for (int i = 0; i < _relayout.Count; i++) _relayout[i]();
        }

        private void UpdateSpeed(RedlineSim sim, float dt)
        {
            var p = sim.Player;
            int tier = Mathf.Clamp(sim.PlayerTier, 1, 3);
            float speed = Mathf.Abs(p.Vx);
            // The fill tracks speed directly (no lerp); rewrite only when the pixel width changes.
            int fillPx = Mathf.RoundToInt(CombatRules.SpeedFraction(p.Vx, sim.Config) * 80f * _texel);
            if (fillPx != _shownFillPx)
            {
                _shownFillPx = fillPx;
                _meterFill.style.width = fillPx;
            }
            // Speed value at 10 Hz.
            _speedTextClock += dt;
            if (_speedTextClock >= 0.1f)
            {
                _speedTextClock = 0f;
                int half = Mathf.Clamp(Mathf.RoundToInt(speed * 2f), 0, _speedTexts.Length - 1);
                if (half != _shownSpeed) { _shownSpeed = half; _speedValue.text = _speedTexts[half]; }
            }
            // Overspeed: 1 T line beyond the max mark + OVER.
            float cap = sim.Config.maxSpeed;
            bool over = speed > cap + 0.05f;
            if (over != _shownOver)
            {
                _shownOver = over;
                _overRow.style.display = over ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (over)
            {
                int px = Mathf.RoundToInt(Mathf.Clamp01((speed - cap) / Mathf.Max(0.01f, _overTop - cap)) * 20f * _texel);
                if (px != _shownOverPx) { _shownOverPx = px; _overLine.style.width = px + 1f; }
            }
            if (tier != _shownTier)
            {
                bool first = _shownTier < 0;
                _shownTier = tier;
                var c = UiTheme.Tier[tier - 1];
                _meterFill.style.backgroundColor = c;
                _tierNumeral.text = TierTexts[tier - 1];
                for (int i = 0; i < 3; i++)
                {
                    bool lit = i < tier;
                    _pips[i].style.backgroundColor = lit ? c : Color.clear;
                    SetBorderColor(_pips[i], lit ? c : UiTheme.Faint);
                }
                _blade.style.display = tier == 3 ? DisplayStyle.Flex : DisplayStyle.None;
                if (!first) _tierFlashUntilFrame = Time.frameCount + (UiTheme.ReducedMotion ? 1 : 3);
            }
            bool flash = Time.frameCount < _tierFlashUntilFrame;
            var nc = flash ? UiTheme.Bone : UiTheme.Tier[tier - 1];
            if (flash && UiTheme.ReducedMotion) nc = Color.Lerp(UiTheme.Tier[tier - 1], UiTheme.Bone, 0.5f);
            if (_tierNumeral.resolvedStyle.color != nc) _tierNumeral.style.color = nc;
        }

        private static readonly string[] TierTexts = { "1", "2", "3" };

        private void UpdateBuffs(RedlineSim sim)
        {
            _speedBuff.Update(sim.Player.SpeedBuffTimer);
            _hookBuff.Update(sim.Player.HookBuffTimer);
        }

        private void UpdateHp(RedlineSim sim)
        {
            if (_hpMax != sim.Config.playerMaxHp) FillHp(sim.Config.playerMaxHp);
            int hp = Mathf.Clamp(sim.Player.Hp, 0, _hpMax);
            bool rm = UiTheme.ReducedMotion;
            bool low = hp > 0 && hp * 3 <= _hpMax;                                   // a third or less: the heart blinks
            bool blinkOn = rm || !low || ((int)(Time.unscaledTime * 4f) & 1) == 0;  // 2 Hz, stepped
            if (hp < _shownHp && _shownHp > 0) _hpFlashUntilFrame = Time.frameCount + (rm ? 1 : 4);
            bool flashing = Time.frameCount < _hpFlashUntilFrame;
            // The ghost (pale) segment shows the HP just lost and drains after it; heals snap it up.
            if (_hpGhostValue < hp || rm) _hpGhostValue = hp;
            else _hpGhostValue = Mathf.MoveTowards(_hpGhostValue, hp, _hpMax * 0.6f * Time.unscaledDeltaTime);
            _shownHp = hp;
            float inner = Mathf.Max(0f, Mathf.Round(HpBarTexels(_hpMax) * _texel) - 2f * Mathf.Max(1f, Mathf.Round(_texel)));
            float fillPx = Mathf.Round(inner * hp / _hpMax), ghostPx = Mathf.Round(inner * _hpGhostValue / _hpMax);
            if (fillPx != _shownHpFillPx) { _shownHpFillPx = fillPx; _hpFill.style.width = fillPx; }
            if (ghostPx != _shownGhostPx) { _shownGhostPx = ghostPx; _hpGhost.style.width = ghostPx; }
            var fillCol = flashing ? Color.white : HpRed;
            if (_hpFill.resolvedStyle.backgroundColor != fillCol) _hpFill.style.backgroundColor = fillCol;
            if (blinkOn != _hpBlinkOn)
            {
                _hpBlinkOn = blinkOn;
                _hpHeart.style.opacity = blinkOn ? 1f : 0.25f;
            }
        }

        private void UpdateChain(RedlineSim sim)
        {
            var p = sim.Player;
            int chain = p.Chain >= 2 ? p.Chain : 0;
            if (chain != _shownChain)
            {
                if (chain > _shownChain && chain >= 2) _chainFlashUntilFrame = Time.frameCount + (UiTheme.ReducedMotion ? 1 : 2);
                _shownChain = chain;
                _chainBox.style.display = chain >= 2 ? DisplayStyle.Flex : DisplayStyle.None;
                if (chain >= 2) _chainLabel.text = chain < ChainTexts.Length ? ChainTexts[chain] : "x" + chain;
            }
            if (chain < 2) return;
            var c = Time.frameCount < _chainFlashUntilFrame ? Color.white : UiTheme.Bone;
            if (_chainLabel.resolvedStyle.color != c) _chainLabel.style.color = c;
            int px = Mathf.RoundToInt(Mathf.Clamp01(p.ChainTimer / sim.Config.chainWindow) * 24f * _texel);
            if (px != _shownDecayPx) { _shownDecayPx = px; _chainDecay.style.width = px; }
        }

        private void UpdateRight(RedlineSim sim, float dt)
        {
            // Level tag: 3 s, then a 3-step fade (hard cut under Reduced Motion).
            if (_levelAge < LevelTagSeconds + 0.6f)
            {
                _levelAge += dt;
                int step = _levelAge < LevelTagSeconds ? 0 : UiTheme.ReducedMotion ? 4 : Mathf.Min(4, 1 + (int)((_levelAge - LevelTagSeconds) / 0.2f));
                if (step != _shownLevelStep)
                {
                    _shownLevelStep = step;
                    _levelTag.style.opacity = step == 0 ? 1f : step >= 4 ? 0f : 1f - step * 0.25f;
                    _levelTag.style.display = step >= 4 ? DisplayStyle.None : DisplayStyle.Flex;
                }
            }
            if (sim.CurrentWave != _shownWave || sim.State == SimState.Victory)
            {
                _shownWave = sim.CurrentWave;
                _waveValue.text = sim.Endless ? sim.CurrentWave.ToString() : sim.CurrentWave + "/" + sim.WaveCount;
            }
            if (sim.EnemiesAlive != _shownEnemies)
            {
                if (_shownEnemies >= 0) _foesFlashUntilFrame = Time.frameCount + (UiTheme.ReducedMotion ? 1 : 2);
                _shownEnemies = sim.EnemiesAlive;
                _foesValue.text = EnemyTexts[Mathf.Clamp(sim.EnemiesAlive, 0, EnemyTexts.Length - 1)];
            }
            var c = Time.frameCount < _foesFlashUntilFrame ? Color.white : UiTheme.Bone;
            if (_foesValue.resolvedStyle.color != c) _foesValue.style.color = c;
            int secs = Mathf.FloorToInt(sim.Elapsed);
            if (secs != _shownSeconds)
            {
                _shownSeconds = secs;
                _timeValue.text = RunClock.Format(secs);
            }
        }

        /// <summary>Story: the top-right column shows only DEATHS; otherwise wave, foes and time.</summary>
        private void ShowStoryColumn(bool story)
        {
            if (_shownStoryColumn == story) return;
            _shownStoryColumn = story;
            var on = story ? DisplayStyle.None : DisplayStyle.Flex;
            if (story) _levelTag.style.display = DisplayStyle.None;
            _waveRow.style.display = on;
            _foesRow.style.display = on;
            _timeRow.style.display = on;
            _deathRow.style.display = story ? DisplayStyle.Flex : DisplayStyle.None;
            if (story)
            {
                // no score in the story (UpdateScore does not run there)
                _scoreRow.style.display = DisplayStyle.None;
                _bestRow.style.display = DisplayStyle.None;
                _comboBox.style.display = DisplayStyle.None;
                _shownScoreRows = false;
                _shownStreak = -1;
            }
            // the endless challenges are not part of the story
            if (_objectives != null) _objectives.style.display = story || string.IsNullOrEmpty(_objectives.text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void UpdateDeaths()
        {
            int d = _game.StoryDeaths;
            if (d == _shownDeaths) return;
            _shownDeaths = d;
            _deathValue.text = d.ToString();
        }

        private static readonly string[] EnemyTexts = BuildNumbers("", "", 100);

        private void UpdateBanner(RedlineSim sim)
        {
            bool stale = sim.State == SimState.WaveBreak && sim.CurrentWave != _shownBannerWave;
            if (sim.State != _shownState || stale) ShowBanner(sim);
            if (sim.State == SimState.WaveBreak)
            {
                int countdown = Mathf.Max(1, Mathf.CeilToInt(sim.BreakTimer));
                if (countdown != _shownCountdown)
                {
                    _shownCountdown = countdown;
                    _banner.text = (!sim.Endless && sim.CurrentWave == sim.WaveCount ? "FINAL WAVE - " : "GET READY - ") + countdown;
                }
            }
            if (_prompt.text.Length > 0)
            {
                // Stepped 1 Hz blink; steady under Reduced Motion.
                bool on = UiTheme.ReducedMotion || ((int)Time.unscaledTime & 1) == 0;
                float o = on ? 1f : 0f;
                if (_prompt.resolvedStyle.opacity != o) _prompt.style.opacity = o;
            }
        }

        private void ShowBanner(RedlineSim sim)
        {
            _shownState = sim.State;
            _shownCountdown = -1;
            switch (sim.State)
            {
                case SimState.WaveBreak:
                    _shownBannerWave = sim.CurrentWave;
                    SetBanner("", sim.Endless ? "WAVE " + sim.CurrentWave : "WAVE " + sim.CurrentWave + "/" + sim.WaveCount, "");
                    break;
                case SimState.GameOver:
                    string run = "WAVE " + sim.CurrentWave + " - " + sim.Kills + " KILLS";
                    if (sim.Endless && !sim.StoryMode)
                    {
                        int sc = sim.Score.Score;
                        bool record = sc > 0 && sc > _game.HighScore;
                        run += "\nSCORE " +FormatScore(sc) + (record ? " - NEW HIGHSCORE!" : " - BEST " + FormatScore(_game.HighScore));
                    }
                    ShowDeathCard(hold: true);   // the death line is the headline; the run's numbers sit under it
                    SetBanner("", run, "[" + ControlLabels.Get(GameAction.Restart) + "] / [SELECT] UPGRADES");
                    break;
                case SimState.Victory when sim.StoryMode:
                    SetBanner("TO BE CONTINUED", "THE BOSS AWAITS", "");
                    break;
                case SimState.Victory:
                    string next = _game.NextLevelName;
                    if (next != null)
                        SetBanner("LEVEL CLEAR", "NEXT: " + next.ToUpperInvariant() + " - " + sim.Kills + " KILLS", "");
                    else
                        SetBanner("ALL " + _game.LevelCount + " LEVELS CLEARED", sim.Kills + " KILLS",
                            "[" + ControlLabels.Get(GameAction.Restart) + "] / [SELECT] UPGRADES");
                    break;
                default:
                    HideBanner();
                    _shownState = sim.State;   // cache the hidden state so the banner isn't rebuilt every frame
                    break;
            }
        }

        private void SetBanner(string title, string sub, string prompt)
        {
            if (_shownState != SimState.GameOver && _deathHeld) HideDeathCard();
            _bannerBox.style.top = Length.Percent(_deathHeld ? 55f : 36f);
            _banner.text = title;
            _subBanner.text = sub;
            _prompt.text = prompt;
            _prompt.style.opacity = 1f;
            _bannerBox.style.display = DisplayStyle.Flex;
        }

        private void HideBanner()
        {
            if (_deathHeld) HideDeathCard();
            _banner.text = ""; _subBanner.text = ""; _prompt.text = "";
            _bannerBox.style.display = DisplayStyle.None;
            _shownState = (SimState)(-1);
        }

        private void OnDestroy()
        {
            if (_settings != null) Destroy(_settings);
        }

        // ------------------------------------------------------------------ buff chip

        private enum BuffGlyph { Chevron, Ring }

        /// <summary>
        /// A timed-buff chip: glyph (chevron = speed, ring = hook; shape, not colour, tells them apart)
        /// plus the remaining seconds. Hidden while the buff is off; under 2 s the number blinks bone
        /// (stepped 2 Hz; steady under Reduced Motion).
        /// </summary>
        private sealed class BuffChip
        {
            private static readonly string[] Seconds = BuildNumbers("", "S", 100);
            private readonly RedlineHud _hud;
            private readonly BuffGlyph _kind;
            private readonly VisualElement _glyph;
            private readonly Label _secs;
            private int _shownSecs = -1;
            private bool _shown = true;
            private bool _blinkBone;

            /// <summary>The chip's element.</summary>
            public readonly VisualElement Root;

            public BuffChip(RedlineHud hud, BuffGlyph kind, float duration)
            {
                _hud = hud;
                _kind = kind;
                Root = new VisualElement { pickingMode = PickingMode.Ignore };
                Root.style.flexDirection = FlexDirection.Row;
                Root.style.alignItems = Align.Center;
                _glyph = new VisualElement { pickingMode = PickingMode.Ignore };
                Root.Add(_glyph);
                _secs = hud.Lbl("", 8, UiTheme.Orange);
                Root.Add(_secs);
                Root.style.display = DisplayStyle.None;
                _shown = false;
            }

            public void Layout(float t)
            {
                Root.style.marginLeft = 4f * t;
                _glyph.style.width = 4f * t; _glyph.style.height = 4f * t;
                _glyph.style.marginRight = 2f * t; _glyph.style.marginLeft = 2f * t;
                _glyph.style.borderTopWidth = 0; _glyph.style.borderLeftWidth = 0;
                if (_kind == BuffGlyph.Chevron)
                {
                    _glyph.style.borderRightWidth = t; _glyph.style.borderBottomWidth = t;
                    _glyph.style.rotate = new StyleRotate(new Rotate(-45f));
                    SetSideColor(_glyph, UiTheme.Orange);
                }
                else
                {
                    _glyph.style.borderTopWidth = t; _glyph.style.borderLeftWidth = t;
                    _glyph.style.borderRightWidth = t; _glyph.style.borderBottomWidth = t;
                    float r = 3f * t;
                    _glyph.style.borderTopLeftRadius = r; _glyph.style.borderTopRightRadius = r;
                    _glyph.style.borderBottomLeftRadius = r; _glyph.style.borderBottomRightRadius = r;
                    SetBorderColor(_glyph, UiTheme.Orange);
                }
            }

            private static void SetSideColor(VisualElement e, Color c)
            {
                e.style.borderRightColor = c; e.style.borderBottomColor = c;
            }

            public void Update(float timeLeft)
            {
                bool on = timeLeft > 0f;
                if (on != _shown)
                {
                    _shown = on;
                    Root.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (!on) return;
                int secs = Mathf.Clamp(Mathf.CeilToInt(timeLeft), 0, Seconds.Length - 1);
                if (secs != _shownSecs) { _shownSecs = secs; _secs.text = Seconds[secs]; }
                bool bone = timeLeft < BuffBlinkBelow && !UiTheme.ReducedMotion && (((int)(Time.unscaledTime * 4f)) & 1) == 0;
                if (bone != _blinkBone)
                {
                    _blinkBone = bone;
                    _secs.style.color = bone ? UiTheme.Bone : UiTheme.Orange;
                }
            }
        }

        // ------------------------------------------------------------------ element helpers

        private static string[] BuildNumbers(string prefix, string suffix, int count)
        {
            var s = new string[count];
            for (int i = 0; i < count; i++) s[i] = prefix + i + suffix;
            return s;
        }

        private static VisualElement Abs(VisualElement parent)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            parent.Add(e);
            return e;
        }

        private static VisualElement RowOf(VisualElement parent, Justify justify)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.flexDirection = FlexDirection.Row;
            e.style.justifyContent = justify;
            e.style.alignItems = Align.Center;
            parent.Add(e);
            return e;
        }

        /// <summary>A label in the terminal font, sized tUnits * T (rescaled by the layout pass).</summary>
        // ------------------------------------------------------------------ extras: callout + objectives

        private Label _callout;
        private float _calloutAge = 99f;
        private Label _objectives;
        private const float CalloutLife = 1.6f;

        // ------------------------------------------------------------------ story boss bar (souls style)

        private VisualElement _bossBox, _bossFill, _bossGhost, _bossPips;
        private Label _bossName;
        private float _bossShown = -1f, _bossGhostFrac = 1f;
        private int _bossPipsShown = -1;

        /// <summary>
        /// The boss bar along the bottom of the picture, souls style: the boss's name over a long thin health bar with a
        /// trailing ghost of recent damage, and a row of pips for the tentacles still attached (the bar only drops once
        /// they are all gone). <paramref name="name"/> null hides it.
        /// </summary>
        public void SetBossBar(string name, float hpFrac, int tentaclesLeft, int tentacles)
        {
            if (_bossBox == null)
            {
                if (name == null || _pic == null) return;
                _bossBox = new VisualElement();
                _bossBox.style.position = Position.Absolute;
                _bossBox.style.left = Length.Percent(14f);
                _bossBox.style.right = Length.Percent(14f);
                _bossBox.style.bottom = Length.Percent(5f);
                _bossName = Lbl("", 8, UiTheme.Bone);
                _bossName.style.unityTextAlign = TextAnchor.LowerLeft;
                _bossName.style.marginBottom = 2f;
                _bossBox.Add(_bossName);
                var frame = new VisualElement();
                frame.style.height = 9f;
                frame.style.backgroundColor = new Color(0.05f, 0.03f, 0.03f, 0.85f);
                frame.style.borderTopWidth = frame.style.borderBottomWidth = frame.style.borderLeftWidth = frame.style.borderRightWidth = 1f;
                var edge = new Color(0.55f, 0.45f, 0.3f, 0.9f);
                frame.style.borderTopColor = frame.style.borderBottomColor = frame.style.borderLeftColor = frame.style.borderRightColor = edge;
                _bossGhost = new VisualElement();
                _bossGhost.style.position = Position.Absolute;
                _bossGhost.style.left = 0; _bossGhost.style.top = 0; _bossGhost.style.bottom = 0;
                _bossGhost.style.backgroundColor = new Color(0.85f, 0.7f, 0.35f, 0.9f);
                frame.Add(_bossGhost);
                _bossFill = new VisualElement();
                _bossFill.style.position = Position.Absolute;
                _bossFill.style.left = 0; _bossFill.style.top = 0; _bossFill.style.bottom = 0;
                _bossFill.style.backgroundColor = new Color(0.62f, 0.06f, 0.06f, 1f);
                frame.Add(_bossFill);
                _bossBox.Add(frame);
                _bossPips = new VisualElement();
                _bossPips.style.flexDirection = FlexDirection.Row;
                _bossPips.style.marginTop = 3f;
                _bossBox.Add(_bossPips);
                _pic.Add(_bossBox);
            }
            bool show = name != null;
            _bossBox.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) { _bossShown = -1f; _bossGhostFrac = 1f; return; }
            if (_bossName.text != name) _bossName.text = name;
            hpFrac = Mathf.Clamp01(hpFrac);
            if (_bossShown < 0f) _bossGhostFrac = hpFrac;
            // The ghost waits a moment, then drains down to the real value.
            _bossGhostFrac = _bossGhostFrac > hpFrac ? Mathf.Max(hpFrac, _bossGhostFrac - Time.unscaledDeltaTime * 0.35f) : hpFrac;
            _bossFill.style.width = Length.Percent(hpFrac * 100f);
            _bossGhost.style.width = Length.Percent(_bossGhostFrac * 100f);
            _bossShown = hpFrac;
            if (tentaclesLeft != _bossPipsShown)
            {
                _bossPipsShown = tentaclesLeft;
                _bossPips.Clear();
                for (int i = 0; i < tentacles; i++)
                {
                    var pip = new VisualElement();
                    pip.style.width = 10f; pip.style.height = 6f; pip.style.marginRight = 3f;
                    pip.style.backgroundColor = i < tentaclesLeft ? new Color(0.45f, 0.18f, 0.38f, 1f) : new Color(0.2f, 0.18f, 0.18f, 0.6f);
                    _bossPips.Add(pip);
                }
            }
        }

        private void BuildExtras()
        {
            _callout = Lbl("", 14, UiTheme.Bone);
            _callout.style.position = Position.Absolute;
            _callout.style.left = 0; _callout.style.right = 0;
            _callout.style.unityTextAlign = TextAnchor.MiddleCenter;
            _callout.style.display = DisplayStyle.None;
            _pic.Add(_callout);
            _hint = Lbl("", 7, UiTheme.Bone);
            _hint.style.position = Position.Absolute;
            _hint.style.left = 0; _hint.style.right = 0;
            _hint.style.bottom = new Length(20f, LengthUnit.Percent);
            _hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            _hint.style.display = DisplayStyle.None;
            _pic.Add(_hint);
            _objectives = Lbl("", 6, UiTheme.Bone);
            _objectives.style.whiteSpace = WhiteSpace.Normal;
            _objectives.style.unityTextAlign = TextAnchor.UpperRight;
            _objectives.style.marginTop = 4f;
            _objectives.style.opacity = 0.85f;
            _tr.Add(_objectives);
        }

        /// <summary>A big centred line for a moment (combo up, challenge done, perk taken, boss).</summary>
        public void ShowCallout(string text, Color color)
        {
            if (_callout == null) return;
            _callout.text = text;
            _callout.style.color = color;
            _callout.style.display = DisplayStyle.Flex;
            _calloutAge = 0f;
        }

        private Label _hint;

        /// <summary>The line written across the screen when the player dies.</summary>
        public const string DeathLine = "THE MOON SHINES NO MORE";
        private const float DeathCardLife = 3f;
        private VisualElement _deathBand;
        private Label _deathLabel;
        private float _deathAge = 99f;
        private bool _deathHeld;

        private void BuildDeathCard()
        {
            _deathBand = new VisualElement { pickingMode = PickingMode.Ignore };
            _deathBand.style.position = Position.Absolute;
            _deathBand.style.left = 0; _deathBand.style.right = 0;
            _deathBand.style.top = Length.Percent(36f);
            _deathBand.style.alignItems = Align.Center;
            _deathBand.style.backgroundColor = new Color(0f, 0f, 0f, 0.62f);
            _deathBand.style.display = DisplayStyle.None;
            _deathLabel = Lbl(DeathLine, 22, UiTheme.BloodBright);
            _deathLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _deathBand.Add(_deathLabel);
            _pic.Add(_deathBand);
            _relayout.Add(() =>
            {
                _deathBand.style.paddingTop = 6f * _texel;
                _deathBand.style.paddingBottom = 6f * _texel;
            });
        }

        /// <summary>
        /// Writes <see cref="DeathLine"/> big across the screen on a dark band. <paramref name="hold"/>: stays until the
        /// run restarts (endless game over); otherwise it fades after a few seconds (story: back at the checkpoint).
        /// </summary>
        public void ShowDeathCard(bool hold = false)
        {
            if (_deathBand == null) return;
            _deathHeld = hold;
            _deathAge = 0f;
            _deathBand.style.display = DisplayStyle.Flex;
            _deathBand.style.opacity = 1f;
        }

        private void HideDeathCard()
        {
            _deathHeld = false;
            _deathAge = 99f;
            if (_deathBand != null) _deathBand.style.display = DisplayStyle.None;
        }

        private void UpdateDeathCard(float dt)
        {
            if (_deathBand == null || _deathHeld || _deathAge >= DeathCardLife) return;
            _deathAge += Mathf.Max(dt, 0f);
            if (_deathAge >= DeathCardLife) { _deathBand.style.display = DisplayStyle.None; return; }
            float fadeIn = UiTheme.ReducedMotion ? 1f : Mathf.Clamp01(_deathAge / 0.25f);
            float fadeOut = _deathAge > DeathCardLife - 0.6f ? (DeathCardLife - _deathAge) / 0.6f : 1f;
            _deathBand.style.opacity = Mathf.Min(fadeIn, fadeOut);
        }

        /// <summary>Seconds the zone title takes to fade in, stays, and fades out.</summary>
        public const float ZoneTitleIn = 0.9f, ZoneTitleHold = 2.4f, ZoneTitleOut = 1.1f;
        private VisualElement _zoneTitle, _zoneRuleTop, _zoneRuleBottom;
        private Label _zoneName;
        private float _zoneAge = 99f;

        /// <summary>The text the zone title card shows now (empty when hidden).</summary>
        public string ZoneTitleText => _zoneTitle != null && _zoneTitle.style.display == DisplayStyle.Flex ? _zoneName.text : "";

        private void BuildZoneTitle()
        {
            _zoneTitle = new VisualElement { pickingMode = PickingMode.Ignore };
            _zoneTitle.style.position = Position.Absolute;
            _zoneTitle.style.left = 0; _zoneTitle.style.right = 0;
            _zoneTitle.style.top = Length.Percent(17f);
            _zoneTitle.style.alignItems = Align.Center;
            _zoneTitle.style.display = DisplayStyle.None;
            VisualElement Rule()
            {
                var r = new VisualElement { pickingMode = PickingMode.Ignore };
                r.style.backgroundColor = UiTheme.Blood;
                r.style.width = Length.Percent(34f);
                return r;
            }
            _zoneRuleTop = Rule();
            _zoneRuleBottom = Rule();
            _zoneName = Lbl("", 16, UiTheme.Orange);
            _zoneName.style.unityTextAlign = TextAnchor.MiddleCenter;
            _zoneTitle.Add(_zoneRuleTop);
            _zoneTitle.Add(_zoneName);
            _zoneTitle.Add(_zoneRuleBottom);
            _pic.Add(_zoneTitle);
            _relayout.Add(() =>
            {
                _zoneRuleTop.style.height = _texel;
                _zoneRuleBottom.style.height = _texel;
                _zoneName.style.marginTop = 4f * _texel;
                _zoneName.style.marginBottom = 4f * _texel;
            });
        }

        /// <summary>
        /// Writes a zone's name across the upper screen between two thin blood-red rules (on entering the zone): it fades
        /// in, holds, and fades out.
        /// </summary>
        public void ShowZoneTitle(string title)
        {
            if (_zoneTitle == null || string.IsNullOrEmpty(title)) return;
            if (ChapterShowing) { _zonePending = title; return; }   // after the chapter card
            _zonePending = null;
            _zoneName.text = title;
            _zoneAge = 0f;
            _zoneTitle.style.display = DisplayStyle.Flex;
            _zoneTitle.style.opacity = UiTheme.ReducedMotion ? 1f : 0f;
        }

        /// <summary>Hides the zone title at once (menus, restarts).</summary>
        public void HideZoneTitle()
        {
            _zoneAge = 99f;
            _zonePending = null;
            if (_zoneTitle != null) _zoneTitle.style.display = DisplayStyle.None;
        }

        private void UpdateZoneTitle(float dt)
        {
            const float life = ZoneTitleIn + ZoneTitleHold + ZoneTitleOut;
            if (_zoneTitle == null || _zoneAge >= life) return;
            _zoneAge += Mathf.Max(dt, 0f);
            if (_zoneAge >= life) { _zoneTitle.style.display = DisplayStyle.None; return; }
            float fadeIn = UiTheme.ReducedMotion ? 1f : Mathf.Clamp01(_zoneAge / ZoneTitleIn);
            float fadeOut = Mathf.Clamp01((life - _zoneAge) / ZoneTitleOut);
            _zoneTitle.style.opacity = Mathf.Min(fadeIn, fadeOut);
            // The rules draw outward from the middle as the name appears.
            float grow = UiTheme.ReducedMotion ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_zoneAge / (ZoneTitleIn * 1.3f)));
            _zoneRuleTop.style.width = Length.Percent(34f * grow);
            _zoneRuleBottom.style.width = Length.Percent(34f * grow);
        }

        /// <summary>Chapter card timing (4 s in all): the white lines fade in on black, hold, then the black fades into the game.</summary>
        public const float ChapterIn = 0.6f, ChapterHold = 2.7f, ChapterOut = 0.7f;
        private VisualElement _chapterBand, _chapterLines, _curtain;

        /// <summary>
        /// Cutscene (the story intro): hides the corner widgets (HP, deaths, the tier meter) so only the picture, the
        /// curtain and the cards show.
        /// </summary>
        public void SetCinematic(bool on)
        {
            // visibility, not display: ShowZones re-sets display every time the run state changes
            var v = on ? Visibility.Hidden : Visibility.Visible;
            if (_tl != null) _tl.style.visibility = v;
            if (_tr != null) _tr.style.visibility = v;
            if (_bl != null) _bl.style.visibility = v;
        }

        /// <summary>A full-screen black curtain over the picture (0 = gone, 1 = black), under the chapter card; cutscene fades.</summary>
        public void SetCurtain(float alpha)
        {
            if (_curtain == null) return;
            alpha = Mathf.Clamp01(alpha);
            _curtain.style.display = alpha > 0.001f ? DisplayStyle.Flex : DisplayStyle.None;
            _curtain.style.opacity = alpha;
        }
        private Label _chapterNumber, _chapterName;
        private float _chapterAge = 99f;
        private string _zonePending;

        /// <summary>True while the chapter card is on screen (a zone title waits for it).</summary>
        public bool ChapterShowing => _chapterAge < ChapterIn + ChapterHold + ChapterOut;

        /// <summary>The chapter card's lines now ("CHAPTER 1 / HELL"; empty when hidden).</summary>
        public string ChapterText => ChapterShowing ? _chapterNumber.text + " / " + _chapterName.text : "";

        private void BuildChapterCard()
        {
            _curtain = new VisualElement { pickingMode = PickingMode.Ignore };
            _curtain.style.position = Position.Absolute;
            _curtain.style.left = 0; _curtain.style.right = 0; _curtain.style.top = 0; _curtain.style.bottom = 0;
            _curtain.style.backgroundColor = Color.black;
            _curtain.style.display = DisplayStyle.None;
            _pic.Add(_curtain);
            _chapterBand = new VisualElement { pickingMode = PickingMode.Ignore };
            _chapterBand.style.position = Position.Absolute;
            _chapterBand.style.left = 0; _chapterBand.style.right = 0;
            _chapterBand.style.top = 0; _chapterBand.style.bottom = 0;
            _chapterBand.style.alignItems = Align.Center;
            _chapterBand.style.justifyContent = Justify.Center;
            _chapterBand.style.backgroundColor = Color.black;
            _chapterBand.style.display = DisplayStyle.None;
            _chapterLines = new VisualElement { pickingMode = PickingMode.Ignore };
            _chapterLines.style.alignItems = Align.Center;
            _chapterNumber = Lbl("", 12, Color.white);
            _chapterNumber.style.unityTextAlign = TextAnchor.MiddleCenter;
            _chapterName = Lbl("", 28, Color.white);
            _chapterName.style.unityTextAlign = TextAnchor.MiddleCenter;
            _chapterLines.Add(_chapterNumber);
            _chapterLines.Add(_chapterName);
            _chapterBand.Add(_chapterLines);
            _pic.Add(_chapterBand);
            _relayout.Add(() => _chapterNumber.style.marginBottom = 4f * _texel);
        }

        /// <summary>
        /// The chapter card (story start): a black screen with a white "CHAPTER 1" over a big white "HELL". The lines
        /// fade in, hold, then the black fades into the game (4 s); a zone title asked for meanwhile follows it.
        /// </summary>
        public void ShowChapterCard(string number, string name)
        {
            if (_chapterBand == null) return;
            _chapterNumber.text = number ?? "";
            _chapterName.text = name ?? "";
            _chapterAge = 0f;
            _chapterBand.style.display = DisplayStyle.Flex;
            _chapterBand.style.opacity = 1f;
            _chapterLines.style.opacity = UiTheme.ReducedMotion ? 1f : 0f;
            if (_zoneTitle != null && _zoneAge < ZoneTitleIn + ZoneTitleHold + ZoneTitleOut)
            {
                _zonePending = _zoneName.text;   // a zone title already up waits for the card
                _zoneAge = 99f;
                _zoneTitle.style.display = DisplayStyle.None;
            }
        }

        private void UpdateChapterCard(float dt)
        {
            const float life = ChapterIn + ChapterHold + ChapterOut;
            if (_chapterBand == null || _chapterAge >= life) return;
            _chapterAge += Mathf.Max(dt, 0f);
            if (_chapterAge >= life)
            {
                _chapterBand.style.display = DisplayStyle.None;
                if (_zonePending != null) ShowZoneTitle(_zonePending);
                return;
            }
            _chapterLines.style.opacity = UiTheme.ReducedMotion ? 1f : Mathf.Clamp01(_chapterAge / ChapterIn);
            _chapterBand.style.opacity = Mathf.Clamp01((life - _chapterAge) / ChapterOut);
        }

        /// <summary>A small steady prompt low in the picture (story: "Q  SWAP TO REAPER" at a checkpoint); empty hides it.</summary>
        public void SetHint(string text)
        {
            if (_hint == null) return;
            bool on = !string.IsNullOrEmpty(text);
            if (on && _hint.text != text) _hint.text = text;
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (_hint.resolvedStyle.display != d) _hint.style.display = d;
            if (on) _hint.style.opacity = 0.7f + 0.3f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
        }

        /// <summary>The run's challenges and perks under the wave counter (empty hides it).</summary>
        public void SetObjectives(string text)
        {
            if (_objectives == null) return;
            _objectives.text = text ?? "";
            _objectives.style.display = string.IsNullOrEmpty(text) || _shownStoryColumn == true ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void UpdateCallout(float dt)
        {
            if (_callout == null || _calloutAge >= CalloutLife) return;
            _calloutAge += Mathf.Max(dt, 0f);
            if (_calloutAge >= CalloutLife) { _callout.style.display = DisplayStyle.None; return; }
            float h = _pic.resolvedStyle.height;
            if (float.IsNaN(h) || h <= 0f) return;
            float rise = UiTheme.ReducedMotion ? 0f : _calloutAge * 0.04f;
            _callout.style.top = h * (0.26f - rise);
            _callout.style.opacity = _calloutAge > CalloutLife - 0.4f ? (CalloutLife - _calloutAge) / 0.4f : 1f;
        }

        private Label Lbl(string text, int tUnits, Color color)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.color = color;
            label.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(UiTheme.Font));
            label.style.paddingLeft = 0; label.style.paddingRight = 0;
            label.style.paddingTop = 0; label.style.paddingBottom = 0;
            label.style.marginLeft = 0; label.style.marginRight = 0;
            label.style.marginTop = 0; label.style.marginBottom = 0;
            label.style.fontSize = LetterboxInfo.FontPx(tUnits, Mathf.Max(_texel, 4f), 100);
            label.style.whiteSpace = WhiteSpace.NoWrap;
            _labels.Add(label);
            _labelT.Add(tUnits);
            return label;
        }

        private static void Border(VisualElement e, float width)
        {
            e.style.borderTopWidth = width; e.style.borderBottomWidth = width;
            e.style.borderLeftWidth = width; e.style.borderRightWidth = width;
        }

        private static void SetBorderColor(VisualElement e, Color c)
        {
            e.style.borderTopColor = c; e.style.borderBottomColor = c;
            e.style.borderLeftColor = c; e.style.borderRightColor = c;
        }
    }
}
