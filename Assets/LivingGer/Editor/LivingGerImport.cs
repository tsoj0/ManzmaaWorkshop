using UnityEditor;
using UnityEngine;

namespace LivingGer.EditorTools
{
    /// <summary>
    /// Import settings for everything under Assets/LivingGer/. Applied on every import, so a
    /// re-exported FBX or texture dropped over the old one comes in exactly the same way.
    /// Material remaps live in the model's .meta (written by Tools/Living Ger/1. Setup Materials)
    /// and survive re-imports; this postprocessor re-adds any that are missing.
    /// </summary>
    public class LivingGerImport : AssetPostprocessor
    {
        public const string Root = "Assets/LivingGer/";
        public const string ModelsDir = Root + "Models/";
        public const string TexturesDir = Root + "Textures/";
        public const string MaterialsDir = Root + "Materials/";

        // ---------------- Textures ----------------

        struct TexSpec
        {
            public bool normal; public bool srgb; public int maxSize; public TextureImporterFormat android;
            public bool repeat; public int aniso; public bool alpha;
            public TexSpec(bool n, bool s, int m, TextureImporterFormat a, bool repeat = false, int aniso = 2, bool alpha = false)
            { normal = n; srgb = s; maxSize = m; android = a; this.repeat = repeat; this.aniso = aniso; this.alpha = alpha; }
        }

        static bool TryGetTexSpec(string fileName, out TexSpec spec)
        {
            switch (fileName)
            {
                // Needle-felt set (current)
                case "T_Ger_Atlas_Felt":       spec = new TexSpec(false, true, 2048, TextureImporterFormat.ASTC_6x6); return true;
                case "T_Ger_Canvas_Felt":      spec = new TexSpec(false, true, 1024, TextureImporterFormat.ASTC_6x6); return true;
                case "T_Furniture_Atlas_Felt": spec = new TexSpec(false, true, 2048, TextureImporterFormat.ASTC_6x6); return true;
                case "T_Props_Atlas_Felt":     spec = new TexSpec(false, true, 1024, TextureImporterFormat.ASTC_6x6); return true;
                // Packed DATA (RG fibre normal, B fibre lightness, A mottle): Default type, sRGB off, keep alpha.
                case "T_Felt_Detail":          spec = new TexSpec(false, false, 1024, TextureImporterFormat.ASTC_4x4, repeat: true, aniso: 4, alpha: true); return true;
            }
            spec = default; return false;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TexturesDir)) return;
            var ti = (TextureImporter)assetImporter;
            if (!TryGetTexSpec(System.IO.Path.GetFileNameWithoutExtension(assetPath), out var spec))
            {
                Debug.LogWarning("[LivingGer] Unknown texture, left at defaults: " + assetPath);
                return;
            }

            ti.textureType = spec.normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = spec.srgb;
            ti.flipGreenChannel = false;          // already OpenGL / Y+
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = spec.aniso;
            ti.wrapMode = spec.repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;   // atlases: padded islands
            ti.maxTextureSize = spec.maxSize;
            ti.alphaSource = spec.alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = false;

            var android = ti.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = spec.maxSize;
            android.format = spec.android;
            ti.SetPlatformTextureSettings(android);
        }

        // ---------------- Models ----------------

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelsDir)) return;
            var mi = (ModelImporter)assetImporter;
            bool furniture = assetPath.EndsWith("LivingGer_Furniture.fbx");

            // Model tab
            mi.globalScale = 1f;
            mi.useFileUnits = true;              // Convert Units
            mi.bakeAxisConversion = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.importBlendShapes = false;
            mi.preserveHierarchy = true;
            mi.sortHierarchyByName = true;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.isReadable = false;
            mi.meshOptimizationFlags = MeshOptimizationFlags.Everything;
            mi.addCollider = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;   // the LivingGer/Felt shader uses no tangents
            _ = furniture;
            // Lightmap UVs for the baked lighting (uv0 is tiled texture UVs, which overlap).
            mi.generateSecondaryUV = true;
            mi.secondaryUVMarginMethod = ModelImporterSecondaryUVMarginMethod.Calculate;
            mi.secondaryUVMinLightmapResolution = 32f;
            mi.secondaryUVMinObjectScale = 1f;

            // Rig / Animation
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;

            // Materials: via MaterialDescription, then explicit per-slot remaps (no project-wide search)
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.materialSearch = ModelImporterMaterialSearch.Local;
            mi.materialName = ModelImporterMaterialName.BasedOnMaterialName;

            foreach (var pair in LivingGerMaterials.SlotToMaterial)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + pair.Value + ".mat");
                if (mat == null) continue;
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key);
                if (!mi.GetExternalObjectMap().TryGetValue(id, out var existing) || existing != mat)
                    mi.AddRemap(id, mat);
            }
        }
    }

    /// <summary>FBX material slot → LG_* material name, shared by the importer and the menu tools.</summary>
    public static class LivingGerMaterials
    {
        public static readonly System.Collections.Generic.Dictionary<string, string> SlotToMaterial =
            new System.Collections.Generic.Dictionary<string, string>
        {
            { "M_Furniture_Painted", "LG_Furniture_Painted" },
            { "M_Props",  "LG_Props" },
            { "M_Felt",   "LG_Felt" },
            { "M_Metal",  "LG_Metal" },
            { "M_Ger_PaintedWood", "LG_Ger_PaintedWood" },
            { "M_Ger_Uni",       "LG_Ger_Uni" },
            { "M_Ger_WoodDark",  "LG_Ger_WoodDark" },
            { "M_Ger_WoodDoor",  "LG_Ger_WoodDoor" },
            { "M_Ger_WoodPanel", "LG_Ger_WoodPanel" },
            { "M_Ger_Skirt",     "LG_Ger_Skirt" },
            { "M_Ger_Concrete",  "LG_Ger_Concrete" },
            { "M_Ger_Stone",     "LG_Ger_Stone" },
            { "M_Ger_Rope",      "LG_Ger_Rope" },
            { "M_Ger_Canvas",    "LG_Ger_Canvas" },
            { "M_Ger_Liner",     "LG_Ger_Liner" },
            { "M_Ger_Felt",      "LG_Ger_Felt" },
            { "M_Ger_Strap",     "LG_Ger_Strap" },
            { "M_Ger_Metal",     "LG_Ger_Metal" },
            { "M_Ger_Glass",     "LG_Ger_Glass" },
        };
    }
}
