using System;

namespace Redline.Core
{
    /// <summary>
    /// Endless-mode score. Every kill is worth points by enemy difficulty (<see cref="PointsFor"/>: a grunt 50, a brute
    /// 250, a wave boss ten times its kind). Kills that follow each other within <c>scoreComboWindow</c> seconds, without
    /// the player taking a hit, build a streak; from the 8th streak kill on the points are multiplied (x2, then +1 every
    /// further 8 kills, up to <c>scoreComboMaxMultiplier</c>). A hit, or a pause longer than the window, ends the streak.
    /// </summary>
    /// <example><code>
    /// var score = new ScoreKeeper(cfg);
    /// score.OnKill(EnemyKind.Grunt, false);   // +50, streak 1
    /// score.Tick(dt);                          // every step: the combo window runs out
    /// score.OnHurt();                          // streak back to 0
    /// </code></example>
    public sealed class ScoreKeeper
    {
        private readonly RedlineConfig _cfg;

        public ScoreKeeper(RedlineConfig cfg) => _cfg = cfg ?? throw new ArgumentNullException(nameof(cfg));

        /// <summary>Points scored this run.</summary>
        public int Score { get; private set; }

        /// <summary>Kills in the current streak (0 = none).</summary>
        public int Streak { get; private set; }

        /// <summary>Seconds left for the next kill to keep the streak going.</summary>
        public float StreakTimer { get; private set; }

        /// <summary>Multiplier the next streak kill would get if it came now (1 = none yet).</summary>
        public int Multiplier => MultiplierFor(Streak, _cfg);

        /// <summary>Points awarded by the last kill (after the multiplier).</summary>
        public int LastPoints { get; private set; }

        /// <summary>Clears everything for a new run.</summary>
        public void Reset()
        {
            Score = 0;
            Streak = 0;
            StreakTimer = 0f;
            LastPoints = 0;
        }

        /// <summary>Counts down the combo window; when it runs out the streak ends.</summary>
        public void Tick(float dt)
        {
            if (StreakTimer <= 0f) return;
            StreakTimer -= dt;
            if (StreakTimer <= 0f)
            {
                StreakTimer = 0f;
                Streak = 0;
            }
        }

        /// <summary>The player took a hit: the streak ends (the score stays).</summary>
        public void OnHurt()
        {
            Streak = 0;
            StreakTimer = 0f;
        }

        /// <summary>Scores a kill; returns the points it gave.</summary>
        public int OnKill(EnemyKind kind, bool boss)
        {
            Streak = StreakTimer > 0f ? Streak + 1 : 1;
            StreakTimer = _cfg.scoreComboWindow;
            int basePoints = PointsFor(kind, boss, _cfg);
            long pts = (long)basePoints * MultiplierFor(Streak, _cfg);
            LastPoints = (int)Math.Min(pts, int.MaxValue);
            Score = (int)Math.Min((long)Score + LastPoints, int.MaxValue);
            return LastPoints;
        }

        /// <summary>Base points of one kill (before the combo multiplier).</summary>
        public static int PointsFor(EnemyKind kind, bool boss, RedlineConfig cfg)
        {
            int p = kind switch
            {
                EnemyKind.Grunt => cfg.scoreGrunt,
                EnemyKind.Drone => cfg.scoreDrone,
                EnemyKind.Shooter => cfg.scoreShooter,
                EnemyKind.Kamikaze => cfg.scoreKamikaze,
                EnemyKind.Shield => cfg.scoreShield,
                EnemyKind.Summoner => cfg.scoreSummoner,
                EnemyKind.Brute => cfg.scoreBrute,
                _ => cfg.scoreGrunt
            };
            return boss ? p * cfg.scoreBossMultiplier : p;
        }

        /// <summary>Multiplier for the <paramref name="streak"/>-th kill in a row: 1 below 8, x2 from 8, x3 from 16, ... capped.</summary>
        public static int MultiplierFor(int streak, RedlineConfig cfg)
        {
            int step = Math.Max(1, cfg.scoreComboKillsPerStep);
            return Math.Min(Math.Max(1, cfg.scoreComboMaxMultiplier), 1 + Math.Max(0, streak) / step);
        }
    }
}
