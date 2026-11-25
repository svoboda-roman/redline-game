using UnityEditor;

namespace Redline.EditorTools
{
    /// <summary>
    /// Imports the main-menu pixel art (Resources/UI: key art and brush title) and painted backdrops (Resources/Art/Backgrounds) as crisp, uncompressed sprites:
    /// point filtering, no mipmaps, no compression, full size, so the 5x pixel art stays sharp.
    /// </summary>
    internal sealed class MenuArtImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace("\\", "/");
            if (!path.Contains("/Resources/UI/") && !path.Contains("/Resources/Art/Backgrounds/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.mipmapEnabled = false;
            ti.filterMode = UnityEngine.FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 4096;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
        }
    }
}
