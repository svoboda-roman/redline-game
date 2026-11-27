using Redline.Core;
using Redline.Game.Render3D;
using Redline.Game.Render3D.Integration;
using UnityEngine;

namespace Redline.Game
{
    /// <summary>
    /// STORY INTRO (user, 2026-11-27): plays before CHAPTER 1 every time a story starts (new or continued); the pause key (ESC) skips it.
    /// On its own stage (Resources/Intro01.txt: a night meadow and the Moon Tower) the sim holds while NPC sprites act:
    /// the stars are the Moon's children; one of them fell, was named the Angel of Death for his sins and deeds, and cursed the Moon; madness took the
    /// people and in the riot the Ronin's daughter was slain; the legend of the Blood Moon (when an angel dies the Moon
    /// weeps blood and the dead may return); the angel in the Moon Tower asks its father why it was cast down, then curses
    /// the earth so no moonlight or starlight reaches it; the world falls dark; the Ronin runs for the old crypt, slides
    /// in and drops down the shaft in its floor - and the story map loads under the CHAPTER 1 / HELL card. Behind the card the Ronin lies where he
    /// fell; when it lifts he gets up, coughs, and speaks his vow (the wake, <see cref="WakeTick"/>).
    /// </summary>
    public sealed partial class RedlineGame
    {
        private enum IntroStep
        {
            Off, Open, Sky, Descend, Curse, Leave, Village, Riot, Strike, Fall, Slain, Dash, Return, Grief, Legend, Vow,
            ToTower, Tower, Ask, Darken, Dark, Road, Slide, Drop, End
        }

        private const string IntroLevel = "Intro01";
        private const float IntroGround = 3f;
        private const float IntroMoonZ = 60f, IntroHaloZ = 61f, IntroMoonSize = 3.4f;
        private const float IntroLineHold = 3.2f;   // a typed line closes itself after this long (a key closes it sooner)
        private static readonly Vector2 IntroTowerTop = new Vector2(89.5f, 60f);
        /// <summary>The crypt on the intro stage (tools/story/make_intro_map.py): its door line and the middle of the
        /// 4-cell shaft in its floor (x 65..69).</summary>
        private const float CryptDoorX = 60f, CryptPitX = 67f;
        private const string DaughterName = "Nora";
        private static readonly Color MoonSilver = new Color(0.95f, 0.97f, 1.05f);
        private static readonly Color MoonCursed = new Color(0.42f, 0.46f, 0.6f);
        private static readonly Color MoonBlood = new Color(1.15f, 0.16f, 0.12f);
        private static readonly Color HaloSilver = new Color(0.55f, 0.62f, 0.85f) * 0.55f;
        private static readonly Color TorchFire = new Color(1f, 0.42f, 0.08f) * 1.8f;

        private IntroStep _intro;
        private float _introT, _introFx;
        private int _introLine;
        private bool _introResume;
        private Vector2 _introCam;
        private float _curtain;
        private NpcSprite3D _iRonin, _iDaughter, _iAngel;
        private readonly NpcSprite3D[] _iRebels = new NpcSprite3D[3];
        private readonly float[] _rebelX = new float[3];
        private GameObject _moonGo, _haloGo;
        private Material _moonMat, _haloMat;
        private Color _moonTint = MoonSilver;
        private float _moonAlpha = 1f;
        private Vector2 _moonOffset = new Vector2(-3.6f, 2.3f);   // from the view centre, play-plane units

        /// <summary>True while the story intro plays (the sim holds; the camera and actors are scripted).</summary>
        private bool IntroActive => _intro != IntroStep.Off;

        /// <summary>The intro plays on every story start; evidence captures skip it unless they film it (REDLINE_GAME3D_INTRO).</summary>
        private static bool IntroWanted => !CaptureRun || System.Environment.GetEnvironmentVariable("REDLINE_GAME3D_INTRO") != null;

        private void StartIntro(bool resume)
        {
            _introResume = resume;
            _intro = IntroStep.Open;
            _introT = 0f;
            _introLine = 0;
            _curtain = 1f;
            _moonTint = MoonSilver;
            _moonAlpha = 1f;
            _moonOffset = new Vector2(-3.6f, 2.3f);
            _introCam = new Vector2(30f, 15f);
            _hud.SetCinematic(true);
            _hud.SetCurtain(1f);
            _hud.SetHint(null);
            _dialogue.AutoAdvance = CaptureRun ? 1.4f : IntroLineHold;
            _dialogue.SkipHint = "ESC  SKIP";
            for (int i = 0; i < 3; i++) _rebelX[i] = 44f + i * 2.2f;
            DisposeIntroViews();
            if (!_render3D || _arenaHost == null) return;
            var host = _arenaHost.transform;
            var eyes = new Color(1f, 0.08f, 0.1f) * 5f;
            _iRonin = new NpcSprite3D(host, Ronin.BakedRoninView.RoninSheetPath, new Color(0.6f, 0.8f, 1f) * 1.2f,
                Ronin.BakedRoninView.EyeColor * Ronin.BakedRoninView.EyesHdr, Color.clear) { Z = 0.1f };
            _iDaughter = new NpcSprite3D(host, "Art/Characters/Daughter/daughter", Color.clear, Color.clear, Color.clear) { Z = 0.15f };
            for (int i = 0; i < 3; i++)
                _iRebels[i] = new NpcSprite3D(host, "Art/Characters/Rebel/rebel", TorchFire, Color.clear, Color.clear) { Z = 0.2f + 0.08f * i };
            _iAngel = new NpcSprite3D(host, "Art/Characters/Angel/angel", AngelFire, eyes, AngelHoly) { Z = 0.35f };
            BuildIntroMoon(host);
        }

        private void BuildIntroMoon(Transform host)
        {
            var moonTex = Resources.Load<Texture2D>("UI/intro_moon");
            var haloTex = Resources.Load<Texture2D>("UI/intro_moon_halo");
            // Between the zone backdrop's far sky (queue -150) and its mid hills (-148): see Arena3DZones.ZoneUpdate.
            _haloMat = Proto3DMaterials.FxMat("introMoonHalo", haloTex, HaloSilver, 0, 0f, 0f, -149);
            _moonMat = Proto3DMaterials.FxMat("introMoon", moonTex, MoonSilver, 1, 0f, 0f, -149);
            _haloGo = IntroQuad("introMoonHalo", host, _haloMat);
            _moonGo = IntroQuad("introMoon", host, _moonMat);
        }

        private static GameObject IntroQuad(string name, Transform parent, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Proto3DMeshes.Quad(1f, 1f);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        private void DisposeIntroViews()
        {
            _iRonin?.Dispose(); _iRonin = null;
            _iDaughter?.Dispose(); _iDaughter = null;
            _iAngel?.Dispose(); _iAngel = null;
            for (int i = 0; i < 3; i++) { _iRebels[i]?.Dispose(); _iRebels[i] = null; }
            if (_moonGo != null) { Destroy(_moonGo.GetComponent<MeshFilter>().sharedMesh); Destroy(_moonGo); }
            if (_haloGo != null) { Destroy(_haloGo.GetComponent<MeshFilter>().sharedMesh); Destroy(_haloGo); }
            if (_moonMat != null) Destroy(_moonMat);
            if (_haloMat != null) Destroy(_haloMat);
            _moonGo = _haloGo = null;
            _moonMat = _haloMat = null;
        }

        /// <summary>Stops the intro (leaving the story) and removes its actors, moon and curtain.</summary>
        private void StopIntro()
        {
            StopWake();
            if (_intro == IntroStep.Off) return;
            _intro = IntroStep.Off;
            _dialogue?.Hide();
            if (_dialogue != null) { _dialogue.AutoAdvance = 0f; _dialogue.SkipHint = null; }
            DisposeIntroViews();
            _hud.SetCinematic(false);
            _hud.SetCurtain(0f);
        }

        /// <summary>The intro is over (or skipped): the story map loads under the CHAPTER 1 card.</summary>
        private void FinishIntro()
        {
            bool resume = _introResume;
            StopIntro();
            var asset = Resources.Load<TextAsset>(StoryLevel);
            Sim = new RedlineSim(_runConfig, TileMap.Parse(asset.text));
            if (resume) Sim.RestoreStoryProgress(GameSettings.Current.StoryCheckpoint, GameSettings.Current.StoryLevers);
            OnLevelChanged();
            _input.ClearLatched();
            ShowStoryOpening(resume);
            StartWake();
        }

        // ------------------------------------------------------------------ the wake (after the CHAPTER card)

        private float _wakeT = -1f;
        private int _wakeLine;
        private NpcSprite3D _wRonin;

        /// <summary>True from the first frame of the story intro until the Ronin has got up after it (the intro music plays).</summary>
        public bool IntroPlaying => IntroActive || WakeActive;

        /// <summary>True while the Ronin gets up after the intro (the sim holds; the player sprite is swapped for an NPC one).</summary>
        private bool WakeActive => _wakeT >= 0f;

        /// <summary>
        /// The intro ends with the Ronin falling into the crypt: behind the CHAPTER card he lies at the start (or checkpoint);
        /// when the card lifts he gets up, coughs and speaks his vow, then the run starts. Only the Ronin (the Reaper's
        /// story starts as it always did).
        /// </summary>
        private void StartWake()
        {
            if (!_render3D || _arenaHost == null || _actors3D == null || SelectedCharacter != PlayerCharacter.Ronin) return;
            _wakeT = 0f;
            _wakeLine = 0;
            _wRonin = new NpcSprite3D(_arenaHost.transform, Ronin.BakedRoninView.RoninSheetPath, new Color(0.6f, 0.8f, 1f) * 1.2f,
                Ronin.BakedRoninView.EyeColor * Ronin.BakedRoninView.EyesHdr, Color.clear) { Z = 0f };
            _actors3D.SetPlayerVisible(false);
            _hud.SetCinematic(true);
            _dialogue.AutoAdvance = CaptureRun ? 1.4f : 0f;
            WakeTick(0f);
        }

        private void StopWake()
        {
            if (_wakeT < 0f) return;
            _wakeT = -1f;
            _wRonin?.Dispose();
            _wRonin = null;
            _actors3D?.SetPlayerVisible(true);
            _hud.SetCinematic(false);
            if (_dialogue != null) { _dialogue.Hide(); _dialogue.AutoAdvance = 0f; }
            _input.ClearLatched();
        }

        /// <summary>Per frame while the Ronin wakes: lies still under the card, gets up, coughs, swears his vow.</summary>
        private void WakeTick(float dt)
        {
            var feet = new Vector2(Sim.Player.X, Sim.Player.Y);
            bool right = Sim.Player.Facing > 0;
            if (_hud.ChapterShowing)
            {
                _wRonin?.Draw("death", 99f, feet, right, 1f, 1f);   // lying where he fell
                return;
            }
            _wakeT += dt;
            const float Still = 0.7f;
            float rise = _wRonin != null ? _wRonin.Duration("death") * 0.8f : 1f;
            if (_wakeT < Still) _wRonin?.Draw("death", 99f, feet, right, 1f, 1f);
            else if (_wakeT < Still + rise)
            {
                // the fall played backwards, a little faster: he pushes himself up
                float t = (_wakeT - Still) / 0.8f;
                _wRonin?.Draw("death", t, feet, right, 1f, 1f, reverse: true);
                if (_wakeT - dt < Still) _effects.Dust(feet, 3, 0f);
            }
            else
            {
                _wRonin?.Draw("idle", _wakeT, feet, right, 1f, 1f);
                if (_dialogue.Visible) return;
                if (_wakeLine == 0) { _wakeLine = 1; _dialogue.Say("RONIN", "*cough* ... *cough* *cough*", new Color(0.75f, 0.85f, 1f)); return; }
                if (_wakeLine == 1) { _wakeLine = 2; _dialogue.Say("RONIN", "Here begins my story.", new Color(0.75f, 0.85f, 1f)); return; }
                if (_wakeLine == 2)
                {
                    _wakeLine = 3;
                    _dialogue.Say("RONIN", "My path to vengeance... and to bring my daughter, " + DaughterName + ", back to life.",
                        new Color(0.75f, 0.85f, 1f));
                    return;
                }
                StopWake();
            }
        }

        private void GoIntro(IntroStep step)
        {
            _intro = step;
            _introT = 0f;
            _introLine = 0;
        }

        /// <summary>Plays the lines one after another (an empty speaker = the narrator); true once the last one closed.</summary>
        private bool IntroLines(params (string who, string text)[] lines)
        {
            if (_dialogue.Visible) return false;
            if (_introLine >= lines.Length) return true;
            var l = lines[_introLine++];
            var color = l.who == AngelName ? UiTheme.BloodBright : l.who == "RONIN" ? new Color(0.75f, 0.85f, 1f) : UiTheme.Bone;
            _dialogue.Say(l.who, l.text, color);
            return false;
        }

        private static float Ease(float k) => k * k * (3f - 2f * k);

        /// <summary>Per frame while the intro plays.</summary>
        private void IntroTick(float dt)
        {
            _introT += dt;
            float g = IntroGround;
            const float RoninX = 24f, DaughterX = 29.2f, DashTo = 40f, KneelX = 28.2f;
            float[] rebelTo = { 30.4f, 33.4f, 35.6f };

            switch (_intro)
            {
                case IntroStep.Open:   // the curtain lifts on the night sky and the full moon
                    _curtain = 1f - Mathf.Clamp01(_introT / 1.8f);
                    if (_introT >= 2.2f) GoIntro(IntroStep.Sky);
                    break;
                case IntroStep.Sky:
                    if (IntroLines(("", "Long ago, the stars were the children of the Moon."),
                                   ("", "Each night they shone beside their father, and the Moon watched over the land.")))
                        GoIntro(IntroStep.Descend);
                    break;
                case IntroStep.Descend:
                {
                    float k = Mathf.Clamp01(_introT / 3.2f);
                    float e = 1f - (1f - k) * (1f - k) * (1f - k);
                    var at = new Vector2(Mathf.Lerp(42f, 34f, e), Mathf.Lerp(26f, 11.6f, e));
                    _iAngel?.Draw("fly", _introT, at, false, 1.6f, Mathf.Clamp01(_introT * 1.5f));
                    if (_introT < dt * 1.5f) _dialogue.Say("", "Until one of them fell from the heavens.", UiTheme.Bone);
                    if (k >= 1f && !_dialogue.Visible) GoIntro(IntroStep.Curse);
                    break;
                }
                case IntroStep.Curse:   // the Angel of Death raises its blade at its father: the moon sickens
                {
                    _iAngel?.Draw("raise", _introT, new Vector2(34f, 11.6f), false, 1.6f, 1f);
                    float k = Mathf.Clamp01((_introT - 0.8f) / 2.6f);
                    _moonTint = Color.Lerp(MoonSilver, MoonCursed, k);
                    if (_introT > 0.8f && _introT - dt <= 0.8f) { _shake = Mathf.Max(_shake, 0.35f); _effects.Flash(0.25f); }
                    if (_introT > 0.4f && IntroLines(("", "For his sins and his deeds, he was named the Angel of Death."),
                                                     ("", "And in his rage, he cursed the Moon that had cast him away.")) && k >= 1f)
                        GoIntro(IntroStep.Leave);
                    break;
                }
                case IntroStep.Leave:
                {
                    float k = Mathf.Clamp01(_introT / 1.8f);
                    _iAngel?.Draw("fly", _introT, new Vector2(34f + 9f * k * k, 11.6f + 10f * k * k), true, 1.6f, 1f - Mathf.Clamp01((k - 0.6f) / 0.4f));
                    if (k >= 1f) { _iAngel?.Hide(); GoIntro(IntroStep.Village); }
                    break;
                }
                case IntroStep.Village:   // down to the plain: the Ronin and his daughter
                {
                    float k = Ease(Mathf.Clamp01(_introT / 2.4f));
                    _introCam = Vector2.Lerp(new Vector2(30f, 15f), new Vector2(31f, 7.6f), k);
                    _iRonin?.Draw("idle", _introT, new Vector2(RoninX, g), true, 1f, 1f);
                    _iDaughter?.Draw("idle", _introT, new Vector2(DaughterX, g), true, 1f, 1f);
                    if (k >= 1f) GoIntro(IntroStep.Riot);
                    break;
                }
                case IntroStep.Riot:   // the mob comes with forks and torches
                {
                    bool arrived = true;
                    for (int i = 0; i < 3; i++)
                    {
                        float target = rebelTo[i];
                        _rebelX[i] = Mathf.MoveTowards(_rebelX[i], target, 2.4f * dt * (i == 0 ? 1.05f : 1f));
                        bool walking = _rebelX[i] > target + 0.01f;
                        arrived &= !walking;
                        _iRebels[i]?.Draw(walking ? "walk" : "idle", _introT + i * 0.37f, new Vector2(_rebelX[i], g), false, 1f, 1f);
                    }
                    TorchEmbers(dt);
                    _iRonin?.Draw("idle", _introT, new Vector2(RoninX, g), true, 1f, 1f);
                    _iDaughter?.Draw(_introT > 2f ? "hurt" : "idle", _introT > 2f ? 0.08f : _introT, new Vector2(DaughterX, g), true, 1f, 1f);
                    if (IntroLines(("", "Under the cursed sky, madness took the people."),
                                   ("", "They rose against their own.")) && arrived)
                        GoIntro(IntroStep.Strike);
                    break;
                }
                case IntroStep.Strike:   // the first rebel thrusts his fork
                    DrawRebels(rebelTo, 1, "idle");
                    _iRebels[0]?.Draw("attack", _introT, new Vector2(rebelTo[0], g), false, 1f, 1f);
                    TorchEmbers(dt);
                    _iRonin?.Draw("idle", _introT, new Vector2(RoninX, g), true, 1f, 1f);
                    _iDaughter?.Draw("hurt", 0.08f, new Vector2(DaughterX, g), true, 1f, 1f);
                    if (_introT >= 0.3f && _introT - dt < 0.3f)
                    {
                        _shake = Mathf.Max(_shake, 0.5f);
                        _effects.Sparks(new Vector2(DaughterX + 0.2f, g + 0.7f), new Color(0.75f, 0.05f, 0.08f), 24, 5f);
                        GoIntro(IntroStep.Fall);
                    }
                    break;
                case IntroStep.Fall:
                    DrawRebels(rebelTo, 1, "idle");
                    _iRebels[0]?.Draw("attack", 0.3f + _introT, new Vector2(rebelTo[0], g), false, 1f, 1f);
                    TorchEmbers(dt);
                    _iRonin?.Draw("idle", _introT, new Vector2(RoninX, g), true, 1f, 1f);
                    _iDaughter?.Draw("death", _introT, new Vector2(DaughterX, g), true, 1f, 1f);
                    if (_introT >= 1.2f) GoIntro(IntroStep.Slain);
                    break;
                case IntroStep.Slain:
                    DrawRebels(rebelTo, 0, "idle");
                    TorchEmbers(dt);
                    _iRonin?.Draw("idle", _introT, new Vector2(RoninX, g), true, 1f, 1f);
                    _iDaughter?.Draw("death", 9f, new Vector2(DaughterX, g), true, 1f, 1f);
                    if (IntroLines(("", "In the riot, the Ronin's daughter, " + DaughterName + ", was slain.")))
                        GoIntro(IntroStep.Dash);
                    break;
                case IntroStep.Dash:   // one cut through the mob
                {
                    float k = Mathf.Clamp01(_introT / 0.4f);
                    float x = Mathf.Lerp(RoninX, DashTo, k);
                    _iRonin?.Draw(k < 1f ? "runattack1" : "idle", _introT, new Vector2(x, g), true, 1f, 1f);
                    _iDaughter?.Draw("death", 9f, new Vector2(DaughterX, g), true, 1f, 1f);
                    for (int i = 0; i < 3; i++)
                    {
                        float cutAt = 0.4f + 0.18f * i;   // they fall a beat after the blade passes
                        var at = new Vector2(rebelTo[i], g);
                        if (_introT < cutAt) _iRebels[i]?.Draw("idle", _introT, at, false, 1f, 1f);
                        else _iRebels[i]?.Draw("death", _introT - cutAt, at, false, 1f, 1f);
                        if (_introT >= cutAt && _introT - dt < cutAt)
                        {
                            _effects.Sparks(at + new Vector2(0f, 0.8f), new Color(0.7f, 0.05f, 0.08f), 18, 6f);
                            _shake = Mathf.Max(_shake, 0.3f);
                        }
                    }
                    if (_introT < 0.4f) _effects.Dust(new Vector2(x, g), 2, 0f);
                    if (_introT >= 2f) GoIntro(IntroStep.Return);
                    break;
                }
                case IntroStep.Return:   // back to her
                {
                    float x = Mathf.MoveTowards(DashTo, KneelX, 5.5f * _introT);
                    bool there = x <= KneelX + 0.01f;
                    _iRonin?.Draw(there ? "land" : "run", there ? 0.12f : _introT, new Vector2(x, g), false, 1f, 1f);
                    _iDaughter?.Draw("death", 9f, new Vector2(DaughterX, g), true, 1f, 1f);
                    for (int i = 0; i < 3; i++) _iRebels[i]?.Draw("death", 9f, new Vector2(rebelTo[i], g), false, 1f, 1f);
                    _introCam = Vector2.Lerp(new Vector2(31f, 7.6f), new Vector2(29f, 7.6f), Ease(Mathf.Clamp01(_introT / 2f)));
                    if (there && _introT >= 2.2f) GoIntro(IntroStep.Grief);
                    break;
                }
                case IntroStep.Grief:
                    DrawGrief(rebelTo);
                    if (IntroLines(("RONIN", DaughterName + "..."),
                                   ("RONIN", "Forgive me. I was too late.")))
                        GoIntro(IntroStep.Legend);
                    break;
                case IntroStep.Legend:   // the old legend: the Blood Moon
                {
                    DrawGrief(rebelTo);
                    float up = Mathf.Clamp01((_introT - 1f) / 2.5f);
                    _moonTint = Color.Lerp(MoonCursed, MoonBlood, Ease(up));
                    if (IntroLines(("", "But the old legends speak of the night an angel dies."),
                                   ("", "On that night the Moon weeps for its lost child... and turns to blood."),
                                   ("", "And beneath the Blood Moon, the dead may return to life.")))
                        GoIntro(IntroStep.Vow);
                    break;
                }
                case IntroStep.Vow:
                {
                    _moonTint = Color.Lerp(MoonBlood, MoonCursed, Ease(Mathf.Clamp01(_introT / 2.5f)));
                    bool up = _introT > 0.6f;
                    _iRonin?.Draw(up ? "idle" : "land", up ? _introT : 0.12f, new Vector2(KneelX, g), true, 1f, 1f);
                    _iDaughter?.Draw("death", 9f, new Vector2(DaughterX, g), true, 1f, 1f);
                    for (int i = 0; i < 3; i++) _iRebels[i]?.Draw("death", 9f, new Vector2(rebelTo[i], g), false, 1f, 1f);
                    if (_introT > 0.8f && IntroLines(("RONIN", "Then the angel will die.")))
                        GoIntro(IntroStep.ToTower);
                    break;
                }
                case IntroStep.ToTower:   // black, then the foot of the Moon Tower
                {
                    _curtain = Mathf.Clamp01(_introT / 0.9f);
                    if (_introT < 0.9f)
                    {
                        _iRonin?.Draw("idle", _introT, new Vector2(KneelX, g), true, 1f, 1f);
                        _iDaughter?.Draw("death", 9f, new Vector2(DaughterX, g), true, 1f, 1f);
                        for (int i = 0; i < 3; i++) _iRebels[i]?.Draw("death", 9f, new Vector2(rebelTo[i], g), false, 1f, 1f);
                    }
                    else
                    {
                        _iRonin?.Hide();
                        _iDaughter?.Hide();
                        for (int i = 0; i < 3; i++) _iRebels[i]?.Hide();
                        _moonTint = MoonCursed;
                        _moonOffset = new Vector2(-4.4f, 2.4f);
                        _introCam = new Vector2(IntroTowerTop.x, 9f);
                    }
                    if (_introT >= 1.3f) GoIntro(IntroStep.Tower);
                    break;
                }
                case IntroStep.Tower:   // up the tower to the angel on its top, facing its father
                {
                    _curtain = 1f - Mathf.Clamp01(_introT / 0.9f);
                    float k = Ease(Mathf.Clamp01(_introT / 6f));
                    _introCam = new Vector2(IntroTowerTop.x, Mathf.Lerp(9f, IntroTowerTop.y + 1.5f, k));
                    _iAngel?.Draw("idle", _introT, IntroTowerTop, false, 1.5f, 1f);
                    if (IntroLines(("", "The Angel of Death dwells in the Moon Tower..."),
                                   ("", "...where every night he gazes up at his father.")) && k >= 1f)
                        GoIntro(IntroStep.Ask);
                    break;
                }
                case IntroStep.Ask:
                    _iAngel?.Draw("idle", _introT, IntroTowerTop, false, 1.5f, 1f);
                    if (IntroLines((AngelName, "Father... why?"),
                                   (AngelName, "Why was I damned and cast down to the earth?"),
                                   (AngelName, "What did I do, to be punished like this?"),
                                   (AngelName, "..."),
                                   (AngelName, "You will not answer me. You never do."),
                                   (AngelName, "Then let the earth never see your light again.")))
                        GoIntro(IntroStep.Darken);
                    break;
                case IntroStep.Darken:   // the blade goes up; the moon goes out
                {
                    _iAngel?.Draw("raise", _introT, IntroTowerTop, false, 1.5f, 1f);
                    float k = Mathf.Clamp01((_introT - 0.8f) / 3f);
                    _moonAlpha = 1f - Ease(k);
                    _curtain = 0.55f * Ease(k);
                    if (_introT > 0.8f && _introT - dt <= 0.8f) { _shake = Mathf.Max(_shake, 0.6f); _effects.Flash(0.35f); }
                    if (_introT > 1f && IntroLines(("", "No moonlight fell upon the land. Not a single star shone.")) && k >= 1f)
                        GoIntro(IntroStep.Dark);
                    break;
                }
                case IntroStep.Dark:
                    _iAngel?.Draw("idle", _introT, IntroTowerTop, false, 1.5f, 1f - Mathf.Clamp01(_introT / 1.5f));
                    _curtain = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(_introT / 1.5f));
                    if (_introT > 1.5f && IntroLines(("", "And the world fell into darkness.")))
                    {
                        _iAngel?.Hide();
                        GoIntro(IntroStep.Road);
                    }
                    break;
                case IntroStep.Road:   // out of the dark: the Ronin runs for the old crypt
                {
                    // In front of the crypt gate's plinths and torches (they stand at z 0..0.25, Arena3DPortals.Gate), so
                    // he runs past the left pillar instead of through it.
                    if (_iRonin != null) _iRonin.Z = -0.4f;
                    _curtain = 1f - Mathf.Clamp01(_introT / 1.2f);
                    float run = Mathf.Max(0f, _introT - 0.5f);
                    float x = Mathf.Min(44f + 6f * run, CryptDoorX - 2.5f);
                    _introCam = Vector2.Lerp(new Vector2(52f, 7.2f), new Vector2(59f, 6.8f), Ease(Mathf.Clamp01(_introT / 3.2f)));
                    _iRonin?.Draw("run", run, new Vector2(x, g), true, 1f, 1f);
                    if (_introT > 0.3f) IntroLines(("", "The Ronin took the old road beneath the earth... toward the Moon Tower."));
                    if (x >= CryptDoorX - 2.5f) GoIntro(IntroStep.Slide);
                    break;
                }
                case IntroStep.Slide:   // he slides under the crypt's arch...
                {
                    float k = Mathf.Clamp01(_introT / 0.9f);
                    float x = Mathf.Lerp(CryptDoorX - 2.5f, CryptPitX - 1.2f, 1f - (1f - k) * (1f - k));
                    _introCam = Vector2.Lerp(new Vector2(59f, 6.8f), new Vector2(62f, 6.2f), Ease(k));
                    _iRonin?.Draw("slide", _introT, new Vector2(x, g), true, 1f, 1f);
                    if (_introT < 0.5f) _effects.Dust(new Vector2(x, g), 1, 0f);
                    if (k >= 1f) GoIntro(IntroStep.Drop);
                    break;
                }
                case IntroStep.Drop:   // ...off its end into the shaft in the floor
                {
                    // Over the lip to the shaft's middle, then straight down; he is gone once his head is under the floor
                    // (feet below y 1), before he could reach the shaft's bottom, and the dark closes in.
                    float x = Mathf.Lerp(CryptPitX - 1.2f, CryptPitX, Mathf.Clamp01(_introT / 0.25f));
                    float y = g - 9f * _introT * _introT;
                    if (y > 1f) _iRonin?.Draw("fall", _introT, new Vector2(x, y), true, 1f, 1f);
                    else _iRonin?.Hide();
                    _curtain = Mathf.Clamp01((_introT - 0.35f) / 0.5f);
                    if (_introT >= 1.1f && _introT - dt < 1.1f) _shake = Mathf.Max(_shake, 0.7f);   // the thud below
                    if (_introT >= 1.6f && !_dialogue.Visible) GoIntro(IntroStep.End);
                    break;
                }
                case IntroStep.End:
                    _iAngel?.Hide();
                    _iRonin?.Hide();
                    _curtain = 1f;
                    if (_introT >= 0.8f) FinishIntro();
                    return;
            }
            UpdateIntroMoon();
            _hud.SetCurtain(_curtain);
        }

        private void DrawRebels(float[] at, int from, string anim)
        {
            for (int i = from; i < 3; i++) _iRebels[i]?.Draw(anim, _introT + i * 0.37f, new Vector2(at[i], IntroGround), false, 1f, 1f);
        }

        private void DrawGrief(float[] rebelAt)
        {
            _iRonin?.Draw("land", 0.12f, new Vector2(28.2f, IntroGround), true, 1f, 1f);
            _iDaughter?.Draw("death", 9f, new Vector2(29.2f, IntroGround), true, 1f, 1f);
            for (int i = 0; i < 3; i++) _iRebels[i]?.Draw("death", 9f, new Vector2(rebelAt[i], IntroGround), false, 1f, 1f);
        }

        /// <summary>Embers off the mob's torches (where the rebels' R mask, the flame, is lit).</summary>
        private void TorchEmbers(float dt)
        {
            _introFx -= dt;
            if (_introFx > 0f) return;
            _introFx = 0.06f;
            var r = _iRebels[Random.Range(0, 3)];
            if (r != null && r.RandomGlowPoint(Art.EmissiveChannel.R, out var p)) _effects.Embers(p, EmberColor, 1, 1.8f);
        }

        /// <summary>Keeps the moon at a fixed place in the sky (parallax-compensated, like the far landmarks), tinted.</summary>
        private void UpdateIntroMoon()
        {
            if (_moonGo == null) return;
            var cam = _pixelCam.CameraPosition;
            float plane = _pixelCam.PlaneDistance;
            void Place(GameObject go, float z, float size)
            {
                float k = (z - cam.z) / plane;
                go.transform.localPosition = new Vector3(cam.x + _moonOffset.x * k, cam.y + _moonOffset.y * k, z);
                go.transform.localScale = new Vector3(size * k, size * k, 1f);
            }
            Place(_moonGo, IntroMoonZ, IntroMoonSize);
            Place(_haloGo, IntroHaloZ, IntroMoonSize * 2.6f);
            var c = _moonTint;
            c.a = _moonAlpha;
            _moonMat.SetColor("_Color", c);
            var h = Color.Lerp(HaloSilver, _moonTint * 0.5f, 0.5f) * _moonAlpha;
            h.a = 1f;
            _haloMat.SetColor("_Color", h);
            bool on = _moonAlpha > 0.01f;
            if (_moonGo.activeSelf != on) { _moonGo.SetActive(on); _haloGo.SetActive(on); }
        }

        /// <summary>The intro's camera: scripted aim, shake on top.</summary>
        private void IntroCamera(float dt)
        {
            _shake = Mathf.Max(0f, _shake - dt * 1.5f);
            float sx = 0f, sy = 0f;
            if (!UiTheme.ReducedMotion && _shake > 0f)
            {
                sx = (Mathf.PerlinNoise(Time.time * 22f, 0.3f) - 0.5f) * _shake * 0.6f;
                sy = (Mathf.PerlinNoise(0.7f, Time.time * 22f) - 0.5f) * _shake * 0.6f;
            }
            _camX = _introCam.x;
            _camY = _introCam.y;
            _camera.transform.position = new Vector3(_camX + sx, _camY + sy, -10f);
            _pixelCam.SetTarget(new Vector2(_camX + sx, _camY + sy));
        }
    }
}
