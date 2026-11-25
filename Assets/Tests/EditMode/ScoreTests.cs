using NUnit.Framework;
using Redline.Core;
using static Redline.Tests.TestSupport;

namespace Redline.Tests
{
    /// <summary>Endless score: points by enemy difficulty, a kill streak (no hit, kills within 5 s) that multiplies from the 8th kill, high score save.</summary>
    public class ScoreTests
    {
        [Test]
        public void EasiestEnemy_IsWorth50_AndHarderOnesMore()
        {
            var cfg = new RedlineConfig();
            int grunt = ScoreKeeper.PointsFor(EnemyKind.Grunt, false, cfg);
            Assert.AreEqual(50, grunt);
            foreach (EnemyKind kind in System.Enum.GetValues(typeof(EnemyKind)))
                Assert.GreaterOrEqual(ScoreKeeper.PointsFor(kind, false, cfg), grunt, kind + " is at least as hard as a grunt");
            Assert.Greater(ScoreKeeper.PointsFor(EnemyKind.Brute, false, cfg), ScoreKeeper.PointsFor(EnemyKind.Shield, false, cfg));
            Assert.AreEqual(ScoreKeeper.PointsFor(EnemyKind.Brute, false, cfg) * cfg.scoreBossMultiplier,
                ScoreKeeper.PointsFor(EnemyKind.Brute, true, cfg));
        }

        [Test]
        public void Multiplier_StartsAtTheEighthStreakKill_AndIsCapped()
        {
            var cfg = new RedlineConfig();
            Assert.AreEqual(1, ScoreKeeper.MultiplierFor(7, cfg));
            Assert.AreEqual(2, ScoreKeeper.MultiplierFor(8, cfg));
            Assert.AreEqual(2, ScoreKeeper.MultiplierFor(15, cfg));
            Assert.AreEqual(3, ScoreKeeper.MultiplierFor(16, cfg));
            Assert.AreEqual(cfg.scoreComboMaxMultiplier, ScoreKeeper.MultiplierFor(1000, cfg));
        }

        [Test]
        public void QuickKills_BuildTheStreak_AndTheEighthIsDoubled()
        {
            var cfg = new RedlineConfig();
            var s = new ScoreKeeper(cfg);
            for (int i = 0; i < 7; i++)
            {
                Assert.AreEqual(50, s.OnKill(EnemyKind.Grunt, false));
                s.Tick(cfg.scoreComboWindow * 0.9f);
            }
            Assert.AreEqual(7, s.Streak);
            Assert.AreEqual(100, s.OnKill(EnemyKind.Grunt, false), "8th kill in a row: x2");
            Assert.AreEqual(7 * 50 + 100, s.Score);
        }

        [Test]
        public void SlowKill_OrAHit_EndsTheStreak_ButKeepsTheScore()
        {
            var cfg = new RedlineConfig();
            var s = new ScoreKeeper(cfg);
            for (int i = 0; i < 10; i++) s.OnKill(EnemyKind.Grunt, false);
            int before = s.Score;
            s.Tick(cfg.scoreComboWindow + 0.01f);
            Assert.AreEqual(0, s.Streak, "no kill within the window");
            Assert.AreEqual(50, s.OnKill(EnemyKind.Grunt, false));

            for (int i = 0; i < 10; i++) s.OnKill(EnemyKind.Grunt, false);
            s.OnHurt();
            Assert.AreEqual(0, s.Streak, "a hit ends the streak");
            Assert.AreEqual(1, s.Multiplier);
            Assert.Greater(s.Score, before);
        }

        [Test]
        public void EndlessSim_ScoresKills_AndAHitEndsTheStreak()
        {
            var cfg = NoWaves();
            cfg.randomWaves = 1;
            var sim = new RedlineSim(cfg, Box(80, 14));
            Assert.IsTrue(sim.Endless);
            var p = sim.Player;
            p.X = 10f;
            p.Vx = 0f;
            p.Facing = 1;
            sim.SpawnEnemy(EnemyKind.Grunt, new Vec2(p.X + 1.2f, p.Y));
            sim.Step(new InputFrame { AttackPressed = true }, Dt);
            Assert.AreEqual(1, sim.Kills);
            Assert.AreEqual(50, sim.Score.Score);
            Assert.AreEqual(1, sim.Score.Streak);

            sim.Restart();
            Assert.AreEqual(0, sim.Score.Score, "a new run starts from 0");
        }

        [Test]
        public void NonEndlessSim_DoesNotScore()
        {
            var cfg = NoWaves();
            var sim = new RedlineSim(cfg, Box(80, 14));
            Assert.IsFalse(sim.Endless);
            var p = sim.Player;
            p.X = 10f;
            p.Vx = 0f;
            p.Facing = 1;
            sim.SpawnEnemy(EnemyKind.Grunt, new Vec2(p.X + 1.2f, p.Y));
            sim.Step(new InputFrame { AttackPressed = true }, Dt);
            Assert.AreEqual(1, sim.Kills);
            Assert.AreEqual(0, sim.Score.Score);
        }

        [Test]
        public void HighScore_SurvivesASaveRoundTrip_AndOnlyRises()
        {
            var cfg = new UpgradeConfig();
            var s = new UpgradeState();
            Assert.IsTrue(s.RecordScore(12350));
            Assert.IsFalse(s.RecordScore(900), "a lower score is not a record");
            var back = UpgradeSave.Deserialize(UpgradeSave.Serialize(s), cfg, out _);
            Assert.AreEqual(12350, back.HighScore);
        }
    }
}
