using UnityEditor;
using UnityEngine;

namespace EAS.EditorTools
{
    /// <summary>
    /// Aturan import otomatis untuk aset EAS:
    /// - Texture "*_Normal" -> Normal Map; "*_MetallicSmoothness"/"*_AO" -> linear (sRGB off),
    ///   karena isinya data angka, bukan warna. Base color & emission tetap sRGB.
    /// - Model di Assets/EAS/Models -> Generate Lightmap UVs (UV2 untuk baked lighting),
    ///   material tidak diimport (material URP dibuat builder), tanpa kamera/light/animasi.
    /// </summary>
    public class EASImportRules : AssetPostprocessor
    {
        const string TextureFolder = "Assets/EAS/Textures/";
        const string ModelFolder = "Assets/EAS/Models/";

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(TextureFolder)) ApplyTexture((TextureImporter)assetImporter, assetPath);
        }

        void OnPreprocessModel()
        {
            if (assetPath.StartsWith(ModelFolder)) ApplyModel((ModelImporter)assetImporter);
        }

        /// <returns>true jika ada setting yang berubah.</returns>
        public static bool ApplyTexture(TextureImporter ti, string path)
        {
            string file = System.IO.Path.GetFileNameWithoutExtension(path);
            bool normal = file.EndsWith("_Normal");
            bool linear = file.EndsWith("_MetallicSmoothness") || file.EndsWith("_AO");
            bool changed = false;

            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type) { ti.textureType = type; changed = true; }
            bool srgb = !normal && !linear;
            if (ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; changed = true; }
            if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; changed = true; }
            if (ti.anisoLevel != 8) { ti.anisoLevel = 8; changed = true; }
            if (ti.mipmapEnabled != true) { ti.mipmapEnabled = true; changed = true; }
            if (linear && ti.alphaSource != TextureImporterAlphaSource.FromInput) { ti.alphaSource = TextureImporterAlphaSource.FromInput; changed = true; }
            if (linear && ti.alphaIsTransparency) { ti.alphaIsTransparency = false; changed = true; }
            return changed;
        }

        public static bool ApplyModel(ModelImporter mi)
        {
            bool changed = false;
            if (!mi.generateSecondaryUV) { mi.generateSecondaryUV = true; changed = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
            if (mi.importCameras) { mi.importCameras = false; changed = true; }
            if (mi.importLights) { mi.importLights = false; changed = true; }
            if (mi.importAnimation) { mi.importAnimation = false; changed = true; }
            if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; changed = true; }
            if (!mi.useFileScale) { mi.useFileScale = true; changed = true; }
            if (!Mathf.Approximately(mi.globalScale, 1f)) { mi.globalScale = 1f; changed = true; }
            return changed;
        }
    }
}
