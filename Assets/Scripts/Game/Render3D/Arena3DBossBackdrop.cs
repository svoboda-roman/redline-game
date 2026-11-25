using System.Collections.Generic;
using Redline.Core;
using UnityEngine;

namespace Redline.Game.Render3D
{
    /// <summary>
    /// The painted backdrop behind Big Tentacle Bill's arena (story levels with a boss marker): a dark gothic ruin at
    /// night (Resources/Art/Backgrounds/boss_arena, made by tools/art/keyart/make_background.py). It hangs behind the
    /// play plane, deeper than the wall blocks, filling the view and drifting with a little parallax, and shows only
    /// while the view overlaps the arena room, so the room's opening frames it in place of the ink-wash mountains.
    /// Unlit and unfogged so it stays dark against the paper-white world. The painting's own ledge and lilies (its
    /// bottom fifth) are cut off: the arena floor is the ground.
    /// </summary>
    public sealed partial class Arena3DRenderer
    {
        /// <summary>Depth of the painting behind the play plane (just behind the deepest wall blocks).</summary>
        private const float BossBackdropDepth = 9f;
        /// <summary>How much of the camera's movement the painting keeps (0 = glued to the view, 1 = fixed in the world).</summary>
        private const float BossBackdropParallax = 0.12f;
        /// <summary>Fraction of the image cut from the bottom (the painting's own ground and lilies).</summary>
        private const float BossBackdropCropBottom = 0.22f;

        /// <summary>Brightness of the painting (the game's grade darkens it; 1 = as painted).</summary>
        private const float BossBackdropGain = 1.45f;

        private Transform _bossBackdrop;
        private Vector2 _bossRoomMin, _bossRoomMax;

        private void BossBackdrop()
        {
            var boss = _map.Story?.Boss;
            if (boss == null || !ArenaRoom(boss.Value, out _bossRoomMin, out _bossRoomMax)) return;
            var tex = Resources.Load<Texture2D>("Art/Backgrounds/boss_arena");
            if (tex == null) return;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            // Cover the whole view at that depth (30° vertical field of view, with a margin for the parallax drift).
            float viewH = 2f * (PlaneDistance + BossBackdropDepth) * Mathf.Tan(15f * Mathf.Deg2Rad) * 1.3f;
            float aspect = tex.width * 1f / (tex.height * (1f - BossBackdropCropBottom));
            float h = Mathf.Max(viewH, viewH * 16f / 9f / aspect), w = h * aspect;
            var mesh = Proto3DMeshes.Quad(w, h);
            float v0 = BossBackdropCropBottom;
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, v0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, v0) });

            var mat = Own(Proto3DMaterials.FxMat("bossBackdrop", tex, Color.white * BossBackdropGain, 2, 0f));
            var go = MeshGo("bossBackdrop", _root, Own(mesh), mat);
            NoShadow(go);
            _bossBackdrop = go.transform;
            _bossBackdrop.gameObject.SetActive(false);
        }

        /// <summary>Per frame: shown while the view overlaps the arena room, centred on the camera with a slight parallax.</summary>
        private void BossBackdropUpdate(Vector3 cameraPos)
        {
            if (_bossBackdrop == null) return;
            const float halfViewW = 12f, halfViewH = 7f;   // play-plane half view (tiles), roughly
            bool overlap = cameraPos.x + halfViewW > _bossRoomMin.x && cameraPos.x - halfViewW < _bossRoomMax.x
                           && cameraPos.y + halfViewH > _bossRoomMin.y && cameraPos.y - halfViewH < _bossRoomMax.y;
            if (_bossBackdrop.gameObject.activeSelf != overlap) _bossBackdrop.gameObject.SetActive(overlap);
            if (!overlap) return;
            var c = (_bossRoomMin + _bossRoomMax) * 0.5f;
            float x = cameraPos.x + (c.x - cameraPos.x) * BossBackdropParallax;
            float y = cameraPos.y + (c.y - cameraPos.y) * BossBackdropParallax;
            _bossBackdrop.localPosition = new Vector3(x, y, BossBackdropDepth);
        }

        /// <summary>
        /// The open room around the boss marker, in tiles: left/right walls along the marker's row, floor and ceiling
        /// along its column. False when the marker sits inside a wall.
        /// </summary>
        private bool ArenaRoom(Vec2 marker, out Vector2 min, out Vector2 max)
        {
            int bx = Mathf.FloorToInt(marker.X), by = Mathf.FloorToInt(marker.Y);
            min = max = default;
            if (_map.IsSolid(bx, by)) return false;
            int x0 = bx, x1 = bx, y0 = by, y1 = by;
            while (x0 > 0 && !_map.IsSolid(x0 - 1, by)) x0--;
            while (x1 < _map.Width - 1 && !_map.IsSolid(x1 + 1, by)) x1++;
            while (y0 > 0 && !_map.IsSolid(bx, y0 - 1)) y0--;
            while (y1 < _map.Height - 1 && !_map.IsSolid(bx, y1 + 1)) y1++;
            min = new Vector2(x0, y0);
            max = new Vector2(x1 + 1, y1 + 1);
            return true;
        }
    }
}
