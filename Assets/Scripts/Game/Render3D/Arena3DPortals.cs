using System.Collections.Generic;
using Redline.Core;
using UnityEngine;

namespace Redline.Game.Render3D
{
    /// <summary>
    /// Buildings that make the zone borders read as places rather than a cut (<see cref="Arena3DLook.Gothic"/> only):
    /// every opening between two zones (<see cref="ZonePortals"/>) gets a stone gate with a pointed arch just behind the
    /// play plane (a raised portcullis in a doorway, an arch over a shaft), and the level's ';landmark' lines raise a
    /// castle tower (battlements, lit lancet windows, slate roof, a stretch of curtain wall) or the cathedral's front
    /// (buttresses with pinnacles, a tall lancet door, red glass windows, a rose window) in the background.
    /// </summary>
    public sealed partial class Arena3DRenderer
    {
        private Material _portalIron, _portalGlow, _portalRed, _portalDark, _portalRoof;

        /// <summary>Builds the gates and landmarks (after <see cref="ZoneMaterials"/>; not on ring maps).</summary>
        private void ZonePortalProps()
        {
            if (_zoneSets == null || _map.WrapsX) return;
            var portals = ZonePortals.Find(_map);
            var landmarks = _map.Zones.Landmarks;
            if (portals.Count == 0 && landmarks.Count == 0) return;

            _portalIron = Own(Proto3DMaterials.Lit3D("portalIron", new Color(0.09f, 0.09f, 0.1f), 0.55f, 0.85f));
            _portalGlow = Own(Proto3DMaterials.Lit3D("portalGlow", new Color(0.2f, 0.12f, 0.05f), 0.3f, 0f, emissionColor: new Color(2.4f, 1.3f, 0.45f)));
            _portalRed = Own(Proto3DMaterials.Lit3D("portalRedGlass", new Color(0.2f, 0.02f, 0.03f), 0.6f, 0f, emissionColor: new Color(1.9f, 0.16f, 0.2f)));
            _portalDark = Own(Proto3DMaterials.Lit3D("portalDark", new Color(0.02f, 0.015f, 0.025f), 0.1f, 0f));
            _portalRoof = Own(Proto3DMaterials.Lit3D("portalRoof", new Color(0.12f, 0.13f, 0.17f), 0.35f, 0.2f));

            var root = new GameObject("zonePortals").transform;
            root.SetParent(_root, false);
            int n = 0;
            foreach (var p in portals) Gate(root, p, n++);
            foreach (var l in landmarks)
            {
                if (l.Kind == LandmarkKind.Tower) Tower(root, l.X + 0.5f, l.Y, n++);
                else Facade(root, l.X + 0.5f, l.Y, n++);
            }
        }

        /// <summary>The stone of a gate between two zones: the cathedral's when it leads there, else the castle's.</summary>
        private ZoneSet GateStone(ZonePortal p) =>
            _zoneSets[(int)(p.Low == WorldZone.Cathedral || p.High == WorldZone.Cathedral ? WorldZone.Cathedral : WorldZone.Castle)];

        private static void Box(List<Mesh> parts, float x0, float y0, float x1, float y1, float z0, float z1, float uv = 4f) =>
            parts.Add(Proto3DMeshes.ChamferBox(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), 0.05f, uv));

        /// <summary>Half width of a pointed arch's opening at height fraction <paramref name="t"/> (0 at the springing, 1 at the apex).</summary>
        private static float ArchHalf(float half, float t) => t <= 0f ? half : t >= 1f ? 0f : half * Mathf.Cos(t * Mathf.PI * 0.5f);

        /// <summary>
        /// A wall cx ± outer wide from <paramref name="yBase"/> to <paramref name="yTop"/> with a pointed-arch opening
        /// cx ± inner wide whose sides rise straight to <paramref name="spring"/> and meet at <paramref name="apex"/>,
        /// built from 0.5-unit courses (stepped like pixel art).
        /// </summary>
        private static void ArchWall(List<Mesh> parts, float cx, float outer, float inner, float yBase, float spring, float apex, float yTop, float z0, float z1)
        {
            Box(parts, cx - outer, yBase, cx - inner, spring, z0, z1);
            Box(parts, cx + inner, yBase, cx + outer, spring, z0, z1);
            const float course = 0.5f;
            for (float y = spring; y < yTop - 0.01f; y += course)
            {
                float y1 = Mathf.Min(y + course, yTop);
                float hw = ArchHalf(inner, (y + course * 0.5f - spring) / Mathf.Max(0.5f, apex - spring));
                if (hw < 0.12f) { Box(parts, cx - outer, y, cx + outer, y1, z0, z1); continue; }
                Box(parts, cx - outer, y, cx - hw, y1, z0, z1);
                Box(parts, cx + hw, y, cx + outer, y1, z0, z1);
            }
        }

        private void Place(Transform root, string name, List<Mesh> parts, params Material[] mats)
        {
            if (parts.Count == 0) return;
            var go = MeshGo(name, root, Own(Proto3DMeshes.MergeTwoSub(parts, name)), mats);
            Filled(go);
        }

        /// <summary>A gatehouse arch just behind the play plane where two zones meet.</summary>
        private void Gate(Transform root, ZonePortal p, int id)
        {
            var stone = GateStone(p);
            var wall = new List<Mesh>();
            var iron = new List<Mesh>();
            var glow = new List<Mesh>();
            const float z0 = 0.45f, z1 = 1.5f;
            if (p.Side)
            {
                // Doorway: the arch spans the border, its sides rise from the floor, the apex just under the ceiling.
                float cx = p.Line, y0 = p.Min, top = p.Max;
                float h = top - y0, inner = 1.7f, outer = 2.7f;
                float spring = y0 + Mathf.Max(1.8f, h * 0.45f), apex = top - 0.25f;
                ArchWall(wall, cx, outer, inner, y0 - 0.5f, spring, apex, top + 3f, z0, z1);
                // Plinths and capitals stand proud of the wall.
                foreach (float s in new[] { -1f, 1f })
                {
                    float a = cx + s * inner, b = cx + s * outer;
                    Box(wall, Mathf.Min(a, b) - 0.15f, y0, Mathf.Max(a, b) + 0.15f, y0 + 0.6f, z0 - 0.2f, z1);
                    Box(wall, Mathf.Min(a, b) - 0.15f, spring - 0.3f, Mathf.Max(a, b) + 0.15f, spring, z0 - 0.2f, z1);
                    // A torch on each pillar.
                    float tx = cx + s * (inner + outer) * 0.5f;
                    Box(iron, tx - 0.08f, y0 + 1.6f, tx + 0.08f, y0 + 2.1f, z0 - 0.45f, z0 - 0.2f);
                    Box(glow, tx - 0.13f, y0 + 2.1f, tx + 0.13f, y0 + 2.45f, z0 - 0.48f, z0 - 0.22f);
                }
                // The raised portcullis: bars hanging in the top of the arch, their spiked ends above head height.
                float barBottom = Mathf.Max(spring - 0.4f, y0 + 2.4f);
                for (float bx = -inner + 0.3f; bx < inner - 0.2f; bx += 0.42f)
                {
                    float t = Mathf.Acos(Mathf.Clamp01(Mathf.Abs(bx) / inner)) / (Mathf.PI * 0.5f);
                    float barTop = spring + t * (apex - spring);
                    if (barTop - barBottom < 0.3f) continue;
                    Box(iron, cx + bx - 0.05f, barBottom, cx + bx + 0.05f, barTop, 0.95f, 1.05f, 1f);
                }
                Box(iron, cx - inner, barBottom + 0.35f, cx + inner, barBottom + 0.45f, 0.9f, 0.95f, 1f);
            }
            else
            {
                // Shaft: an arch framing the way up (or down) through the border, its feet set into the shaft walls.
                float cx = (p.Min + p.Max) * 0.5f, half = (p.Max - p.Min) * 0.5f;
                float inner = Mathf.Max(0.8f, half - 0.35f), outer = half + 0.6f;
                float spring = p.Line - 0.5f, apex = p.Line + Mathf.Clamp(half * 1.1f, 1.5f, 4f);
                ArchWall(wall, cx, outer, inner, p.Line - 3.5f, spring, apex, apex + 1.5f, z0, z1);
                foreach (float s in new[] { -1f, 1f })
                {
                    float a = cx + s * inner, b = cx + s * outer;
                    Box(wall, Mathf.Min(a, b) - 0.15f, spring - 0.3f, Mathf.Max(a, b) + 0.15f, spring, z0 - 0.2f, z1);
                }
                // A lantern hanging from the apex on a chain.
                Box(iron, cx - 0.03f, apex - 1.3f, cx + 0.03f, apex, 1.0f, 1.06f, 1f);
                Box(iron, cx - 0.2f, apex - 1.75f, cx + 0.2f, apex - 1.3f, 0.85f, 1.2f, 1f);
                Box(glow, cx - 0.13f, apex - 1.7f, cx + 0.13f, apex - 1.35f, 0.82f, 1.17f, 1f);
            }
            Place(root, "gate" + id, wall, stone.Front, stone.Top);
            Place(root, "gateIron" + id, iron, _portalIron, _portalIron);
            Place(root, "gateGlow" + id, glow, _portalGlow, _portalGlow);
        }

        /// <summary>
        /// A group for a background landmark at depth <paramref name="z"/>, scaled so one local unit looks one cell big
        /// when the camera is level with it; local y 0 is the camera's height over a player standing on
        /// <paramref name="ground"/> (the ground itself is local y -<see cref="LandmarkEye"/>).
        /// </summary>
        private Transform LandmarkRoot(Transform root, string name, float x, float ground, float z)
        {
            float s = (z + PlaneDistance) / PlaneDistance;
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.localPosition = new Vector3(x, ground + LandmarkEye, z);
            t.localScale = new Vector3(s, s, s);
            return t;
        }

        /// <summary>Height of the camera over the player's feet (landmarks are drawn to look right from there).</summary>
        private const float LandmarkEye = 2.5f;

        private void Cone(Transform parent, string name, float radius, float height, float x, float tipY, float z, Material mat)
        {
            var go = MeshGo(name, parent, Own(Proto3DMeshes.Cone(radius, height, 0.03f, 12)), mat);
            go.transform.localPosition = new Vector3(x, tipY, z);
            Filled(go);
        }

        /// <summary>
        /// The castle's last tower seen from the meadow, between the near trees and the far hills: battlements, a slate
        /// cone roof, lit slit windows and a stretch of crenellated curtain wall running back toward the castle.
        /// </summary>
        private void Tower(Transform root, float x, float y, int id)
        {
            var stone = _zoneSets[(int)WorldZone.Castle];
            var t = LandmarkRoot(root, "tower" + id, x, y, 26f);
            var wall = new List<Mesh>();
            var glow = new List<Mesh>();
            const float half = 1.7f, foot = -14f, top = 2.6f, d0 = 0f, d1 = 2.6f;
            Box(wall, -half, foot, half, top, d0, d1, 1.5f);
            Box(wall, -half - 0.3f, foot, half + 0.3f, -3.5f, d0 - 0.3f, d1, 1.5f);              // battered foot
            Box(wall, -half - 0.12f, -0.6f, half + 0.12f, -0.4f, d0 - 0.12f, d1, 1.5f);          // string course
            Box(wall, -half - 0.35f, top, half + 0.35f, top + 0.5f, d0 - 0.35f, d1 + 0.35f, 1.5f); // corbelled parapet
            for (float mx = -half - 0.35f; mx < half + 0.3f; mx += 0.75f)
                Box(wall, mx, top + 0.5f, Mathf.Min(mx + 0.42f, half + 0.35f), top + 1f, d0 - 0.35f, d0 + 0.2f, 1.5f);
            // Curtain wall back toward the castle, lower, with its own merlons.
            Box(wall, -half - 9f, foot, -half, -0.6f, d0 + 0.6f, d1 - 0.4f, 1.5f);
            for (float mx = -half - 9f; mx < -half - 0.3f; mx += 0.75f)
                Box(wall, mx, -0.6f, mx + 0.42f, -0.15f, d0 + 0.6f, d0 + 1f, 1.5f);
            // Lit slit windows.
            foreach (float wy in new[] { -2.4f, 0.4f })
            {
                Box(glow, -0.14f, wy, 0.14f, wy + 0.8f, d0 - 0.04f, d0 + 0.05f, 1f);
                Box(glow, -0.08f, wy + 0.8f, 0.08f, wy + 0.95f, d0 - 0.04f, d0 + 0.05f, 1f);
            }
            Box(glow, -half - 5.2f, -2f, -half - 4.95f, -1.4f, d0 + 0.56f, d0 + 0.65f, 1f);
            Place(t, "towerStone" + id, wall, stone.Front, stone.Top);
            Place(t, "towerGlow" + id, glow, _portalGlow, _portalGlow);
            Cone(t, "towerRoof" + id, half + 0.15f, 2.8f, 0f, top + 3.4f, d1 * 0.5f, _portalRoof);
        }

        /// <summary>
        /// The cathedral's west front seen from the meadow where the way up to it starts: buttresses with pinnacles, a
        /// tall lancet door onto the dark nave, red glass lancets and a rose window, a steep gable.
        /// </summary>
        private void Facade(Transform root, float x, float y, int id)
        {
            var stone = _zoneSets[(int)WorldZone.Cathedral];
            var t = LandmarkRoot(root, "facade" + id, x, y, 20f);
            var wall = new List<Mesh>();
            var red = new List<Mesh>();
            var dark = new List<Mesh>();
            const float half = 3.6f, inner = 1.05f, foot = -14f, d0 = 0f, d1 = 1.2f;
            float spring = -1.3f, apex = 0.9f, top = 3.2f;
            ArchWall(wall, 0f, half, inner, foot, spring, apex, top, d0, d1);
            Box(dark, -inner, foot, inner, apex, d1, d1 + 0.2f, 1f);                              // the nave inside
            ArchWall(wall, 0f, inner + 0.01f, inner - 0.22f, foot, spring, apex - 0.25f, apex + 0.25f, d0 - 0.15f, d1);
            foreach (float s in new[] { -1f, 1f })
            {
                float bx = s * (half + 0.35f);
                Box(wall, bx - 0.45f, foot, bx + 0.45f, 1f, d0 - 0.7f, d1, 1.5f);
                Box(wall, bx - 0.35f, 1f, bx + 0.35f, 3.4f, d0 - 0.4f, d1, 1.5f);
                Cone(t, "facadePinnacle" + id + (s < 0 ? "L" : "R"), 0.38f, 1.6f, bx, 5f, d0 + 0.1f, _portalRoof);
                float wx = s * 2.35f;
                Box(red, wx - 0.26f, -2.2f, wx + 0.26f, 0.2f, d0 - 0.03f, d0 + 0.05f, 1f);
                Box(red, wx - 0.14f, 0.2f, wx + 0.14f, 0.45f, d0 - 0.03f, d0 + 0.05f, 1f);
                Box(wall, wx - 0.04f, -2.2f, wx + 0.04f, 0.35f, d0 - 0.08f, d0, 1f);              // mullion
            }
            // Rose window over the door: a stepped disc of red glass with a stone cross of tracery.
            const float ry = 2.1f, r = 0.85f;
            for (float dy = -r; dy < r; dy += 0.17f)
            {
                float yc = dy + 0.085f, hw = Mathf.Sqrt(Mathf.Max(0f, r * r - yc * yc));
                if (hw < 0.1f) continue;
                Box(red, -hw, ry + dy, hw, ry + dy + 0.17f, d0 - 0.03f, d0 + 0.05f, 1f);
            }
            Box(wall, -r, ry - 0.05f, r, ry + 0.05f, d0 - 0.08f, d0, 1f);
            Box(wall, -0.05f, ry - r, 0.05f, ry + r, d0 - 0.08f, d0, 1f);
            // Steep gable stepping in to a point, with a cross.
            for (float g = 0f; g < 2.4f; g += 0.2f)
                Box(wall, -half + g * 1.45f, top + g, half - g * 1.45f, top + g + 0.2f, d0, d1, 1.5f);
            Box(wall, -0.06f, top + 2.4f, 0.06f, top + 3.1f, d0 + 0.3f, d0 + 0.45f, 1f);
            Box(wall, -0.25f, top + 2.75f, 0.25f, top + 2.85f, d0 + 0.3f, d0 + 0.45f, 1f);
            Place(t, "facadeStone" + id, wall, stone.Front, stone.Top);
            Place(t, "facadeGlass" + id, red, _portalRed, _portalRed);
            Place(t, "facadeNave" + id, dark, _portalDark, _portalDark);
        }
    }
}
