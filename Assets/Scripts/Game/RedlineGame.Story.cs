using Redline.Core;
using Redline.Game.Render3D.Integration;
using UnityEngine;

namespace Redline.Game
{
    /// <summary>
    /// STORY MODE: its own map (Resources/Story01.txt, converted from the user's drawing by tools/story) with its own
    /// rules (RedlineSim.Story.cs: checkpoints, hook from the first checkpoint, levers and gates, fire traps, a crumbling
    /// bridge, a lift, placed enemies, no waves, no game over) and its boss, Big Tentacle Bill (RedlineSim.Boss.cs). It
    /// shares nothing with ENDLESS: no upgrades, perks, points or records. The hero is the Ronin until Bill is beaten;
    /// that unlocks the Reaper for the story (GameSettings StoryReaper) and returns to the title menu.
    /// </summary>
    public sealed partial class RedlineGame
    {
        private const string StoryLevel = "Story01";

        /// <summary>True while a story run is on.</summary>
        private bool _story;

        /// <summary>The character picked for ENDLESS, put back after a story run (-1: nothing to restore).</summary>
        private int _storySavedCharacter = -1;

        private StoryProps3D _storyProps;
        private BossView3D _bossView;
        private float _storyEndTimer;

        /// <summary>Deaths in this story run (saved with the progress; the story HUD shows it).</summary>
        public int StoryDeaths { get; private set; }

        /// <summary>A story run from the start of the map (the saved progress is left alone; see NewStory).</summary>
        private void StartStory() => StartStoryRun(false);

        /// <summary>CONTINUE: a story run from the saved checkpoint, with the saved levers pulled.</summary>
        private void ContinueStory() => StartStoryRun(true);

        /// <summary>NEW STORY: forgets the saved progress and starts from the beginning.</summary>
        private void NewStory()
        {
            ClearStoryProgress();
            StartStoryRun(false);
        }

        private void StartStoryRun(bool resume)
        {
            _storyMenu?.Hide();
            _tips?.Hide();
            _storyTime = 0f;
            StoryDeaths = resume ? GameSettings.Current.StoryDeaths : 0;
            _tipCooldown = 0f;
            var asset = Resources.Load<TextAsset>(StoryLevel);
            if (asset == null)
            {
                _mainMenu.SetNotice("STORY MAP IS MISSING");
                return;
            }
            _mainMenu.Hide();
            _screen.Hide();
            _audio.SetPaused(false);
            _story = true;
            _storyEndTimer = 0f;
            // The story's hero is the Ronin until Big Tentacle Bill is beaten; then the Reaper joins and the hero is the one
            // last picked at a checkpoint (StoryHero). The ENDLESS character is put back when the story ends.
            var hero = StoryHeroCharacter;
            if (_storySavedCharacter < 0) _storySavedCharacter = GameSettings.Current.Character;
            bool swap = GameSettings.Current.Character != (int)hero;
            GameSettings.Current.Character = (int)hero;
            // Story rules: the base tuning with the hero's weapon - no upgrades, no random waves.
            _runConfig = Upgrades.Apply(_config, _upgradeCfg, null);
            Characters.Apply(_runConfig, hero);
            _runConfig.randomWaves = 0;
            _run = default;
            _runEnded = true;   // nothing to award: story runs never reach the points / upgrade screen
            ExtrasNewRun();
            // Every story start opens with the intro on its own stage (RedlineGame.Intro.cs); the story map loads after it.
            var intro = IntroWanted ? Resources.Load<TextAsset>(IntroLevel) : null;
            Sim = new RedlineSim(_runConfig, TileMap.Parse((intro != null ? intro : asset).text));
            if (intro == null && resume) Sim.RestoreStoryProgress(GameSettings.Current.StoryCheckpoint, GameSettings.Current.StoryLevers);
            if (swap) BuildViews();   // also builds the arena
            OnLevelChanged();
            _tutorial.Hide();
            SetFlow(Flow.Playing);
            if (intro != null) StartIntro(resume);
            else ShowStoryOpening(resume);
        }

        /// <summary>The story map is up: the CHAPTER 1 card, and on CONTINUE the checkpoint it resumes from.</summary>
        private void ShowStoryOpening(bool resume)
        {
            _hud.ShowChapterCard(StoryChapter, StoryChapterName);
            if (resume && Sim.StoryCheckpoint >= 0) _hud.ShowCallout("CHECKPOINT " + (Sim.StoryCheckpoint + 1), new Color(0.95f, 0.9f, 0.8f));
        }

        /// <summary>The chapter card shown when the story starts (and on continuing it).</summary>
        public const string StoryChapter = "CHAPTER 1", StoryChapterName = "HELL";

        private MenuScreen _storyMenu;
        private StoryTips _tips;
        private float _storyTime, _tipCooldown;

        /// <summary>True when a story is saved part-way (a checkpoint reached or a lever pulled).</summary>
        private static bool HasStorySave => GameSettings.Current.StoryCheckpoint >= 0 || GameSettings.Current.StoryLevers != 0 || GameSettings.Current.StoryDeaths > 0;

        /// <summary>Evidence captures drive the story around the map: they must never touch the player's saved progress.</summary>
        private static bool CaptureRun =>
            !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("REDLINE_GAME3D_CAPTURE")) || RedlineCapture.Requested;

        /// <summary>The STORY MODE sub-menu: CONTINUE (from the saved checkpoint), NEW STORY, BACK.</summary>
        private void BuildStoryMenu()
        {
            _storyMenu = gameObject.AddComponent<MenuScreen>();
            _storyMenu.Init("StoryMenu", 90f, "STORY MODE", true);
            _storyMenu.AddItem("CONTINUE", ContinueStory);
            _storyMenu.AddItem("NEW STORY", NewStory);
            _storyMenu.AddItem("BACK", CloseStoryMenu);
            _storyMenu.Cancelled = CloseStoryMenu;
            _tips = gameObject.AddComponent<StoryTips>();
            _tips.Init();
            BuildDialogue();
        }

        /// <summary>STORY MODE from the title menu: straight into a new story when nothing is saved, else the sub-menu.</summary>
        private void OpenStoryMenu()
        {
            if (!HasStorySave)
            {
                StartStoryRun(false);
                return;
            }
            _mainMenu.Hide();
            int cp = GameSettings.Current.StoryCheckpoint;
            _storyMenu.SetNotice(cp >= 0 ? "SAVED AT CHECKPOINT " + (cp + 1) + "  -  NEW STORY STARTS OVER" : "NEW STORY STARTS OVER");
            _storyMenu.Show();
            SetFlow(_flow);   // the Enter that opened it must not also pick CONTINUE
        }

        private void CloseStoryMenu()
        {
            _storyMenu.Hide();
            _mainMenu.Show();
            SetFlow(_flow);
        }

        /// <summary>
        /// Teaching pop-ups: the first time a mechanic comes up near the player (StoryTipRules), its tip shows and the game
        /// waits; each tip is shown once ever (saved). Off with TUTORIAL HINTS in the settings, and during evidence captures.
        /// </summary>
        private void CheckStoryTips(float dt)
        {
            if (_tips == null || _tips.Visible || CaptureRun || !GameSettings.HintsEnabled) return;
            _tipCooldown -= dt;
            if (_tipCooldown > 0f) return;
            var s = GameSettings.Current;
            var tip = StoryTipRules.Due(Sim, s.StoryTips, _storyTime);
            if (!tip.HasValue) return;
            _tips.Show(tip.Value);
            s.StoryTips |= StoryTipRules.Bit(tip.Value);
            GameSettings.Save();
            _tipCooldown = 2.5f;   // never two pop-ups back to back
        }

        /// <summary>Saves the checkpoint reached and the levers pulled (not during evidence captures).</summary>
        private void SaveStoryProgress()
        {
            if (CaptureRun || Sim == null) return;
            var s = GameSettings.Current;
            s.StoryCheckpoint = Sim.StoryCheckpoint;
            s.StoryLevers = Sim.LeverMask;
            s.StoryDeaths = StoryDeaths;
            GameSettings.Save();
        }

        private void ClearStoryProgress()
        {
            if (CaptureRun) return;
            var s = GameSettings.Current;
            if (s.StoryCheckpoint < 0 && s.StoryLevers == 0 && s.StoryDeaths == 0) return;
            s.StoryCheckpoint = -1;
            s.StoryLevers = 0;
            s.StoryDeaths = 0;
            GameSettings.Save();
        }

        /// <summary>Leaves the story (pause menu, or the end of the story so far) for the title menu.</summary>
        private void ExitStory(string notice)
        {
            _tips?.Hide();
            StopEpilogue();
            StopIntro();
            _hud.SetHint(null);
            _story = false;
            _storyProps?.Dispose();
            _storyProps = null;
            _bossView?.Dispose();
            _bossView = null;
            _hud.SetBossBar(null, 0f, 0, 0);
            bool restore = _storySavedCharacter >= 0 && _storySavedCharacter != GameSettings.Current.Character;
            if (_storySavedCharacter >= 0) GameSettings.Current.Character = _storySavedCharacter;
            _storySavedCharacter = -1;
            ShowMainMenu(notice);
            if (restore) BuildViews();
        }

        /// <summary>Story feedback for one sim event (called from HandleEvents).</summary>
        private void OnStoryEvent(SimEvent ev, Vector2 at)
        {
            var warm = new Color(1f, 0.82f, 0.45f);
            switch (ev.Type)
            {
                case SimEventType.StoryCheckpoint:
                    _hud.ShowCallout("CHECKPOINT", warm);
                    SaveStoryProgress();
                    _effects.Sparks(at + new Vector2(0f, 1f), warm, 18, 5f);
                    break;
                case SimEventType.HookUnlocked:
                    _hud.ShowCallout("HOOK UNLOCKED  -  HOLD K / X", warm);
                    break;
                case SimEventType.LeverPulled:
                    SaveStoryProgress();
                    _hud.ShowCallout(ev.Detail > 0 ? "THE WAY UP IS OPEN" : "THE GATE IS OPEN", warm);
                    _shake = Mathf.Max(_shake, 0.25f);
                    break;
                case SimEventType.GateOpen:
                    _shake = Mathf.Max(_shake, 0.3f);
                    break;
                case SimEventType.BridgeCrumble:
                    _effects.Debris(at, new Color(0.35f, 0.25f, 0.15f), 5, 4f);
                    break;
                case SimEventType.StoryRespawn:
                    StoryDeaths++;
                    SaveStoryProgress();
                    _hud.ShowDeathCard();   // "THE MOON SHINES NO MORE" across the screen
                    _camX = Sim.Player.X;
                    _camY = Sim.Player.Y + 2.5f;
                    _prevRunId = -1;
                    break;
                case SimEventType.BossWake:
                    _hud.ShowCallout(StoryBoss.Name, new Color(0.9f, 0.25f, 0.3f));
                    _prevRunId = -1;   // the player was put in the middle of the room: no interpolation streak
                    _shake = Mathf.Max(_shake, 0.6f);
                    break;
                case SimEventType.BossSlam:
                    _shake = Mathf.Max(_shake, 0.7f);
                    _effects.Debris(at, new Color(0.3f, 0.2f, 0.1f), 14, 7f);
                    break;
                case SimEventType.BossTentacleHit:
                    BossIchor(at, 0.6f);
                    _shake = Mathf.Max(_shake, 0.15f);
                    break;
                case SimEventType.BossTentacleCut:
                {
                    BossIchor(at, 1.6f);
                    _shake = Mathf.Max(_shake, 0.45f);
                    int left = Sim.Boss != null ? Sim.Boss.TentaclesLeft : 0;
                    if (left > 0) _hud.ShowCallout(left + (left == 1 ? " TENTACLE LEFT" : " TENTACLES LEFT"), new Color(0.9f, 0.6f, 0.5f));
                    break;
                }
                case SimEventType.BossExposed:
                    _hud.ShowCallout("STRIKE THE BODY!", new Color(1f, 0.4f, 0.35f));
                    break;
                case SimEventType.BossHurt:
                    BossIchor(at, 0.8f);
                    break;
                case SimEventType.BossDefeated:
                    _hud.ShowCallout(StoryBoss.Name + " DEFEATED", warm);
                    _shake = Mathf.Max(_shake, 1f);
                    BossIchor(at, 3f);
                    break;
                case SimEventType.StoryComplete:
                    string deaths = StoryDeaths == 0 ? "NO DEATHS!" : StoryDeaths == 1 ? "1 DEATH" : StoryDeaths + " DEATHS";
                    _hud.ShowCallout(deaths, warm);
                    ClearStoryProgress();   // the story so far is done: the next one starts from the beginning
                    // The Reaper rises from Bill's ashes in the epilogue (unlocked now, so quitting the cutscene keeps it).
                    // The Reaper rises from Bill's ashes in the epilogue whenever the Ronin beat him (unlocked now, so quitting
                    // the cutscene keeps her); a Reaper run gets the angel's part only.
                    _epiReaperJoins = SelectedCharacter != PlayerCharacter.Reaper;
                    if (GameSettings.Current.StoryReaper != 1)
                    {
                        GameSettings.Current.StoryReaper = 1;
                        if (!CaptureRun) GameSettings.Save();
                    }
                    break;
            }
        }

        /// <summary>Per frame while a story run plays: props and boss follow the sim, the boss bar shows during the fight,
        /// and beating the boss starts the epilogue.</summary>
        private void StoryTick(float dt)
        {
            _storyTime += dt;
            CheckStoryTips(dt);
            CheckHeroSwap();
            _storyProps?.Sync(Sim, Time.time);
            _bossView?.Sync(Sim, Time.time);
            var b = Sim.Boss;
            if (b != null && b.Move != BossMove.Dormant)
                _hud.SetBossBar(StoryBoss.Name, b.Hp / Mathf.Max(1f, b.MaxHp), b.TentaclesLeft, StoryBoss.TentacleCount);
            else _hud.SetBossBar(null, 0f, 0, 0);
            if (Sim.State != SimState.Victory) return;
            // Bill is dead: the Angel of Death comes for his body (RedlineGame.Epilogue.cs), then back to the title.
            _storyEndTimer += dt;
            if (_storyEndTimer >= 0.5f) StartEpilogue();
        }

        private string _swapHint, _swapHintKey;
        private PlayerCharacter _swapHintFor;

        /// <summary>The story hero: the Ronin until the Reaper has joined, then the one picked at a checkpoint.</summary>
        private static PlayerCharacter StoryHeroCharacter =>
            GameSettings.Current.StoryReaper == 1 && GameSettings.Current.StoryHero == 1 ? PlayerCharacter.Reaper : PlayerCharacter.Ronin;

        /// <summary>
        /// Once the Reaper has joined: standing at a reached checkpoint shows "Q  SWAP TO REAPER" (the player's key), and
        /// the press swaps the hero - the story restarts at that checkpoint with the other one (progress and deaths kept).
        /// </summary>
        private void CheckHeroSwap()
        {
            bool can = GameSettings.Current.StoryReaper == 1 && Sim.CheckpointAtPlayer() >= 0 && !(_tips != null && _tips.Visible);
            var other = StoryHeroCharacter == PlayerCharacter.Reaper ? PlayerCharacter.Ronin : PlayerCharacter.Reaper;
            if (can)
            {
                string key = ControlLabels.Get(GameAction.Swap);
                if (!ReferenceEquals(key, _swapHintKey) || other != _swapHintFor || _swapHint == null)
                {
                    _swapHintKey = key;
                    _swapHintFor = other;
                    _swapHint = key + "  SWAP TO " + CharacterNames[(int)other];
                }
            }
            _hud.SetHint(can ? _swapHint : null);
            if (!can || !_input.SwapPressed) return;
            GameSettings.Current.StoryHero = other == PlayerCharacter.Reaper ? 1 : 0;
            if (CaptureRun) GameSettings.Current.StoryCheckpoint = Sim.StoryCheckpoint;   // captures never save, but resume reads it
            SaveStoryProgress();
            _hud.SetHint(null);
            StartStoryRun(true);
            _hud.ShowCallout(CharacterNames[(int)other], other == PlayerCharacter.Reaper ? new Color(0.85f, 0.75f, 1f) : new Color(0.95f, 0.9f, 0.8f));
            var p = Sim.Player;
            _effects.Pop(new Vector2(p.X, p.Y + 1f), new Color(1f, 0.6f, 0.3f), 2.5f, 0.4f);
            _effects.Sparks(new Vector2(p.X, p.Y + 1f), new Color(1f, 0.6f, 0.3f), 24, 5f);
        }

        /// <summary>Builds the story props and the boss for a story map's arena.</summary>
        private void BuildStoryProps()
        {
            _storyProps?.Dispose();
            _storyProps = null;
            _bossView?.Dispose();
            _bossView = null;
            if (!_render3D || Sim?.Map.Story == null || _arenaHost == null) return;
            _storyProps = new StoryProps3D(_arenaHost.transform, Sim.Map);
            if (Sim.Boss != null) _bossView = new BossView3D(_arenaHost.transform, Sim.Boss);
        }

        private float _baseFraming = -1f;

        /// <summary>
        /// While Big Tentacle Bill fights (or dies), the camera pulls back (framing height x2.3) and aims between the
        /// player and the boss so both stay in view; afterwards it eases back to the normal framing.
        /// </summary>
        private void StoryBossFraming(ref Vector2 focus, float dt)
        {
            if (_baseFraming < 0f) _baseFraming = _pixelCam.FramingHeight;
            var b = _story ? Sim.Boss : null;
            bool fight = b != null && b.Move != BossMove.Dormant;
            float target = fight ? _baseFraming * 2.3f : _baseFraming;
            _pixelCam.FramingHeight = Mathf.MoveTowards(_pixelCam.FramingHeight, target, dt * _baseFraming * 1.5f);
            if (!fight) return;
            focus = new Vector2(Mathf.Lerp(focus.x, b.Home.X, 0.58f), Mathf.Lerp(focus.y, b.FloorY + 3f, 0.6f));
        }

        /// <summary>Black ichor bursting from Big Tentacle Bill, pooling on its room's floor.</summary>
        private void BossIchor(Vector2 at, float amount)
        {
            var b = Sim.Boss;
            float floor = b != null ? ToDraw(new Vec2(at.x, b.FloorY)).y : at.y - 2f;
            _effects.Blood(at, Sim.Player.X < at.x ? 1f : -1f, floor, amount, true);
        }
    }
}
