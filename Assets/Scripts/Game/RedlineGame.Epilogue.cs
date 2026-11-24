using Redline.Core;
using Redline.Game.Render3D.Integration;
using UnityEngine;

namespace Redline.Game
{
    /// <summary>
    /// STORY EPILOGUE after Big Tentacle Bill dies: the Angel of Death (Bill's master; a teaser for a later boss) flies
    /// down beside the corpse, burns it with her flaming greatsword, says her disciple is dead and threatens to burn the
    /// hero too after one more mistake, and flies off. When the Ronin beat Bill, the Reaper then rises
    /// from the ashes and joins: from then on the story hero can be swapped at checkpoints (CheckHeroSwap in RedlineGame.Story.cs).
    /// The sim does not step while it plays; the pause menu still works (QUIT leaves it, the unlock is already saved).
    /// </summary>
    public sealed partial class RedlineGame
    {
        private enum EpiStep { Off, Wait, Descend, Arrive, Raise, Strike, Burn, Threat, Leave, Rise, Join, End }

        private const string AngelName = "ANGEL OF DEATH";
        private const float AngelScale = 2f;
        // Sword fire: outer flames (R mask) deep orange-red, their hot cores (B mask) yellow-white; eyes and heart red.
        private static readonly Color AngelFire = new Color(1f, 0.24f, 0.02f) * 1.45f;
        private static readonly Color AngelEyes = new Color(1f, 0.08f, 0.1f) * 5f;
        private static readonly Color AngelHoly = new Color(1f, 0.55f, 0.1f) * 1.6f;
        private static readonly Color EmberColor = new Color(1f, 0.3f, 0.04f);
        private static readonly Color FireColor = new Color(1f, 0.5f, 0.12f);

        private EpiStep _epi;
        private float _epiT;
        private int _epiLine;
        private bool _epiReaperJoins;
        private float _epiFx, _swordFx;
        private NpcSprite3D _angel, _reaperNpc;
        private StoryDialogue _dialogue;

        /// <summary>True while the epilogue plays (the sim holds).</summary>
        private bool EpilogueActive => _epi != EpiStep.Off;

        private void BuildDialogue()
        {
            _dialogue = gameObject.AddComponent<StoryDialogue>();
            _dialogue.Init();
        }

        private void StartEpilogue()
        {
            _epi = EpiStep.Wait;
            _epiT = 0f;
            _epiLine = 0;
            _hud.SetBossBar(null, 0f, 0, 0);
            _hud.SetHint(null);
            _dialogue.AutoAdvance = CaptureRun ? 1.1f : 0f;
            DisposeEpilogueViews();
            if (_render3D && _arenaHost != null)
            {
                _angel = new NpcSprite3D(_arenaHost.transform, "Art/Characters/Angel/angel", AngelFire, AngelEyes, AngelHoly) { Z = 0.35f };
                if (_epiReaperJoins)
                    _reaperNpc = new NpcSprite3D(_arenaHost.transform, Ronin.BakedRoninView.ReaperSheetPath,
                        new Color(1f, 0.25f, 0.2f) * 2.6f, new Color(1f, 0.2f, 0.2f) * 6f, new Color(0.6f, 0.8f, 1f) * 1.1f) { Z = 0.2f };
            }
        }

        private void DisposeEpilogueViews()
        {
            _angel?.Dispose();
            _angel = null;
            _reaperNpc?.Dispose();
            _reaperNpc = null;
        }

        /// <summary>Stops the epilogue (leaving the story) and removes its sprites and speech.</summary>
        private void StopEpilogue()
        {
            _epi = EpiStep.Off;
            _dialogue?.Hide();
            DisposeEpilogueViews();
        }

        private void Go(EpiStep step)
        {
            _epi = step;
            _epiT = 0f;
            _epiLine = 0;
        }

        /// <summary>Plays the lines one after another; true once the last one was closed.</summary>
        private bool Lines(params (string who, string text, Color color)[] lines)
        {
            if (_dialogue.Visible) return false;
            if (_epiLine >= lines.Length) return true;
            var l = lines[_epiLine++];
            _dialogue.Say(l.who, l.text, l.color);
            return false;
        }

        /// <summary>Per frame while the epilogue plays (the sim is held, the views keep following it).</summary>
        private void EpilogueTick(float dt)
        {
            _epiT += dt;
            _storyProps?.Sync(Sim, Time.time);
            _bossView?.Sync(Sim, Time.time);
            var b = Sim.Boss;
            if (b == null)
            {
                FinishEpilogue();
                return;
            }
            string hero = SelectedCharacter == PlayerCharacter.Reaper ? "REAPER" : "RONIN";
            float side = Sim.Player.X < b.Body.X ? 1f : -1f;   // she lands on the far side of the corpse
            float floor = b.FloorY;
            var spot = new Vector2(b.Body.X + side * 2.6f, floor);
            bool faceRight = side < 0f;
            var red = UiTheme.BloodBright;

            SwordFire(dt);
            switch (_epi)
            {
                case EpiStep.Wait:
                    if (_epiT >= 0.8f) Go(EpiStep.Descend);
                    break;
                case EpiStep.Descend:
                {
                    float k = Mathf.Clamp01(_epiT / 2.2f);
                    float e = 1f - (1f - k) * (1f - k) * (1f - k);
                    _angel?.Draw("fly", _epiT, spot + new Vector2(side * 2f * (1f - e), 13f * (1f - e)), faceRight, AngelScale, Mathf.Clamp01(_epiT * 2f));
                    if (k >= 1f)
                    {
                        _shake = Mathf.Max(_shake, 0.35f);
                        _effects.Dust(spot, 14, 0f);
                        Go(EpiStep.Arrive);
                    }
                    break;
                }
                case EpiStep.Arrive:
                    _angel?.Draw("idle", _epiT, spot, faceRight, AngelScale, 1f);
                    if (_epiT > 0.6f && Lines((AngelName, "So... my disciple has fallen.", red),
                                              (AngelName, "Bill was my pupil. And you cut him down like a weed.", red)))
                        Go(EpiStep.Raise);
                    break;
                case EpiStep.Raise:
                    _angel?.Draw("raise", _epiT, spot, faceRight, AngelScale, 1f);
                    if (_epiT >= 1.15f) Go(EpiStep.Strike);
                    break;
                case EpiStep.Strike:
                    _angel?.Draw("strike", _epiT, spot, faceRight, AngelScale, 1f);
                    if (_epiT >= 0.22f && _epiT - dt < 0.22f) EpilogueImpact(b);
                    if (_epiT >= 0.6f) Go(EpiStep.Burn);
                    break;
                case EpiStep.Burn:
                {
                    _angel?.Draw("strike", 1f, spot, faceRight, AngelScale, 1f);   // holds the blade in the pyre
                    float k = Mathf.Clamp01(_epiT / 2.8f);
                    if (_bossView != null) _bossView.Burn = k;
                    BurnEffects(b, 1f - k * 0.6f, dt);
                    if (k >= 1f) Go(EpiStep.Threat);
                    break;
                }
                case EpiStep.Threat:
                    _angel?.Draw("idle", _epiT, spot, faceRight, AngelScale, 1f);
                    BurnEffects(b, 0.25f, dt);
                    if (Lines((AngelName, "Ash. As all my failures become.", red),
                              (AngelName, "Make one more mistake, " + hero + "... and I will burn you too.", red)))
                        Go(EpiStep.Leave);
                    break;
                case EpiStep.Leave:
                {
                    float k = Mathf.Clamp01(_epiT / 1.8f);
                    BurnEffects(b, 0.25f, dt);
                    _angel?.Draw("fly", _epiT, spot + new Vector2(side * 3f * k * k, 16f * k * k), faceRight, AngelScale, 1f - Mathf.Clamp01((k - 0.7f) / 0.3f));
                    if (k >= 1f)
                    {
                        _angel?.Hide();
                        Go(_epiReaperJoins ? EpiStep.Rise : EpiStep.End);
                    }
                    break;
                }
                case EpiStep.Rise:
                {
                    // The ashes stir and glow, the Reaper's body forms lying in them, then she gets up (her death backwards).
                    var at = new Vector2(b.Body.X, floor);
                    bool face = Sim.Player.X > b.Body.X;
                    const float Form = 1.4f, GetUpRate = 0.55f;
                    float getUp = _reaperNpc != null ? _reaperNpc.Duration("death") / GetUpRate : 1.5f;
                    float form = Mathf.Clamp01(_epiT / Form);
                    if (_reaperNpc != null)
                    {
                        _reaperNpc.Flash = new Color(1f, 0.5f, 0.15f, 0.9f * (1f - Mathf.Clamp01((_epiT - Form * 0.5f) / (Form + getUp * 0.5f))));
                        _reaperNpc.Draw("death", Mathf.Max(0f, _epiT - Form) * GetUpRate, at, face, 1f, form, reverse: true);
                    }
                    _epiFx -= dt;
                    if (_epiFx <= 0f)
                    {
                        _epiFx = 0.05f;
                        _effects.Embers(at + new Vector2(Random.Range(-1f, 1f), 0.3f), FireColor, 2, 2.5f);
                    }
                    if (_epiT - dt < Form && _epiT >= Form)
                    {
                        _effects.Pop(at + new Vector2(0f, 0.6f), FireColor, 3.5f, 0.5f);
                        _shake = Mathf.Max(_shake, 0.35f);
                    }
                    if (_epiT >= Form + getUp + 0.3f) Go(EpiStep.Join);
                    break;
                }
                case EpiStep.Join:
                {
                    _reaperNpc?.Draw("idle", _epiT, new Vector2(b.Body.X, floor), Sim.Player.X > b.Body.X, 1f, 1f);
                    var violet = new Color(0.8f, 0.7f, 1f);
                    if (Lines(("REAPER", "Bleh...", violet),
                              ("REAPER", "Blerrgh... blargh!", violet),
                              ("REAPER", "...", violet),
                              ("REAPER", "Oh, Ronin... thank you for saving me.", violet),
                              ("REAPER", "On my journey to bring order back to this kingdom, I was slain by Bill.", violet),
                              ("REAPER", "But as she burned him, it seems a drop of her power fell on my remains... and brought me back.", violet),
                              ("REAPER", "If you allow it, I will join you - and take my revenge.", violet)))
                    {
                        _hud.ShowCallout("THE REAPER JOINS YOU  -  SWAP HEROES AT CHECKPOINTS", violet);
                        Go(EpiStep.End);
                    }
                    break;
                }
                case EpiStep.End:
                    if (_reaperNpc != null)
                        _reaperNpc.Draw("idle", _epiT + 1f, new Vector2(b.Body.X, floor), Sim.Player.X > b.Body.X, 1f, 1f);
                    if (_epiT >= (_epiReaperJoins ? 3f : 1.2f)) FinishEpilogue();
                    break;
            }
        }

        /// <summary>The angel's burning sword sheds embers and flame licks from its flames (where the R mask is lit).</summary>
        private void SwordFire(float dt)
        {
            if (_angel == null) return;
            _swordFx -= dt;
            while (_swordFx <= 0f)
            {
                _swordFx += 0.025f;
                if (!_angel.RandomGlowPoint(Art.EmissiveChannel.R, out var at)) { _swordFx = 0.025f; return; }
                _effects.Embers(at, EmberColor, 1, 2.2f);
            }
        }

        /// <summary>The burning blade hits the corpse.</summary>
        private void EpilogueImpact(StoryBoss b)
        {
            var at = new Vector2(b.Body.X, b.FloorY + 0.6f);
            _shake = Mathf.Max(_shake, 1f);
            _effects.Flash(0.45f);
            _effects.Pop(at, FireColor, 6f, 0.6f);
            _effects.Sparks(at, FireColor, 46, 9f);
            _effects.Debris(at, new Color(0.08f, 0.06f, 0.06f), 12, 6f);
        }

        /// <summary>Flames and embers over the corpse while it burns (strength 0..1).</summary>
        private void BurnEffects(StoryBoss b, float strength, float dt)
        {
            _epiFx -= dt;
            if (_epiFx > 0f || strength <= 0.01f) return;
            _epiFx = Mathf.Lerp(0.16f, 0.03f, strength);
            float w = b.Radius * 1.1f;
            var at = new Vector2(b.Body.X + Random.Range(-w, w), b.FloorY + Random.Range(0.2f, 1.6f) * (0.5f + strength));
            _effects.Sparks(at, FireColor, Mathf.CeilToInt(8 * strength), 5f);
            _effects.Pop(at, Random.value < 0.5f ? FireColor : new Color(1f, 0.25f, 0.05f), 1.8f + 2.6f * strength, 0.45f);
            if (Random.value < 0.25f) _effects.Debris(at, new Color(0.1f, 0.09f, 0.09f), 2, 2f);
        }

        private void FinishEpilogue()
        {
            bool joined = _epiReaperJoins;
            StopEpilogue();
            ExitStory(joined
                ? "BIG TENTACLE BILL IS DEAD  -  THE REAPER JOINS YOU: SWAP HEROES AT CHECKPOINTS"
                : "BIG TENTACLE BILL IS DEAD  -  THE ANGEL OF DEATH IS WATCHING");
        }
    }
}
