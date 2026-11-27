using System;
using System.Collections.Generic;
using System.Globalization;

namespace Redline.Core
{
    /// <summary>The look of a part of the world: backdrop, wall / platform textures and spikes (visual only).</summary>
    public enum WorldZone
    {
        /// <summary>Gothic castle hall: lancet windows, arcades, banners; cut stone and oak beams.</summary>
        Castle,
        /// <summary>Underground crypt caves: stalactites, glowing crystals; raw rock, crystal spikes.</summary>
        Crypt,
        /// <summary>Open meadow under the dusk sky, the castle on a far hill; earth and turf, thorn brambles.</summary>
        Meadow,
        /// <summary>The cathedral at the top (Bill's arena): the castle's stone with rose windows and candelabra.</summary>
        Cathedral,
    }

    /// <summary>A big background building placed by a ';landmark' line (visual only).</summary>
    public enum LandmarkKind
    {
        /// <summary>A castle tower with battlements and lit windows, standing behind the play space.</summary>
        Tower,
        /// <summary>The cathedral's front: buttresses, a tall lancet arch and red glass windows.</summary>
        Facade,
    }

    /// <summary>A landmark: kind and the cell its base stands on (x = its centre).</summary>
    public readonly struct ZoneLandmark
    {
        /// <summary>What is built.</summary>
        public readonly LandmarkKind Kind;
        /// <summary>Centre x and base y (cells).</summary>
        public readonly int X, Y;

        /// <summary>A landmark.</summary>
        public ZoneLandmark(LandmarkKind kind, int x, int y) { Kind = kind; X = x; Y = y; }
    }

    /// <summary>
    /// Which <see cref="WorldZone"/> each cell of a level belongs to, from the level's ';zone' lines:
    /// <c>;zone castle</c> sets the default (castle when there is none) and
    /// <c>;zone crypt 0 0 55 31</c> claims the cells x0..x1, y0..y1 inclusive (y up, as <see cref="TileMap"/>).
    /// The first rectangle that holds a cell wins. <c>;landmark tower 226 30</c> places a background building
    /// (<see cref="LandmarkKind"/>) centred on x with its base on y, where the zones meet.
    /// </summary>
    /// <example><code>
    /// var zones = ZoneMap.Parse(new[] { ";zone meadow", ";zone crypt 0 0 9 9" });
    /// zones.At(3, 4);   // Crypt
    /// zones.At(30, 4);  // Meadow
    /// </code></example>
    public sealed class ZoneMap
    {
        private readonly List<(WorldZone zone, int x0, int y0, int x1, int y1)> _rects;
        private readonly List<ZoneLandmark> _landmarks;

        /// <summary>The level's ';landmark' buildings, in file order.</summary>
        public IReadOnlyList<ZoneLandmark> Landmarks => _landmarks;

        /// <summary>Zone of every cell outside the rectangles.</summary>
        public WorldZone Default { get; }

        /// <summary>Number of zone rectangles.</summary>
        public int RectCount => _rects.Count;

        /// <summary>A map with no rectangles: every cell is <paramref name="fallback"/>.</summary>
        public ZoneMap(WorldZone fallback = WorldZone.Castle) : this(fallback, new List<(WorldZone, int, int, int, int)>(), new List<ZoneLandmark>()) { }

        private ZoneMap(WorldZone fallback, List<(WorldZone, int, int, int, int)> rects, List<ZoneLandmark> landmarks)
        {
            Default = fallback;
            _rects = rects;
            _landmarks = landmarks;
        }

        /// <summary>Zone of cell (<paramref name="x"/>, <paramref name="y"/>).</summary>
        public WorldZone At(int x, int y)
        {
            foreach (var r in _rects)
                if (x >= r.x0 && x <= r.x1 && y >= r.y0 && y <= r.y1)
                    return r.zone;
            return Default;
        }

        /// <summary>Zone of the cell holding the world point (<paramref name="x"/>, <paramref name="y"/>).</summary>
        public WorldZone At(float x, float y) => At((int)MathF.Floor(x), (int)MathF.Floor(y));

        /// <summary>True when the directive is a ';zone' or ';landmark' line.</summary>
        public static bool IsZoneLine(string directive) => Is(directive, ";zone") || Is(directive, ";landmark");

        private static bool Is(string directive, string word) =>
            directive == word || directive.StartsWith(word + " ", StringComparison.Ordinal) || directive.StartsWith(word + "\t", StringComparison.Ordinal);

        /// <summary>Builds the map from ';zone' lines (other lines are ignored). Throws <see cref="FormatException"/> on a bad line.</summary>
        public static ZoneMap Parse(IEnumerable<string> lines)
        {
            var fallback = WorldZone.Castle;
            var rects = new List<(WorldZone, int, int, int, int)>();
            var landmarks = new List<ZoneLandmark>();
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (!IsZoneLine(line)) continue;
                var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (Is(line, ";landmark"))
                {
                    if (parts.Length != 4 || !Enum.TryParse(parts[1], true, out LandmarkKind kind) || !Enum.IsDefined(typeof(LandmarkKind), kind)
                        || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int lx)
                        || !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int ly))
                        throw new FormatException($"';landmark' takes tower|facade x y: '{line}'");
                    landmarks.Add(new ZoneLandmark(kind, lx, ly));
                    continue;
                }
                if (parts.Length != 2 && parts.Length != 6)
                    throw new FormatException($"';zone' takes a name, or a name and x0 y0 x1 y1: '{line}'");
                if (!Enum.TryParse(parts[1], true, out WorldZone zone) || !Enum.IsDefined(typeof(WorldZone), zone))
                    throw new FormatException($"unknown zone '{parts[1]}' (castle, crypt, meadow, cathedral)");
                if (parts.Length == 2) { fallback = zone; continue; }
                var n = new int[4];
                for (int i = 0; i < 4; i++)
                    if (!int.TryParse(parts[i + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out n[i]))
                        throw new FormatException($"zone bounds must be whole numbers: '{line}'");
                if (n[2] < n[0] || n[3] < n[1]) throw new FormatException($"zone rectangle is empty: '{line}'");
                rects.Add((zone, n[0], n[1], n[2], n[3]));
            }
            return new ZoneMap(fallback, rects, landmarks);
        }
    }
}
