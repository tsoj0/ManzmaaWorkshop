using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Tools > Living Ger > Build Ger. One click: import settings, felt materials, all removable parts, the furniture,
/// the camp and its tools, the wind, a prefab, and everything placed in the open scene.
/// Running it again rebuilds the materials and the prefab.
/// </summary>
public static class KitSetup
{
    // part prefix -> prefixes that have to come off first (reverse of the blueprint's assembly sequence)
    static readonly Dictionary<string, string[]> Order = new Dictionary<string, string[]>
    {
        { "GER_Urkh", new[] { "GER_UrkhRope_" } },
        { "GER_Belt_", new[] { "GER_UrkhRope_" } },
        { "GER_Canvas_Roof_Front", new[] { "GER_Urkh", "GER_Uudevch" } },
        { "GER_Canvas_Roof_Back", new[] { "GER_Urkh" } },
        { "GER_Canvas_Wall_", new[] { "GER_Belt_", "GER_Skirt_", "GER_Canvas_Roof_" } },
        { "GER_Felt_Roof_", new[] { "GER_Canvas_Roof_" } },
        { "GER_Felt_Wall_", new[] { "GER_Canvas_Wall_" } },
        { "GER_Liner_Roof_", new[] { "GER_Felt_Roof_" } },
        { "GER_Liner_Wall_", new[] { "GER_Felt_Wall_" } },
        { "GER_Uni_", new[] { "GER_Liner_Roof_" } },
        { "GER_InnerBelt", new[] { "GER_Liner_Wall_" } },
        { "GER_Toono", new[] { "GER_Uni_", "GER_Chagtaga", "STV_Pipe_3" } },
        { "GER_Bagana_", new[] { "GER_Toono" } },
        { "GER_Khana_", new[] { "GER_Uni_", "GER_KhanaTie_", "GER_InnerBelt", "GER_Liner_Wall_" } },
        { "GER_Door_Lintel", new[] { "GER_Uni_" } },
        { "GER_Door_Jamb_", new[] { "GER_Door_Lintel", "GER_Door_Leaf_" } },
        { "GER_Door_Threshold", new[] { "GER_Door_Jamb_" } },
        { "GER_Floor_Panel_", new[] { "GER_Khana_", "GER_Bagana_", "GER_Door_Threshold", "STV_Pad" } },
        { "GER_Floor_Joists", new[] { "GER_Floor_Panel_" } },
        { "STV_Pipe_3", new[] { "STV_Pipe_Elbow" } },
        { "STV_Pipe_2", new[] { "STV_Pipe_3" } },
        { "STV_Pipe_1", new[] { "STV_Pipe_2" } },
        { "STV_Grate", new[] { "STV_Lid" } },
        { "STV_Body", new[] { "STV_Pipe_1", "STV_Door", "STV_Lid" } },
        { "STV_Base", new[] { "STV_Body", "STV_AshDrawer" } },
        { "STV_Pad", new[] { "STV_Base" } },
    };

    static readonly (string name, KitPart.Motion motion, Vector3 axis, float open)[] Moving =
    {
        ("STV_Door", KitPart.Motion.Hinge, Vector3.up, 110f),
        ("STV_AshDrawer", KitPart.Motion.Slide, Vector3.forward, 0.24f),
        ("GER_Door_Leaf_W", KitPart.Motion.Hinge, Vector3.up, 100f),
        ("GER_Door_Leaf_E", KitPart.Motion.Hinge, Vector3.up, -100f),
        ("GER_Uudevch", KitPart.Motion.Hinge, Vector3.right, 249f),
    };

    // people can walk into, through or under these, so a plain box around them would be in the way
    static readonly HashSet<string> ExactCollider = new HashSet<string>
    {
        "SM_Corral", "SM_LambPen", "SM_Shelter", "SM_HitchingPost", "SM_Clothesline", "SM_BortsLine", "SM_AntennaPole", "SM_WindTurbine", "SM_KhiimoriFlag"
    };

    // flat or small things that should not stop anybody
    static readonly HashSet<string> NoCollider = new HashSet<string>
    {
        "SM_Argal_Cakes", "SM_Argal_Cakes_2", "SM_Shagai", "SM_Bones_Scattered", "SM_Whip", "SM_Rake", "SM_LassoPole", "SM_Bridle_Halter", "SM_Saddle",
        "SM_Zel", "SM_Zel_FoalLine", "F_Rug_Center", "F_Rug_N", "F_TeaSet", "F_PhotoFrame", "F_Deel"
    };

    // pieces of the furniture model that can be picked up like the parts of the ger and the stove
    static readonly HashSet<string> Loose = new HashSet<string> { "F_TeaPot", "F_TeaPot_Lid" };

    static readonly (string lid, string pot)[] Lids = { ("STV_PotLid", "STV_Pot"), ("F_TeaPot_Lid", "F_TeaPot") };

    static bool Matches(string part, string key) => key.EndsWith("_") ? part.StartsWith(key) : part == key;

    [MenuItem("Tools/Living Ger/Build Ger")]
    static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("Leave Play mode first."); return; }
        string root = FindRoot();
        if (root == null) return;
        if (GameObject.Find("Ger_Living") != null)
        {
            Debug.LogError("This scene already has an object called Ger_Living. Delete or rename it, then run Build Ger again.");
            return;
        }
        var felt = AssetDatabase.LoadAssetAtPath<Shader>(root + "/Shaders/LivingGer_Felt.shader");
        var feltWind = AssetDatabase.LoadAssetAtPath<Shader>(root + "/Shaders/LivingGer_FeltWind.shader");
        if (felt == null || ShaderUtil.ShaderHasError(felt) || feltWind == null || ShaderUtil.ShaderHasError(feltWind))
        {
            Debug.LogError("The LivingGer/Felt or LivingGer/Felt Wind shader did not compile. The project must use the Universal Render Pipeline (URP).");
            return;
        }

        SetTexture(root, "T_GerKit_Atlas_Felt", 2048, true);
        SetTexture(root, "T_GerTools_Atlas_Felt", 2048, true);
        SetTexture(root, "T_Felt_Detail", 1024, false);

        if (!AssetDatabase.IsValidFolder(root + "/Materials")) AssetDatabase.CreateFolder(root, "Materials");
        if (!AssetDatabase.IsValidFolder(root + "/Prefabs")) AssetDatabase.CreateFolder(root, "Prefabs");
        var slots = new Dictionary<string, Material>
        {
            { "M_GerKit", FeltMaterial(root, felt, "LG_GerKit", "T_GerKit_Atlas_Felt") },
            { "M_Tools", FeltMaterial(root, felt, "LG_Tools", "T_GerTools_Atlas_Felt") },
            { "M_Rope", FeltMaterial(root, feltWind, "LG_Rope", "T_GerKit_Atlas_Felt") },          // these two move in the wind
            { "M_Fabric", FeltMaterial(root, feltWind, "LG_Fabric", "T_GerKit_Atlas_Felt") }
        };
        AssetDatabase.SaveAssets();
        foreach (var model in new[] { "LivingGer_GerKit", "LivingGer_Stove", "LivingGer_Interior", "LivingGer_Camp", "LivingGer_Tools" })
            SetModel(root, model, slots);

        var ger = new GameObject("Ger_Living");
        var gerModel = Place(root, "LivingGer_GerKit", ger.transform);
        var stoveModel = Place(root, "LivingGer_Stove", ger.transform);
        var furniture = Place(root, "LivingGer_Interior", ger.transform);
        var camp = Place(root, "LivingGer_Camp", ger.transform);
        var tools = Place(root, "LivingGer_Tools", ger.transform);
        if (gerModel == null || stoveModel == null || furniture == null || camp == null || tools == null) { Object.DestroyImmediate(ger); return; }
        furniture.name = "Furniture";
        camp.name = "Camp";
        tools.name = "Tools";
        int pieces = AddColliders(furniture.transform) + AddColliders(camp.transform) + AddColliders(tools.transform);
        int replaced = HideOld(ger.transform, furniture.transform, camp.transform, tools.transform);
        AddWind(ger.transform, tools.transform);

        int count = SetUpParts(gerModel, stoveModel, furniture);
        AddBuilding(root, ger.transform);
        var prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(ger, root + "/Prefabs/Ger_Living.prefab", InteractionMode.AutomatedAction);
        int hands = AddGrabbers();
        EditorSceneManager.MarkSceneDirty(ger.scene);
        Selection.activeGameObject = ger;

        if (count != 162) Debug.LogWarning($"Set up {count} parts, expected 162. Check LivingGer_GerKit.fbx, LivingGer_Stove.fbx and LivingGer_Interior.fbx.");
        if (pieces != 76) Debug.LogWarning($"Found {pieces} pieces of furniture, camp and tools, expected 76. Check the other three model files.");
        if (hands == 0) Debug.LogWarning("No hand anchors found in this scene. Add KitGrabber to your left and right controller objects yourself, and set Hand on each.");
        Debug.Log($"Ger built: {count} removable parts, {pieces} other pieces, {hands} hands ready, {replaced} older pieces turned off. Press Play to see the wind. Prefab: {AssetDatabase.GetAssetPath(prefab)}", ger);
    }

    /// <summary>One collider for the solid part of each piece. Ropes and cloths are children of it and get none.</summary>
    static int AddColliders(Transform group)
    {
        int n = 0;
        foreach (Transform t in group)
        {
            if (!t.TryGetComponent(out MeshFilter filter) || Loose.Contains(t.name)) continue;     // the Info_ points are empty; loose parts get theirs in SetUpParts
            n++;
            if (NoCollider.Contains(t.name)) continue;
            if (ExactCollider.Contains(t.name)) { t.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh; continue; }
            var box = t.gameObject.AddComponent<BoxCollider>();
            box.center = filter.sharedMesh.bounds.center;
            box.size = filter.sharedMesh.bounds.size;
        }
        return n;
    }

    static void AddWind(Transform ger, Transform tools)
    {
        var go = new GameObject("Wind");
        go.transform.SetParent(ger, false);
        go.transform.localPosition = new Vector3(0f, 4.5f, 0f);
        go.transform.localRotation = Quaternion.LookRotation(new Vector3(-1f, 0f, 1f));      // from the north-west (the door faces south, +Z)
        var wind = go.AddComponent<LivingGerWind>();
        wind.flag = tools.Find("SM_KhiimoriFlag/SM_KhiimoriFlag_Flag");
        wind.turbineHead = tools.Find("SM_WindTurbine/SM_WindTurbine_Head");
        wind.turbineRotor = tools.Find("SM_WindTurbine/SM_WindTurbine_Rotor");
        if (wind.flag == null || wind.turbineHead == null || wind.turbineRotor == null) Debug.LogWarning("The flag or the wind turbine was not found, so it will not turn into the wind.");
    }

    /// <summary>The building animation. It plays when the scene starts; turn off Play On Start to have the ger stand there ready.</summary>
    static void AddBuilding(string root, Transform ger)
    {
        var go = new GameObject("Building");
        go.transform.SetParent(ger, false);
        var build = go.AddComponent<GerBuild>();
        build.ger = ger;
        build.plan = AssetDatabase.LoadAssetAtPath<TextAsset>(root + "/Building/GerBuild_Plan.json");
        build.shapes = AssetDatabase.LoadAssetAtPath<TextAsset>(root + "/Building/GerBuild_Shapes.bytes");
        if (build.plan == null || build.shapes == null) Debug.LogWarning("The files in LivingGerKit/Building were not found, so the building animation will not play.");
    }

    /// <summary>Turns off older versions of the same pieces that are already in the scene (Household_Layout, LivingGer_Furniture).</summary>
    static int HideOld(Transform ger, params Transform[] groups)
    {
        var names = new HashSet<string>(groups.SelectMany(g => g.Cast<Transform>()).Select(t => t.name).Where(n => !n.StartsWith("Info_"))) { "F_Stove", "F_FuelBox" };
        int n = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (!names.Contains(t.name) || t.IsChildOf(ger)) continue;
            Undo.RecordObject(t.gameObject, "Turn off older piece");
            t.gameObject.SetActive(false);
            n++;
        }
        return n;
    }

    internal static string FindRoot()
    {
        foreach (var guid in AssetDatabase.FindAssets("KitSetup t:MonoScript"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileName(path) == "KitSetup.cs")
                return Path.GetDirectoryName(Path.GetDirectoryName(path)).Replace('\\', '/');
        }
        Debug.LogError("Could not find the LivingGerKit folder.");
        return null;
    }

    internal static void SetTexture(string root, string name, int size, bool colour)
    {
        if (!(AssetImporter.GetAtPath($"{root}/Textures/{name}.png") is TextureImporter ti)) { Debug.LogError($"Missing texture {name}.png"); return; }
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = colour;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.wrapMode = colour ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = colour ? 2 : 4;
        ti.mipmapEnabled = true;
        ti.maxTextureSize = size;
        ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
        {
            name = "Android", overridden = true, maxTextureSize = size,
            format = colour ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4
        });
        ti.SaveAndReimport();
    }

    internal static Material FeltMaterial(string root, Shader felt, string name, string texture)
    {
        string path = $"{root}/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(felt); AssetDatabase.CreateAsset(m, path); }
        m.shader = felt;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{root}/Textures/{texture}.png"));
        m.SetTexture("_FeltDetail", AssetDatabase.LoadAssetAtPath<Texture2D>($"{root}/Textures/T_Felt_Detail.png"));
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void SetModel(string root, string name, Dictionary<string, Material> slots)
    {
        if (!(AssetImporter.GetAtPath($"{root}/Models/{name}.fbx") is ModelImporter mi)) { Debug.LogError($"Missing model {name}.fbx"); return; }
        mi.globalScale = 1f;
        mi.useFileUnits = true;
        mi.bakeAxisConversion = false;
        mi.preserveHierarchy = true;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importVisibility = false;
        mi.importBlendShapes = false;
        mi.addCollider = false;
        mi.importNormals = ModelImporterNormals.Import;                  // the soft, rounded look depends on these
        mi.importTangents = ModelImporterTangents.None;
        mi.animationType = ModelImporterAnimationType.None;
        mi.importAnimation = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        foreach (var s in slots) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), s.Key), s.Value);
        mi.SaveAndReimport();
    }

    static GameObject Place(string root, string name, Transform parent)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{root}/Models/{name}.fbx");
        if (asset == null) { Debug.LogError($"Could not load {name}.fbx"); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        return go;
    }

    static int AddGrabbers()
    {
        int n = 0;
        foreach (var (names, hand) in new[]
        {
            (new[] { "RightControllerAnchor", "RightHandAnchor", "Right Controller" }, XRNode.RightHand),
            (new[] { "LeftControllerAnchor", "LeftHandAnchor", "Left Controller" }, XRNode.LeftHand)
        })
        {
            var go = names.Select(GameObject.Find).FirstOrDefault(g => g != null);
            if (go == null) continue;
            if (!go.TryGetComponent(out KitGrabber grabber)) grabber = Undo.AddComponent<KitGrabber>(go);
            grabber.hand = hand;
            EditorUtility.SetDirty(grabber);
            n++;
        }
        return n;
    }

    static int SetUpParts(params GameObject[] models)
    {
        var renderers = models.SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true))
            .Where(r => r.name.StartsWith("GER_") || r.name.StartsWith("STV_") || Loose.Contains(r.name)).ToArray();
        var parts = new List<KitPart>();
        foreach (var r in renderers)
        {
            var go = r.gameObject;
            if (!go.TryGetComponent(out MeshCollider mc)) mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            if (!go.TryGetComponent(out KitPart part)) part = go.AddComponent<KitPart>();
            part.motion = KitPart.Motion.Free;
            foreach (var m in Moving)
                if (m.name == go.name) { part.motion = m.motion; part.axis = m.axis; part.openAmount = m.open; }
            part.snapDistance = go.name.StartsWith("GER_") ? 0.30f : 0.12f;
            parts.Add(part);
        }

        foreach (var part in parts)
        {
            var before = Order.Where(o => Matches(part.name, o.Key)).SelectMany(o => o.Value).ToArray();
            part.blockedBy = parts.Where(p => p != part && before.Any(b => Matches(p.name, b))).ToArray();
        }

        foreach (var (lidName, potName) in Lids)
        {
            var top = parts.Find(p => p.name == lidName);
            if (top != null) top.sitsOn = parts.Find(p => p.name == potName);
        }

        var lid = parts.Find(p => p.name == "STV_Lid");
        if (lid != null)
        {
            var root = lid.transform.parent.gameObject;
            if (!root.TryGetComponent(out StoveInteraction stove)) stove = root.AddComponent<StoveInteraction>();
            stove.lid = lid;
            stove.fireDoor = parts.Find(p => p.name == "STV_Door");
            stove.pot = parts.Find(p => p.name == "STV_Pot");
            stove.argal = parts.Where(p => p.name.StartsWith("STV_Argal_")).ToArray();
            stove.potSocket = root.transform.Find("STV_Socket_Pot");
            stove.fuelSocket = root.transform.Find("STV_Socket_Fuel");
        }
        return parts.Count;
    }
}
