using System.Collections.Generic;
using Redline.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Redline.Game.Render3D
{
    /// <summary>
    /// The gothic world (<see cref="Arena3DLook.Gothic"/>): every level is split into look zones (<see cref="ZoneMap"/>:
    /// crypt, castle, meadow, cathedral). Each zone has its own painted pixel-art backdrop - three parallax layers on
    /// camera-following quads (far opaque, mid and near cut out) - and its own wall / floor / platform textures, a trim
    /// along every top edge (cornice, mossy lip, turf with grass blades), a hang under every open underside (iron
    /// brackets, stalactites, ivy) and spikes (iron, crystal, thorns). Walking from one zone into another blends the
    /// backdrops, fog and ambient by how much of the view each zone fills, and gatehouses, a castle tower and the
    /// cathedral front mark the borders (Arena3DPortals.cs). Art: Resources/Art/Zones/&lt;zone&gt;/,
    /// painted by tools/art/zones/make_zone_art.py.
    /// </summary>
    public sealed partial class Arena3DRenderer
    {
        private const int ZoneCount = 4;
        /// <summary>Half size (cells) of the window around the camera whose open cells decide the zone blend.</summary>
        private const int BlendRadiusX = 9, BlendRadiusY = 6;
        /// <summary>How fast the blend follows the camera (1/s).</summary>
        private const float BlendEase = 2.5f;
        /// <summary>Backdrop layer quads span this many view widths (any aspect, guard band and drift included).</summary>
        private const float BackdropAspect = 2.6f;

        /// <summary>Per-layer: depth behind the play plane, horizontal scroll (world units per camera unit), vertical drift.</summary>
        private static readonly (string name, float z, float scroll, float drift)[] BackdropLayers =
        {
            ("far", 70f, 0.10f, 0.05f),
            ("mid", 38f, 0.24f, 0.12f),
            ("near", 16f, 0.5f, 0.22f),
        };

        /// <summary>A zone's art and tint (the folder under Resources/Art/Zones).</summary>
        private struct ZoneStyle
        {
            public string Folder;
            public float Gain;                     // albedo multiplier on the lit tiles
            public float Backdrop;                 // brightness of the painted backdrop (1 = as painted)
            public Color Fog, Ambient;
            public Color Collar, Shaft, Tip;       // spike sub-meshes
            public Color ShaftGlow, TipGlow;
            public float ShaftSmooth, ShaftMetal;
        }

        private static ZoneStyle Style(WorldZone z)
        {
            switch (z)
            {
                case WorldZone.Crypt:
                    return new ZoneStyle
                    {
                        Folder = "crypt", Gain = 1.9f, Backdrop = 1.6f,
                        Fog = new Color(0.07f, 0.13f, 0.14f), Ambient = new Color(0.46f, 0.54f, 0.57f),
                        Collar = new Color(0.08f, 0.12f, 0.14f), Shaft = new Color(0.22f, 0.6f, 0.6f), Tip = new Color(0.7f, 0.98f, 0.95f),
                        ShaftGlow = new Color(0.03f, 0.2f, 0.2f), TipGlow = new Color(0.25f, 0.55f, 0.55f), ShaftSmooth = 0.85f, ShaftMetal = 0.1f,
                    };
                case WorldZone.Meadow:
                    return new ZoneStyle
                    {
                        // night meadow (user 2026-11-27: dark, no sun): cold blue fog and moonlight-level ambient
                        Folder = "meadow", Gain = 1.3f, Backdrop = 1.25f,
                        Fog = new Color(0.06f, 0.07f, 0.1f), Ambient = new Color(0.36f, 0.37f, 0.45f),
                        Collar = new Color(0.1f, 0.075f, 0.07f), Shaft = new Color(0.14f, 0.1f, 0.09f), Tip = new Color(0.55f, 0.05f, 0.07f),
                        ShaftGlow = Color.black, TipGlow = new Color(0.15f, 0.01f, 0.02f), ShaftSmooth = 0.2f, ShaftMetal = 0f,
                    };
                case WorldZone.Cathedral:
                    return new ZoneStyle
                    {
                        Folder = "cathedral", Gain = 1.2f, Backdrop = 1.1f,
                        Fog = new Color(0.1f, 0.075f, 0.11f), Ambient = new Color(0.33f, 0.3f, 0.37f),
                        Collar = new Color(0.2f, 0.15f, 0.1f), Shaft = new Color(0.14f, 0.14f, 0.16f), Tip = new Color(0.55f, 0.03f, 0.05f),
                        ShaftGlow = Color.black, TipGlow = new Color(0.25f, 0.01f, 0.02f), ShaftSmooth = 0.6f, ShaftMetal = 0.9f,
                    };
                default:
                    return new ZoneStyle
                    {
                        Folder = "castle", Gain = 1.35f, Backdrop = 1.15f,
                        Fog = new Color(0.09f, 0.09f, 0.14f), Ambient = new Color(0.36f, 0.36f, 0.43f),
                        Collar = new Color(0.2f, 0.15f, 0.1f), Shaft = new Color(0.15f, 0.15f, 0.17f), Tip = new Color(0.55f, 0.03f, 0.05f),
                        ShaftGlow = Color.black, TipGlow = new Color(0.25f, 0.01f, 0.02f), ShaftSmooth = 0.6f, ShaftMetal = 0.9f,
                    };
            }
        }

        private sealed class ZoneSet
        {
            public ZoneStyle Style;
            public Material Front, Top, Side, Trim, Hang, Collar, Shaft, Tip;
            public Mesh Level, Deck, Spikes, Edges;
            public bool HasOpenCells;
            public Transform[] Layers;
            public Material[] LayerMats;
            public float[] LayerRepeat;   // world units per texture repeat at the reference distance
            public float[] LayerHeight;
            public float Weight, AnchorY;
        }

        private ZoneSet[] _zoneSets;
        private bool _zoneStarted;
        private readonly float[] _zoneTarget = new float[ZoneCount];
        private readonly int[] _zoneOrder = new int[ZoneCount];
        private Color _zoneFog, _zoneAmbient;

        private WorldZone ZoneAt(int x, int y) => _map.Zones.At(_map.WrapsX ? Wrap(x) : x, y);

        // ------------------------------------------------------------------------------------------------
        // Build
        // ------------------------------------------------------------------------------------------------

        /// <summary>Loads each zone's textures and builds its materials (after <see cref="SurfaceMaterials"/>).</summary>
        private void ZoneMaterials()
        {
            _zoneSets = new ZoneSet[ZoneCount];
            for (int i = 0; i < ZoneCount; i++)
            {
                var st = Style((WorldZone)i);
                var set = new ZoneSet { Style = st };
                Texture2D Load(string n)
                {
                    var t = Resources.Load<Texture2D>("Art/Zones/" + st.Folder + "/" + n);
                    if (t == null) { Debug.LogWarning($"[Zones] missing Art/Zones/{st.Folder}/{n}"); return null; }
                    t.filterMode = FilterMode.Point;
                    t.wrapMode = TextureWrapMode.Repeat;
                    return t;
                }
                var front = Load("front");
                var top = Load("top");
                var gain = Color.white * st.Gain;
                set.Front = Own(Proto3DMaterials.Lit3D("zoneFront_" + st.Folder, gain, 0.15f, 0f, front, OwnOrNull(NormalFromLuminance(front, 2.5f)), 1f));
                set.Top = Own(Proto3DMaterials.Lit3D("zoneTop_" + st.Folder, gain, 0.2f, 0f, top, OwnOrNull(NormalFromLuminance(top, 2f)), 1f));
                set.Trim = Own(Proto3DMaterials.Sprite("zoneTrim_" + st.Folder, Load("trim"), null, 0.15f));
                set.Trim.SetColor("_BaseColor", gain);
                set.Hang = Own(Proto3DMaterials.Sprite("zoneHang_" + st.Folder, Load("hang"), null, 0.1f));
                set.Hang.SetColor("_BaseColor", gain);
                // Side faces turned away from the key: the front plus a self-lit fill (as SplitShadedSides does).
                set.Side = Own(new Material(set.Front) { name = "zoneSide_" + st.Folder });
                set.Side.SetTexture("_EmissionMap", front);
                set.Side.SetColor("_EmissionColor", new Color(_look.FrontFill.r, _look.FrontFill.g, _look.FrontFill.b) * (st.Gain * _look.FasciaSideFill));
                set.Side.EnableKeyword("_EMISSION");
                set.Side.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                set.Collar = Own(Proto3DMaterials.Lit3D("zoneSpikeCollar_" + st.Folder, st.Collar, 0.4f, 0.5f));
                set.Shaft = Own(Proto3DMaterials.Lit3D("zoneSpike_" + st.Folder, st.Shaft, st.ShaftSmooth, st.ShaftMetal, emissionColor: st.ShaftGlow));
                set.Tip = Own(Proto3DMaterials.Lit3D("zoneSpikeTip_" + st.Folder, st.Tip, 0.6f, 0.2f, emissionColor: st.TipGlow));
                _zoneSets[i] = set;
            }
        }

        /// <summary>
        /// Level boxes, floor deck, spikes and edge trims per zone (replaces the single level mesh). Boxes are merged
        /// only within one zone, so a wall that runs from the crypt into the castle changes texture at the border.
        /// </summary>
        private void BuildZoneLevelMeshes()
        {
            int w = _map.Width, h = _map.Height;
            var boxes = new List<Mesh>[ZoneCount];
            var decks = new List<Mesh>[ZoneCount];
            for (int i = 0; i < ZoneCount; i++) { boxes[i] = new List<Mesh>(); decks[i] = new List<Mesh>(); }
            var zone = new int[w, h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                zone[x, y] = (int)ZoneAt(x, y);
                if (!_map.IsSolid(x, y)) _zoneSets[zone[x, y]].HasOpenCells = true;
            }

            var used = new bool[w, h];
            for (int y = 1; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (used[x, y] || !_map.IsSolid(x, y)) continue;
                int z = zone[x, y];
                int xe = x;
                while (xe + 1 < w && _map.IsSolid(xe + 1, y) && !used[xe + 1, y] && zone[xe + 1, y] == z) xe++;
                int ye = y;
                bool grow = true;
                while (grow && ye + 1 < h)
                {
                    for (int k = x; k <= xe; k++) if (!_map.IsSolid(k, ye + 1) || used[k, ye + 1] || zone[k, ye + 1] != z) { grow = false; break; }
                    if (grow) ye++;
                }
                for (int yy = y; yy <= ye; yy++) for (int k = x; k <= xe; k++) used[k, yy] = true;
                float depth = 5f + Hash01(RingRunStart(x, ye), ye, 11) * 3f;
                RecordBox(x, xe + 1, y, ye + 1, depth);
                boxes[z].Add(Proto3DMeshes.ChamferBox(new Vector3(x, y, -0.5f), new Vector3(xe + 1, ye + 1, depth), 0.18f, 4f));
            }

            // Floor deck: per run of the floor row and zone, extended past the ends of non-ring maps.
            ForEachRun(0, (x0, x1) =>
            {
                int s = x0;
                while (s < x1)
                {
                    int z = zone[s, 0], e = s;
                    while (e < x1 && zone[e, 0] == z) e++;
                    float a = s, b = e;
                    if (!_map.WrapsX) { if (s == 0) a -= 40f; if (e == w) b += 40f; }
                    decks[z].Add(Proto3DMeshes.ChamferBox(new Vector3(a, -40f, _look.DeckNear), new Vector3(b, FloorTop, _look.DeckFar), 0.25f, 4f));
                    s = e;
                }
            });

            for (int i = 0; i < ZoneCount; i++)
            {
                var set = _zoneSets[i];
                set.Level = Own(boxes[i].Count > 0 ? Proto3DMeshes.MergeTwoSub(boxes[i], "level_" + set.Style.Folder) : new Mesh());
                var keepFront = _fasciaMat;
                _fasciaMat = set.Front;                  // SplitShadedSides keys its side material off _fasciaMat
                SplitShadedSides(set.Level);
                _fasciaMat = keepFront;
                set.Deck = Own(decks[i].Count > 0 ? Proto3DMeshes.MergeTwoSub(decks[i], "deck_" + set.Style.Folder) : new Mesh());
                int zi = i;
                set.Spikes = Own(ChromeSpikes((x, y) => zone[x, y] == zi));
                set.Edges = Own(EdgeMesh(zone, zi));
            }
            _levelMesh = Own(new Mesh());
            _deckMesh = Own(new Mesh());
            _spikeMesh = Own(new Mesh());
        }

        /// <summary>
        /// Trim and hang quads of one zone, just in front of the blocks' faces. Sub-mesh 0: a 1-unit strip over every
        /// top edge (its top quarter stands above the walking surface); sub-mesh 1: a 1-unit strip under every
        /// underside with open space below. UV u = x / 4 (the strips are 4 units per repeat).
        /// </summary>
        private Mesh EdgeMesh(int[,] zone, int zi)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var nrm = new List<Vector3>();
            var tris = new[] { new List<int>(), new List<int>() };
            const float z = -0.56f;
            void Quad(int sub, float x0, float x1, float y0, float y1)
            {
                int i = v.Count;
                v.Add(new Vector3(x0, y0, z)); v.Add(new Vector3(x0, y1, z)); v.Add(new Vector3(x1, y1, z)); v.Add(new Vector3(x1, y0, z));
                uv.Add(new Vector2(x0 / 4f, 0f)); uv.Add(new Vector2(x0 / 4f, 1f)); uv.Add(new Vector2(x1 / 4f, 1f)); uv.Add(new Vector2(x1 / 4f, 0f));
                for (int k = 0; k < 4; k++) nrm.Add(Vector3.back);
                tris[sub].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            int w = _map.Width, h = _map.Height;
            for (int y = 0; y < h; y++)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    int x = 0;
                    while (x < w)
                    {
                        bool Edge(int cx) => zone[cx, y] == zi && _map.IsSolid(cx, y) &&
                                             (pass == 0 ? y + 1 < h && !_map.IsSolid(cx, y + 1) : y > 1 && !_map.IsSolid(cx, y - 1));
                        if (!Edge(x)) { x++; continue; }
                        int x0 = x;
                        while (x < w && Edge(x)) x++;
                        if (pass == 0) Quad(0, x0 - 0.04f, x + 0.04f, y + 0.25f, y + 1.25f);
                        else Quad(1, x0, x, y - 1f, y);
                    }
                }
            }
            var m = new Mesh { name = "zoneEdges", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(nrm);
            m.subMeshCount = 2;
            m.SetTriangles(tris[0], 0);
            m.SetTriangles(tris[1], 1);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Draws every zone's level pieces into one ring copy.</summary>
        private void BuildZoneCopy(Transform copy)
        {
            foreach (var set in _zoneSets)
            {
                string n = set.Style.Folder;
                if (set.Level.vertexCount > 0) Filled(MeshGo("level_" + n, copy, set.Level, set.Front, set.Top, set.Side));
                if (set.Deck.vertexCount > 0) Filled(Hidden(MeshGo("deck_" + n, copy, set.Deck, set.Front, set.Top)));
                if (set.Spikes.vertexCount > 0) Filled(MeshGo("spikes_" + n, copy, set.Spikes, set.Collar, set.Shaft, set.Tip));
                if (set.Edges.vertexCount > 0) NoShadow(Filled(MeshGo("edges_" + n, copy, set.Edges, set.Trim, set.Hang)));
            }
        }

        /// <summary>The painted backdrop layers of every zone that has open cells (replaces the ink landscape).</summary>
        private void ZoneBackdrops()
        {
            _cityRows = new Transform[0];
            _cityPeriod = new float[0];
            float tan = Mathf.Tan(16f * Mathf.Deg2Rad);
            for (int i = 0; i < ZoneCount; i++)
            {
                var set = _zoneSets[i];
                int n = BackdropLayers.Length;
                set.Layers = new Transform[n];
                set.LayerMats = new Material[n];
                set.LayerRepeat = new float[n];
                set.LayerHeight = new float[n];
                if (!set.HasOpenCells) continue;
                for (int k = 0; k < n; k++)
                {
                    var L = BackdropLayers[k];
                    var tex = Resources.Load<Texture2D>("Art/Zones/" + set.Style.Folder + "/" + L.name);
                    if (tex == null) continue;
                    tex.filterMode = FilterMode.Point;
                    tex.wrapMode = TextureWrapMode.Repeat;
                    float qh = 2f * (L.z + PlaneDistance) * tan * 1.12f, qw = qh * BackdropAspect;
                    float repeat = qh * tex.width / tex.height;
                    var mat = Own(Proto3DMaterials.FxMat("zoneBg_" + set.Style.Folder + "_" + L.name, tex, Color.white, 1, 0f, 0f, -150 + k * 2));
                    mat.mainTextureScale = new Vector2(qw / repeat, 1f);
                    var go = MeshGo("zoneBg_" + set.Style.Folder + "_" + L.name, _root, Own(Proto3DMeshes.Quad(qw, qh)), mat);
                    NoShadow(Hidden(go));
                    go.SetActive(false);
                    set.Layers[k] = go.transform;
                    set.LayerMats[k] = mat;
                    set.LayerRepeat[k] = repeat;
                    set.LayerHeight[k] = qh;
                }
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Per frame
        // ------------------------------------------------------------------------------------------------

        /// <summary>
        /// Blends the zones by where the camera looks: the open cells in a window around it vote (nearer cells count
        /// more), so walking through a doorway or down a shaft fades the next zone's backdrop, fog and light in over a
        /// few cells instead of switching at once. The weights ease (no flicker on a border); the zone with the most
        /// weight draws underneath, the others over it at their share.
        /// </summary>
        private void ZoneUpdate(float dt, Vector3 cameraPos)
        {
            if (_zoneSets == null) return;
            for (int i = 0; i < ZoneCount; i++) _zoneTarget[i] = 0f;
            float total = 0f;
            int cx0 = Mathf.FloorToInt(cameraPos.x), cy0 = Mathf.FloorToInt(cameraPos.y);
            for (int sy = -BlendRadiusY; sy <= BlendRadiusY; sy++)
            {
                int y = cy0 + sy;
                if (y < 0 || y >= _map.Height) continue;
                float wy = 1f - Mathf.Abs(sy) / (BlendRadiusY + 1f);
                for (int sx = -BlendRadiusX; sx <= BlendRadiusX; sx++)
                {
                    int x = cx0 + sx;
                    if (_map.WrapsX) x = Wrap(x);
                    else if (x < 0 || x >= _map.Width) continue;
                    if (_map.IsSolid(x, y)) continue;
                    float wgt = wy * (1f - Mathf.Abs(sx) / (BlendRadiusX + 1f));
                    _zoneTarget[(int)_map.Zones.At(x, y)] += wgt;
                    total += wgt;
                }
            }
            bool first = !_zoneStarted;
            if (total <= 0f)
            {
                if (first) _zoneTarget[(int)ZoneAt(cx0, cy0)] = 1f;
                else for (int i = 0; i < ZoneCount; i++) _zoneTarget[i] = _zoneSets[i].Weight;   // inside a wall: hold
            }
            else for (int i = 0; i < ZoneCount; i++) _zoneTarget[i] /= total;

            float ease = first ? 1f : 1f - Mathf.Exp(-dt * BlendEase);
            for (int i = 0; i < ZoneCount; i++)
            {
                var s = _zoneSets[i];
                float before = s.Weight;
                s.Weight = Mathf.Lerp(s.Weight, _zoneTarget[i], ease);
                if (s.Weight < 0.002f) s.Weight = 0f;
                if (before <= 0f && s.Weight > 0f) s.AnchorY = cameraPos.y;   // its layers start level with the view
            }
            _zoneStarted = true;

            // Draw order: heaviest underneath at full strength, each next one over it at its share of the total so far.
            for (int i = 0; i < ZoneCount; i++) _zoneOrder[i] = i;
            for (int i = 1; i < ZoneCount; i++)
                for (int j = i; j > 0 && _zoneSets[_zoneOrder[j]].Weight > _zoneSets[_zoneOrder[j - 1]].Weight; j--)
                    (_zoneOrder[j], _zoneOrder[j - 1]) = (_zoneOrder[j - 1], _zoneOrder[j]);
            float cum = 0f;
            for (int r = 0; r < ZoneCount; r++)
            {
                var s = _zoneSets[_zoneOrder[r]];
                cum += s.Weight;
                float alpha = r == 0 ? (s.Weight > 0f ? 1f : 0f) : (cum > 0f ? s.Weight / cum : 0f);
                if (s.Layers == null) continue;
                for (int k = 0; k < s.Layers.Length; k++)
                {
                    var t = s.Layers[k];
                    if (t == null) continue;
                    bool on = alpha > 0.002f;
                    if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
                    if (!on) continue;
                    var m = s.LayerMats[k];
                    int queue = (int)RenderQueue.Transparent - 150 + r * 8 + k * 2;   // odd queues stay free: the intro moon sits at -149 (RedlineGame.Intro.cs)
                    if (m.renderQueue != queue) m.renderQueue = queue;
                    var L = BackdropLayers[k];
                    float scale = Mathf.Max(1f, (L.z - cameraPos.z) / (L.z + PlaneDistance));
                    float lim = 0.05f * s.LayerHeight[k];
                    float drift = Mathf.Clamp((s.AnchorY - cameraPos.y) * L.drift, -lim, lim);
                    t.localPosition = new Vector3(cameraPos.x, cameraPos.y + drift * scale, L.z);
                    t.localScale = new Vector3(scale, scale, 1f);
                    m.mainTextureOffset = new Vector2(cameraPos.x * L.scroll / s.LayerRepeat[k], 0f);
                    float g = s.Style.Backdrop;
                    m.SetColor("_Color", new Color(g, g, g, alpha));
                }
            }

            // Fog and ambient: the zones' own, mixed by weight.
            Color fog = Color.black, amb = Color.black;
            float sum = 0f;
            for (int i = 0; i < ZoneCount; i++)
            {
                float wz = _zoneSets[i].Weight;
                if (wz <= 0f) continue;
                fog += _zoneSets[i].Style.Fog * wz;
                amb += _zoneSets[i].Style.Ambient * wz;
                sum += wz;
            }
            if (sum <= 0f) return;
            fog /= sum; amb /= sum;
            if (first || !Approximately(_zoneFog, fog) || !Approximately(_zoneAmbient, amb))
            {
                _zoneFog = fog;
                _zoneAmbient = amb;
                ApplyZoneTint();
            }
        }

        private T OwnOrNull<T>(T o) where T : Object => o == null ? null : Own(o);

        private static bool Approximately(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.002f && Mathf.Abs(a.g - b.g) < 0.002f && Mathf.Abs(a.b - b.b) < 0.002f;

        private void ApplyZoneTint()
        {
            RenderSettings.fogColor = _zoneFog;
            RenderSettings.ambientLight = _zoneAmbient;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(_zoneAmbient);
            RenderSettings.ambientProbe = sh;
        }

        /// <summary>
        /// A tangent-space normal map from a pixel-art texture's luminance (brighter = raised), wrapping at the edges,
        /// so the lit tiles pick up relief from their painted joints and cracks. Null when the texture is unreadable.
        /// </summary>
        private static Texture2D NormalFromLuminance(Texture2D src, float strength)
        {
            if (src == null || !src.isReadable) return null;
            int w = src.width, h = src.height;
            var px = src.GetPixels32();
            var lum = new float[w * h];
            for (int i = 0; i < px.Length; i++) lum[i] = (0.3f * px[i].r + 0.59f * px[i].g + 0.11f * px[i].b) / 255f;
            float L(int x, int y) => lum[((y % h + h) % h) * w + ((x % w + w) % w)];
            var o = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (L(x + 1, y) - L(x - 1, y)) * strength;
                float dy = (L(x, y + 1) - L(x, y - 1)) * strength;
                var n = new Vector3(-dx, -dy, 1f).normalized;
                o[y * w + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255f), (byte)((n.y * 0.5f + 0.5f) * 255f), (byte)((n.z * 0.5f + 0.5f) * 255f), 255);
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true)
            {
                name = src.name + "_normal", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat,
            };
            t.SetPixels32(o);
            t.Apply(false, true);
            return t;
        }
    }
}
