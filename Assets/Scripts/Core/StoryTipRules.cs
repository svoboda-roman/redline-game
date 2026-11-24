using System;

namespace Redline.Core
{
    /// <summary>The mechanics the story teaches in pop-ups, each once (replaces the old tutorial level).</summary>
    public enum StoryTip
    {
        Move,
        Attack,
        Slide,
        Spikes,
        Checkpoint,
        Lever,
        Fire,
        Bridge,
        Lift,
        Boss,
    }

    /// <summary>
    /// When each story tip comes up: the first time its mechanic is in play near the player. Pure rules (the game shows
    /// the pop-up and remembers which were shown as bits of a mask). Order of priority when several are due: the boss,
    /// the first checkpoint (hook), movement, then what is closest at hand.
    /// </summary>
    /// <example><code>
    /// var tip = StoryTipRules.Due(sim, shownMask, storyTime);
    /// if (tip.HasValue) { Show(tip.Value); shownMask |= StoryTipRules.Bit(tip.Value); }
    /// </code></example>
    public static class StoryTipRules
    {
        public static int Bit(StoryTip t) => 1 << (int)t;

        public static bool Shown(int mask, StoryTip t) => (mask & Bit(t)) != 0;

        /// <summary>The tip to show now, or null. <paramref name="storyTime"/> = seconds since this story run started.</summary>
        public static StoryTip? Due(RedlineSim sim, int shownMask, float storyTime)
        {
            var s = sim?.Map.Story;
            if (s == null) return null;
            var p = sim.Player;
            bool Want(StoryTip t) => !Shown(shownMask, t);

            if (Want(StoryTip.Boss) && sim.Boss != null && sim.Boss.Move != BossMove.Dormant) return StoryTip.Boss;
            if (Want(StoryTip.Checkpoint) && sim.HookUnlocked && sim.StoryCheckpoint >= 0) return StoryTip.Checkpoint;
            if (Want(StoryTip.Move) && storyTime >= 0.4f) return StoryTip.Move;
            if (!Shown(shownMask, StoryTip.Move)) return null;   // movement first, always

            if (Want(StoryTip.Spikes) && Near(sim.Map, p, 5, Tile.Spike)) return StoryTip.Spikes;
            if (Want(StoryTip.Lever))
                foreach (var l in s.Levers) if (MathF.Abs(l.X - p.X) < 8f && MathF.Abs(l.Y - p.Y) < 6f) return StoryTip.Lever;
            if (Want(StoryTip.Fire))
                foreach (var f in s.FireCells) if (MathF.Abs(f.x + 0.5f - p.X) < 9f && MathF.Abs(f.y + 0.5f - p.Y) < 7f) return StoryTip.Fire;
            if (Want(StoryTip.Bridge))
                foreach (var b in s.BridgeCells) if (MathF.Abs(b.x + 0.5f - p.X) < 7f && MathF.Abs(b.y + 1f - p.Y) < 6f) return StoryTip.Bridge;
            if (Want(StoryTip.Lift))
                foreach (var t in s.Lifts) if (p.X > t.MinX - 7f && p.X < t.MaxX + 7f && p.Y > t.Bottom - 3f && p.Y < t.Top + 3f) return StoryTip.Lift;
            if (Want(StoryTip.Attack))
                foreach (var e in sim.Enemies) if (e.Alive && MathF.Abs(e.X - p.X) < 12f && MathF.Abs(e.Y - p.Y) < 6f) return StoryTip.Attack;
            if (Want(StoryTip.Slide) && Shown(shownMask, StoryTip.Attack) && storyTime > 45f) return StoryTip.Slide;
            return null;
        }

        private static bool Near(TileMap map, Player p, int r, Tile tile)
        {
            int cx = (int)MathF.Floor(p.X), cy = (int)MathF.Floor(p.Y);
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if (map.Get(x, y) == tile) return true;
            return false;
        }
    }
}
