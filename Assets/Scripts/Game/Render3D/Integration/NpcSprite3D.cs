using System;
using System.Collections.Generic;
using Redline.Game.Art;
using Redline.Game.Render3D.Actors3D;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Redline.Game.Render3D.Integration
{
    /// <summary>
    /// A story character drawn from a baked sheet (<see cref="CharacterSheet"/>) in the 3D scene, for cutscenes: the
    /// Angel of Death, or the Reaper rising from Bill's ashes. Same materials as the enemies (lit body with a screen-door
    /// fade, additive overlay for the emissive masks), so it is lit and pixelated like everything else.
    /// </summary>
    /// <example><code>
    /// var angel = new NpcSprite3D(arenaHost, "Art/Characters/Angel/angel", fire, eyes, holy);
    /// angel.Draw("fly", t, new Vector2(x, y), faceRight: false, scale: 2f, alpha: 1f);   // every frame
    /// angel.Dispose();
    /// </code></example>
    public sealed class NpcSprite3D : IDisposable
    {
        private static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
        private static readonly int FrameSt = Shader.PropertyToID("_FrameST");
        private static readonly int TintR = Shader.PropertyToID("_TintR");
        private static readonly int TintG = Shader.PropertyToID("_TintG");
        private static readonly int TintB = Shader.PropertyToID("_TintB");
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private static readonly int RimId = Shader.PropertyToID("_Rim");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        private readonly CharacterSheet _sheet;
        private readonly Transform _root, _quad;
        private readonly MeshRenderer _body, _overlay;
        private readonly Material _lit, _overlayMat;
        private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        private readonly Color _tintR, _tintG, _tintB;
        private readonly Texture2D _emissive;   // readable (ArtSheetImporter): where the flames are on each frame
        private readonly Dictionary<Sprite, Vector2[]>[] _glowPoints =
            { new Dictionary<Sprite, Vector2[]>(), new Dictionary<Sprite, Vector2[]>(), new Dictionary<Sprite, Vector2[]>() };
        private Color32[] _emissivePx;
        private Sprite _shown;
        private Vector2 _shownAt;
        private float _shownScaleX, _shownScale;

        /// <summary>Depth of the sprite (camera at -z; 0 is the play plane).</summary>
        public float Z = 0.3f;

        /// <summary>Flash colour over the whole sprite (alpha = strength), e.g. white-hot while rising from the fire.</summary>
        public Color Flash = Color.clear;

        public NpcSprite3D(Transform parent, string sheetPath, Color tintR, Color tintG, Color tintB)
        {
            _sheet = CharacterSheet.Load(sheetPath);
            _tintR = tintR;
            _tintG = tintG;
            _tintB = tintB;
            var first = _sheet.Animation("idle");
            var color = first.Frame(0).texture;
            var normal = Resources.Load<Texture2D>(sheetPath + "_normal");
            _emissive = Resources.Load<Texture2D>(sheetPath + "_emissive");
            _lit = Actors3DAssets.SpriteLit(_sheet.Name + "Npc3D", color, normal, true);
            _overlayMat = new Material(Actors3DAssets.Overlay) { name = _sheet.Name + "NpcOverlay3D" };
            _overlayMat.SetTexture("_ColorTex", color);
            if (normal != null) _overlayMat.SetTexture("_BumpTex", normal);
            for (int c = 0; c < 3; c++)
            {
                var mask = first.Emissive((EmissiveChannel)c, 0);
                _overlayMat.SetTexture(c == 0 ? "_MaskR" : c == 1 ? "_MaskG" : "_MaskB", mask != null ? mask.texture : Texture2D.blackTexture);
            }
            _overlayMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 5;

            _root = new GameObject("Npc3D_" + _sheet.Name).transform;
            _root.SetParent(parent, false);
            _quad = new GameObject("quad").transform;
            _quad.SetParent(_root, false);
            _body = Actors3DAssets.CreateQuad("body", _quad, _lit, true, true);
            _overlay = Actors3DAssets.CreateQuad("overlay", _quad, _overlayMat, false, true);
            _overlay.transform.localPosition = new Vector3(0f, 0f, -0.02f);
        }

        /// <summary>Length of an animation in seconds (0 when the sheet lacks it).</summary>
        public float Duration(string anim) => _sheet.TryGetAnimation(anim, out var a) ? a.Duration : 0f;

        /// <summary>
        /// Draws <paramref name="anim"/> at <paramref name="time"/> seconds into it (looping animations wrap, others hold
        /// their last frame), feet at <paramref name="feet"/>, <paramref name="scale"/> times the sheet's size.
        /// <paramref name="reverse"/> plays it backwards (a death played backwards = getting up off the ground).
        /// </summary>
        public void Draw(string anim, float time, Vector2 feet, bool faceRight, float scale, float alpha, bool reverse = false)
        {
            if (!_sheet.TryGetAnimation(anim, out var a) || alpha <= 0.01f)
            {
                Hide();
                return;
            }
            int i = Mathf.FloorToInt(Mathf.Max(0f, time) * a.Fps);
            i = a.Loop ? i % a.FrameCount : Mathf.Min(i, a.FrameCount - 1);
            if (reverse) i = a.FrameCount - 1 - i;
            var sprite = a.Frame(i);
            var tex = sprite.texture;
            var r = sprite.rect;
            float ppu = sprite.pixelsPerUnit;
            var piv = sprite.pivot;
            float grid = Pixel3DCamera.TexelsPerUnit;
            _root.localPosition = new Vector3(Mathf.Round(feet.x * grid) / grid, Mathf.Round(feet.y * grid) / grid, Z);
            _shown = sprite;
            _shownAt = feet;
            _shownScaleX = faceRight ? scale : -scale;
            _shownScale = scale;
            _root.localScale = new Vector3(faceRight ? scale : -scale, scale, 1f);
            _quad.localPosition = new Vector3((r.width * 0.5f - piv.x) / ppu, (r.height * 0.5f - piv.y) / ppu, 0f);
            _quad.localScale = new Vector3(r.width / ppu, r.height / ppu, 1f);
            var st = new Vector4(r.width / tex.width, r.height / tex.height, r.x / tex.width, r.y / tex.height);

            _body.enabled = true;
            _mpb.Clear();
            _mpb.SetVector(BaseMapSt, st);
            _mpb.SetColor(BaseColor, new Color(1f, 1f, 1f, alpha));
            _mpb.SetFloat(CutoffId, Actors3DAssets.DitherCutoff * alpha);
            _body.SetPropertyBlock(_mpb);

            _overlay.enabled = true;
            _mpb.Clear();
            _mpb.SetVector(FrameSt, st);
            _mpb.SetColor(TintR, _tintR);
            _mpb.SetColor(TintG, _tintG);
            _mpb.SetColor(TintB, _tintB);
            _mpb.SetColor(FillId, new Color(1f, 1f, 1f, Enemy3DRenderer.Fill3D));
            _mpb.SetColor(FlashId, Flash);
            _mpb.SetColor(RimId, Color.clear);
            _mpb.SetFloat(AlphaId, alpha);
            _overlay.SetPropertyBlock(_mpb);
        }

        /// <summary>
        /// A random point (world units) of the frame drawn last where the emissive mask <paramref name="channel"/> is lit
        /// - e.g. somewhere in the flames of the angel's sword - for embers and sparks. False when nothing is lit.
        /// </summary>
        /// <example><code>if (angel.RandomGlowPoint(EmissiveChannel.R, out var p)) effects.Embers(p, fire, 1, 2f);</code></example>
        public bool RandomGlowPoint(EmissiveChannel channel, out Vector2 world)
        {
            world = default;
            if (_shown == null || !_body.enabled || _emissive == null || !_emissive.isReadable) return false;
            var map = _glowPoints[(int)channel];
            if (!map.TryGetValue(_shown, out var pts))
            {
                pts = FindGlow(_shown, (int)channel);
                map[_shown] = pts;
            }
            if (pts.Length == 0) return false;
            var local = pts[UnityEngine.Random.Range(0, pts.Length)];
            world = _shownAt + new Vector2(local.x * _shownScaleX, local.y * _shownScale);
            return true;
        }

        /// <summary>Lit mask texels of one frame, as offsets from its pivot in sheet units (computed once per frame).</summary>
        private Vector2[] FindGlow(Sprite sprite, int channel)
        {
            var r = sprite.rect;
            int x0 = (int)r.x, y0 = (int)r.y, w = (int)r.width, h = (int)r.height;
            var px = _emissivePx ??= _emissive.GetPixels32(0);   // read once, reused for every frame
            var list = new List<Vector2>();
            int tw = _emissive.width;
            float ppu = sprite.pixelsPerUnit;
            var piv = sprite.pivot;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = px[(y0 + y) * tw + x0 + x];
                    byte v = channel == 0 ? c.r : channel == 1 ? c.g : c.b;
                    if (v > 127) list.Add(new Vector2((x + 0.5f - piv.x) / ppu, (y + 0.5f - piv.y) / ppu));
                }
            return list.ToArray();
        }

        public void Hide()
        {
            _body.enabled = false;
            _overlay.enabled = false;
        }

        public void Dispose()
        {
            if (_root != null) Object.Destroy(_root.gameObject);
            Object.Destroy(_lit);
            Object.Destroy(_overlayMat);
        }
    }
}
