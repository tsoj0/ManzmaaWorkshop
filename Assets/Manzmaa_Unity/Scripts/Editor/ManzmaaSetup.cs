using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Sets Manzmaa up once, the first time the folder is in a project:
// Humanoid rig, three matte materials and a ready-to-use prefab.
// To run it again (for example after switching to URP): Tools > Manzmaa > Set Up Again.
public static class ManzmaaSetup
{
    [InitializeOnLoadMethod]
    static void Schedule()
    {
        EditorApplication.delayCall += RunOnce;
    }

    static void RunOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += RunOnce;
            return;
        }

        string root = FindRoot();
        if (root == null || File.Exists(root + "/Manzmaa.prefab")) return;
        SetUp();
    }

    [MenuItem("Tools/Manzmaa/Set Up Again")]
    public static void SetUp()
    {
        string root = FindRoot();
        if (root == null)
        {
            Debug.LogError("Manzmaa: Manzmaa.fbx was not found. Keep the Manzmaa_Unity folder together.");
            return;
        }

        string fbx = root + "/Manzmaa.fbx";
        var importer = AssetImporter.GetAtPath(fbx) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("Manzmaa: Unity could not import " + fbx);
            return;
        }

        if (!AssetDatabase.IsValidFolder(root + "/Materials"))
            AssetDatabase.CreateFolder(root, "Materials");

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importBlendShapes = true;
        importer.importBlendShapeNormals = ModelImporterNormals.None;

        // Smoothness = 1 - Blender roughness.
        AddMaterial(importer, root, "MZ_Skin", 0.2f);
        AddMaterial(importer, root, "MZ_Clothes", 0.1f);
        AddMaterial(importer, root, "MZ_Eyes", 0.4f);
        AssetDatabase.SaveAssets();
        importer.SaveAndReimport();

        BuildPrefab(root, fbx);

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
        if (avatar != null && avatar.isValid && avatar.isHuman)
            Debug.Log("Manzmaa is ready. Drag " + root + "/Manzmaa.prefab into your scene.");
        else
            Debug.LogError("Manzmaa: the Humanoid avatar is not valid. Select Manzmaa.fbx > Rig > Configure to see which bone is wrong.");
    }

    static string FindRoot()
    {
        foreach (string guid in AssetDatabase.FindAssets("ManzmaaSetup t:MonoScript"))
        {
            string script = AssetDatabase.GUIDToAssetPath(guid);
            const string tail = "/Scripts/Editor/ManzmaaSetup.cs";
            if (!script.EndsWith(tail)) continue;
            string root = script.Substring(0, script.Length - tail.Length);
            if (File.Exists(root + "/Manzmaa.fbx")) return root;
        }
        return null;
    }

    static void AddMaterial(ModelImporter importer, string root, string name, float smoothness)
    {
        string path = root + "/Materials/" + name + ".mat";
        RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
        Shader shader = pipeline != null ? pipeline.defaultShader : Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogError("Manzmaa: no Lit shader found for " + name);
            return;
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Textures/" + name + "_BaseColor.png");
        if (texture == null) Debug.LogError("Manzmaa: missing texture for " + name);

        foreach (string p in new[] { "_BaseMap", "_BaseColorMap", "_MainTex" })
            if (material.HasProperty(p)) material.SetTexture(p, texture);
        foreach (string p in new[] { "_BaseColor", "_Color" })
            if (material.HasProperty(p)) material.SetColor(p, Color.white);
        foreach (string p in new[] { "_Smoothness", "_Glossiness" })
            if (material.HasProperty(p)) material.SetFloat(p, smoothness);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(material);

        var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
        importer.RemoveRemap(id);
        importer.AddRemap(id, material);
    }

    static void BuildPrefab(string root, string fbx)
    {
        string path = root + "/Manzmaa.prefab";
        if (File.Exists(path)) return; // Never overwrite a prefab you may have changed.

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        try
        {
            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var link = instance.AddComponent<ManzmaaBrows>();
            link.body = renderers.FirstOrDefault(r => r.name == "Manzmaa_Body");
            link.brows = renderers.FirstOrDefault(r => r.name == "Manzmaa_Eyebrows");
            if (link.body == null || link.brows == null)
                Debug.LogError("Manzmaa: body or eyebrow mesh not found in the FBX.");
            instance.name = "Manzmaa";
            PrefabUtility.SaveAsPrefabAsset(instance, path);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
}
