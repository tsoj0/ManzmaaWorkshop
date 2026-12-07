using UnityEditor;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>Import settings for Assets/Manzmaa/Art/StationBoard/ (model + textures), applied on every import.</summary>
    public class StationBoardImport : AssetPostprocessor
    {
        public const string Dir = "Assets/Manzmaa/Art/StationBoard/";
        public const string TexDir = Dir + "Textures/";
        public const string MatDir = Dir + "Materials/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TexDir)) return;
            var ti = (TextureImporter)assetImporter;
            bool normal = assetPath.Contains("_Normal");
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal;
            ti.flipGreenChannel = false;     // already OpenGL / +Y up
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 2;
            int max = assetPath.Contains("T_Medallion") ? 1024 : 2048;
            ti.maxTextureSize = max;
            ti.wrapMode = TextureWrapMode.Clamp;
            var android = ti.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = max;
            android.format = TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(android);
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Dir)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileUnits = true;
            mi.isReadable = false;
            mi.addCollider = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.generateSecondaryUV = true;       // lightmap UVs for the baked lighting
            mi.secondaryUVMarginMethod = ModelImporterSecondaryUVMarginMethod.Calculate;
            mi.secondaryUVMinLightmapResolution = 32f;
            mi.secondaryUVMinObjectScale = 1f;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialSearch = ModelImporterMaterialSearch.Local;

            // Remap every slot that has an SB_ material of the same base name (written by Build Workshop).
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { MatDir.TrimEnd('/') }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null || !mat.name.StartsWith("SB_")) continue;
                string slot = "M_" + mat.name.Substring(3);
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
            }
        }
    }
}
