using UnityEditor;

namespace Redline.EditorTools
{
    /// <summary>
    /// Imports the pixel art as crisp, uncompressed textures: point filtering, no mipmaps, no compression, full size.
    /// Resources/UI (menu key art and brush title) clamps; Resources/Art/Zones (zone backdrops and tile textures,
    /// tools/art/zones/make_zone_art.py) repeats and stays readable, since the renderer derives the tiles' normal
    /// maps from their pixels.
    /// </summary>
    internal sealed class MenuArtImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace("\\", "/");
            bool ui = path.Contains("/Resources/UI/"), zones = path.Contains("/Resources/Art/Zones/");
            if (!ui && !zones) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.mipmapEnabled = false;
            ti.filterMode = UnityEngine.FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 4096;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
            ti.wrapMode = zones ? UnityEngine.TextureWrapMode.Repeat : UnityEngine.TextureWrapMode.Clamp;
            ti.isReadable = zones;
        }
    }
}
