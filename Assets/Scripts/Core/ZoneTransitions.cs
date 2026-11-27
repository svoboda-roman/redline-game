using System;
using System.Collections.Generic;

namespace Redline.Core
{
    /// <summary>The names the title card shows when the player walks into a zone.</summary>
    public static class ZoneNames
    {
        /// <summary>Title of <paramref name="zone"/> (upper case, as the card shows it).</summary>
        public static string Title(WorldZone zone)
        {
            switch (zone)
            {
                case WorldZone.Crypt: return "THE FORGOTTEN CRYPT";
                case WorldZone.Meadow: return "MEADOW OF WHITE LILIES";
                case WorldZone.Cathedral: return "CATHEDRAL OF THE RED MOON";
                default: return "THE HOLLOW CASTLE";
            }
        }
    }

    /// <summary>
    /// Follows which zone the player is in. A step over a border does not flip it back and forth: the new zone counts only
    /// once the player stands <see cref="Margin"/> cells inside it (both sides of the body's centre are in it).
    /// </summary>
    public sealed class ZoneTracker
    {
        /// <summary>How far (cells) past a border the player must be before the zone changes.</summary>
        public const float Margin = 1.0f;

        /// <summary>Height above the feet the zone is read at (about the body's middle).</summary>
        public const float BodyMid = 0.8f;

        private readonly ZoneMap _zones;
        private bool _started;

        /// <summary>The zone the player is in (valid after the first <see cref="Update"/>).</summary>
        public WorldZone Current { get; private set; }

        /// <summary>A tracker over <paramref name="zones"/>.</summary>
        public ZoneTracker(ZoneMap zones) { _zones = zones ?? new ZoneMap(); }

        /// <summary>
        /// Moves the tracker to the player's feet at (<paramref name="x"/>, <paramref name="y"/>). True on the first call
        /// (the zone the level starts in) and whenever the player has entered another zone.
        /// </summary>
        public bool Update(float x, float y)
        {
            float my = y + BodyMid;
            var here = _zones.At(x, my);
            if (!_started)
            {
                _started = true;
                Current = here;
                return true;
            }
            if (here == Current) return false;
            if (_zones.At(x - Margin, my) != here || _zones.At(x + Margin, my) != here
                || _zones.At(x, my - Margin) != here || _zones.At(x, my + Margin) != here) return false;
            Current = here;
            return true;
        }
    }

    /// <summary>
    /// An opening where the walkable space of one zone meets another's: a doorway (<see cref="Side"/>, the zones side by
    /// side across the border line x = <see cref="Line"/>) or a shaft (zones above each other, border y = <see cref="Line"/>).
    /// <see cref="Min"/>..<see cref="Max"/> is the open span along the border (world units, cell edges).
    /// </summary>
    public readonly struct ZonePortal
    {
        /// <summary>Zone on the low side (left of a doorway, below a shaft).</summary>
        public readonly WorldZone Low;
        /// <summary>Zone on the high side (right of a doorway, above a shaft).</summary>
        public readonly WorldZone High;
        /// <summary>True for a doorway (border is vertical), false for a shaft (border is horizontal).</summary>
        public readonly bool Side;
        /// <summary>The border's x (doorway) or y (shaft).</summary>
        public readonly int Line;
        /// <summary>Open span along the border: y range of a doorway, x range of a shaft (Max exclusive).</summary>
        public readonly int Min, Max;

        /// <summary>A portal.</summary>
        public ZonePortal(WorldZone low, WorldZone high, bool side, int line, int min, int max)
        {
            Low = low; High = high; Side = side; Line = line; Min = min; Max = max;
        }

        /// <summary>Readable form for tests and logs.</summary>
        public override string ToString() => $"{Low}->{High} {(Side ? "door x" : "shaft y")}={Line} [{Min},{Max})";
    }

    /// <summary>Finds the <see cref="ZonePortal"/>s of a level (where the renderer puts gatehouses, arches and towers).</summary>
    public static class ZonePortals
    {
        /// <summary>
        /// Every opening between two zones: neighbouring open cells (not solid) whose zones differ, grouped into runs along
        /// the same border line.
        /// </summary>
        public static List<ZonePortal> Find(TileMap map)
        {
            var result = new List<ZonePortal>();
            if (map == null || map.Zones.RectCount == 0) return result;
            var zones = map.Zones;
            bool Open(int x, int y) => x >= 0 && y >= 0 && x < map.Width && y < map.Height && !map.IsSolid(x, y);

            // Doorways: cell (x, y) and (x + 1, y), border x + 1. Runs go up the column.
            for (int x = 0; x + 1 < map.Width; x++)
            {
                int start = -1; WorldZone lo = default, hi = default;
                for (int y = 0; y <= map.Height; y++)
                {
                    bool edge = y < map.Height && Open(x, y) && Open(x + 1, y) && zones.At(x, y) != zones.At(x + 1, y);
                    bool same = edge && start >= 0 && zones.At(x, y) == lo && zones.At(x + 1, y) == hi;
                    if (start >= 0 && !same) { result.Add(new ZonePortal(lo, hi, true, x + 1, start, y)); start = -1; }
                    if (edge && start < 0) { start = y; lo = zones.At(x, y); hi = zones.At(x + 1, y); }
                }
            }
            // Shafts: cell (x, y) and (x, y + 1), border y + 1. Runs go along the row.
            for (int y = 0; y + 1 < map.Height; y++)
            {
                int start = -1; WorldZone lo = default, hi = default;
                for (int x = 0; x <= map.Width; x++)
                {
                    bool edge = x < map.Width && Open(x, y) && Open(x, y + 1) && zones.At(x, y) != zones.At(x, y + 1);
                    bool same = edge && start >= 0 && zones.At(x, y) == lo && zones.At(x, y + 1) == hi;
                    if (start >= 0 && !same) { result.Add(new ZonePortal(lo, hi, false, y + 1, start, x)); start = -1; }
                    if (edge && start < 0) { start = x; lo = zones.At(x, y); hi = zones.At(x, y + 1); }
                }
            }
            return Merge(result);
        }

        /// <summary>Most cells a ledge or step may break an opening by and still leave it one opening (one gate).</summary>
        public const int MergeGap = 2;

        /// <summary>Joins runs on the same border line that a ledge or a step splits by at most <see cref="MergeGap"/> cells.</summary>
        private static List<ZonePortal> Merge(List<ZonePortal> runs)
        {
            var merged = new List<ZonePortal>();
            foreach (var r in runs)
            {
                int i = merged.FindIndex(m => m.Side == r.Side && m.Line == r.Line && m.Low == r.Low && m.High == r.High
                                              && r.Min <= m.Max + MergeGap && m.Min <= r.Max + MergeGap);
                if (i < 0) { merged.Add(r); continue; }
                var m0 = merged[i];
                merged[i] = new ZonePortal(m0.Low, m0.High, m0.Side, m0.Line, Math.Min(m0.Min, r.Min), Math.Max(m0.Max, r.Max));
            }
            return merged;
        }
    }
}
