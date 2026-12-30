using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Living Ger > Add Animals. Imports the animals, makes their materials, animator controllers and prefabs,
/// and places the herd around Ger_Living. Running it again replaces the herd it placed before.
/// </summary>
public static class AnimalSetup
{
    internal class Kind
    {
        public readonly float walk, walkClip, run, runClip, radius, turn; public readonly bool young;
        public Kind(float walk, float walkClip, float run, float runClip, float radius, float turn, bool young)
        { this.walk = walk; this.walkClip = walkClip; this.run = run; this.runClip = runClip; this.radius = radius; this.turn = turn; this.young = young; }
    }

    class Animal
    {
        public readonly string kind, home, clip; public readonly float x, z, yaw;
        public Animal(string kind, string home, float x, float z, float yaw, string clip) { this.kind = kind; this.home = home; this.x = x; this.z = z; this.yaw = yaw; this.clip = clip; }
    }

    // How fast each one goes (metres per second), and how fast its clip's hooves sweep the ground at normal clip speed
    // (measured from the clips). AnimalRoam plays the clip at going / sweeping, so the hooves don't slide.
    internal static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>
    {
        //                  walk   clip    run   clip   radius  turn  young
        { "Horse", new Kind(0.95f, 1.88f, 0.95f, 1.88f, 0.75f, 45f, false) },
        { "Horse_Grey", new Kind(0.95f, 1.88f, 0.95f, 1.88f, 0.75f, 45f, false) },
        { "Horse_Black", new Kind(0.95f, 1.88f, 0.95f, 1.88f, 0.75f, 45f, false) },
        { "Horse_Dun", new Kind(0.95f, 1.88f, 0.95f, 1.88f, 0.75f, 45f, false) },
        { "Foal", new Kind(0.85f, 1.60f, 3.20f, 8.77f, 0.55f, 100f, true) },
        { "Cow", new Kind(0.55f, 1.04f, 0.55f, 1.04f, 0.80f, 45f, false) },
        { "Cow_Brown", new Kind(0.55f, 1.04f, 0.55f, 1.04f, 0.80f, 45f, false) },
        { "Calf", new Kind(0.48f, 0.85f, 2.50f, 6.41f, 0.55f, 100f, true) },
        { "Camel", new Kind(0.85f, 1.54f, 0.85f, 1.54f, 0.95f, 40f, false) },
        { "CamelCalf", new Kind(0.65f, 1.13f, 3.20f, 8.91f, 0.55f, 100f, true) },
        { "Goat", new Kind(0.62f, 1.18f, 0.62f, 1.18f, 0.42f, 70f, false) },
        { "GoatKid", new Kind(0.55f, 0.98f, 1.70f, 3.74f, 0.30f, 120f, true) },
        { "Sheep", new Kind(0.60f, 1.62f, 0.60f, 1.62f, 0.42f, 70f, false) },
        { "Lamb", new Kind(0.40f, 0.98f, 1.00f, 1.77f, 0.28f, 120f, true) },
        { "Yak", new Kind(0.55f, 1.07f, 0.55f, 1.07f, 0.85f, 45f, false) },
        { "YakCalf", new Kind(0.48f, 0.84f, 2.50f, 6.49f, 0.52f, 100f, true) },
        { "Dog", new Kind(0.85f, 1.55f, 2.30f, 5.17f, 0.40f, 110f, false) },
        { "Puppy", new Kind(0.62f, 1.11f, 1.40f, 3.02f, 0.26f, 120f, true) },
    };

    // where each group stays: centre (x, z) and radius
    static readonly Dictionary<string, (Vector2 centre, float radius)> Homes = new Dictionary<string, (Vector2, float)>
    {
        { "Horses", (new Vector2(-16.5f, 0f), 6f) },
        { "Corral", (new Vector2(0f, -21f), 4.6f) },
        { "Camels", (new Vector2(16.5f, -8f), 4f) },
        { "Flock", (new Vector2(-5f, 16.5f), 5.5f) },
        { "Dogs", (new Vector2(0f, 9.8f), 2.6f) },
    };

    static readonly Animal[] Herd =
    {
        new Animal("Horse", "Tied", 4f, 6.55f, 0f, "TiedIdle"),
        new Animal("Horse_Grey", "Horses", -13.5f, -2.5f, 60f, "Graze"),
        new Animal("Horse_Black", "Horses", -19f, 2.5f, 160f, "LieDown_Idle"),
        new Animal("Horse_Dun", "Horses", -13f, 2.5f, 110f, "LookAround"),
        new Animal("Foal", "Horses", -15.6f, -1.2f, 40f, "Idle"),
        new Animal("Cow", "Corral", 2.2f, -22f, 200f, "Graze"),
        new Animal("Cow_Brown", "Corral", 3.2f, -19f, 330f, "LieDown_Idle"),
        new Animal("Calf", "Corral", 0.4f, -20.4f, 90f, "LieDown_Idle"),
        new Animal("Yak", "Corral", -2.4f, -23.4f, 150f, "Idle"),
        new Animal("YakCalf", "Corral", -0.6f, -24.4f, 60f, "Graze"),
        new Animal("Camel", "Camels", 15f, -8f, 315f, "LieDown_Idle"),
        new Animal("CamelCalf", "Camels", 17.4f, -6.4f, 230f, "Idle"),
        new Animal("Goat", "Flock", -8f, 14f, 200f, "Graze"),
        new Animal("Goat", "Flock", -1.8f, 18.6f, 40f, "LookAround"),
        new Animal("GoatKid", "Flock", -7.2f, 15.6f, 90f, "Idle"),
        new Animal("GoatKid", "Flock", -2.8f, 17.4f, 300f, "Idle"),
        new Animal("Sheep", "Flock", -4f, 13f, 120f, "Graze"),
        new Animal("Sheep", "Flock", -5.4f, 18f, 250f, "LieDown_Idle"),
        new Animal("Sheep", "Flock", -8.4f, 18.4f, 20f, "Idle"),
        new Animal("Lamb", "Flock", -3.6f, 14.4f, 200f, "Idle"),
        new Animal("Lamb", "Flock", -5.8f, 16.4f, 70f, "LieDown_Idle"),
        new Animal("Dog", "Dogs", -0.6f, 9f, 80f, "ModelIdle"),
        new Animal("Puppy", "Dogs", 0.6f, 10.2f, 250f, "Idle"),
    };

    static AnimalField.Obstacle Box(string name, float x0, float z0, float x1, float z1) =>
        new AnimalField.Obstacle { name = name, min = new Vector2(x0, z0), max = new Vector2(x1, z1) };

    // camp pieces close to where the animals walk
    static AnimalField.Obstacle[] CampPieces() => new[]
    {
        Box("SM_LambPen", -11.7f, -19.5f, -8.3f, -16.5f),
        Box("SM_Trough", -3.7f, -19.9f, -1.3f, -19.1f),
        Box("SM_HayStack", 6.1f, -17.7f, 8.9f, -15.3f),
        Box("SM_HitchingPost", 2.3f, 7.9f, 5.7f, 8.1f),
        Box("SM_ChoppingBlock_Axe", 1.5f, 5.4f, 2.7f, 6.0f),
        Box("SM_Argal_Cakes_2", 2.1f, 6.5f, 3.3f, 7.7f),
        Box("SM_Motorcycle", 0.3f, 5.3f, 1.5f, 7.3f),
        Box("SM_LassoPole", 3.4f, 9.8f, 9.8f, 10.6f),
        Box("SM_ShippingContainer", 7.4f, -3.8f, 13.6f, -1.2f),
        Box("SM_Clothesline", -11.0f, -3.2f, -6.0f, -2.8f),
        Box("SM_BortsLine", -11.4f, -7.0f, -8.2f, -6.8f),
        Box("SM_HorseSkull_Rocks", 13.2f, -12.6f, 14.4f, -11.4f),
        Box("SM_Rock_A", -12.4f, 4.7f, -11.6f, 5.3f),
        Box("SM_Rock_B_2", -17.8f, -4.6f, -16.2f, -3.4f),
        Box("SM_Rock_C_3", 12.1f, -10.8f, 12.7f, -10.4f),
        Box("SM_Rock_D_2", -13.6f, 14.7f, -12.4f, 15.3f),
        Box("SM_Zel", -0.2f, -10.1f, 12.2f, -9.9f),
        Box("SM_Zel_FoalLine", -12.2f, -10.6f, 0.2f, -10.4f),
        Box("SM_WindTurbine", 4.9f, -8.4f, 8.1f, -5.6f),
    };

    [MenuItem("Tools/Living Ger/Add Animals")]
    static void AddFromMenu()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("Leave Play mode first."); return; }
        var ger = GameObject.Find("Ger_Living");
        if (ger == null) { Debug.LogError("Run Tools > Living Ger > Build Ger first: the animals are placed around it."); return; }
        string root = KitSetup.FindRoot();
        if (root == null) return;
        var felt = AssetDatabase.LoadAssetAtPath<Shader>(root + "/Shaders/LivingGer_Felt.shader");
        if (felt == null) { Debug.LogError("Missing the LivingGer/Felt shader."); return; }
        Add(root, felt, ger.transform);
    }

    static void Add(string root, Shader felt, Transform ger)
    {
        foreach (var folder in new[] { "Materials", "Prefabs", "Animators" })
            if (!AssetDatabase.IsValidFolder(root + "/" + folder)) AssetDatabase.CreateFolder(root, folder);
        KitSetup.SetTexture(root, "T_Felt_Detail", 1024, false);

        var prefabs = new Dictionary<string, GameObject>();
        try
        {
            int i = 0;
            foreach (var k in Kinds)
            {
                EditorUtility.DisplayProgressBar("Living Ger animals", k.Key, i++ / (float)Kinds.Count);
                var prefab = MakePrefab(root, felt, k.Key, k.Value);
                if (prefab != null) prefabs[k.Key] = prefab;
            }
        }
        finally { EditorUtility.ClearProgressBar(); }

        var old = ger.Find("Animals_Felt");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var group = new GameObject("Animals_Felt");
        Undo.RegisterCreatedObjectUndo(group, "Add animals");
        group.transform.SetParent(ger, false);
        group.AddComponent<AnimalField>().obstacles = CampPieces();

        int placed = 0;
        foreach (var a in Herd)
        {
            if (!prefabs.TryGetValue(a.kind, out var prefab)) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
            go.transform.localPosition = new Vector3(a.x, 0f, a.z);
            go.transform.localRotation = Quaternion.Euler(0f, a.yaw, 0f);
            var roam = go.GetComponent<AnimalRoam>();
            roam.firstClip = a.clip;
            roam.roams = Homes.TryGetValue(a.home, out var h);
            roam.home = roam.roams ? h.centre : new Vector2(a.x, a.z);
            roam.homeRadius = roam.roams ? h.radius : 0f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(roam);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            placed++;
        }
        int off = HideOldAnimals(group.transform);
        EditorSceneManager.MarkSceneDirty(group.scene);
        Selection.activeGameObject = group;
        if (placed != Herd.Length) Debug.LogWarning($"Placed {placed} animals, expected {Herd.Length}. See the errors above.");
        Debug.Log($"Animals added: {placed}, {off} older animals turned off.", group);
    }

    internal static GameObject MakePrefab(string root, Shader felt, string kind, Kind k)
    {
        string path = $"{root}/Models/Animals/SK_{kind}.fbx";
        if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) { Debug.LogError($"Missing model SK_{kind}.fbx"); return null; }
        string texture = $"T_Animal_{kind}_Felt";
        KitSetup.SetTexture(root, texture, 1024, true);
        var mat = KitSetup.FeltMaterial(root, felt, "LG_Animal_" + kind, texture);

        mi.globalScale = 1f;
        mi.useFileUnits = true;
        mi.bakeAxisConversion = true;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importVisibility = false;
        mi.importBlendShapes = false;
        mi.addCollider = false;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.None;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_Animal_" + kind), mat);
        mi.animationType = ModelImporterAnimationType.Generic;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = true;
        mi.animationCompression = ModelImporterAnimationCompression.Optimal;
        mi.clipAnimations = new ModelImporterClipAnimation[0];
        mi.SaveAndReimport();

        var clips = mi.defaultClipAnimations;                                       // named Armature_Foal|Foal_Walk in the file
        foreach (var c in clips) { c.name = c.name.Substring(c.name.LastIndexOf('|') + 1); c.loopTime = true; }
        mi.clipAnimations = clips;
        mi.SaveAndReimport();

        var controller = MakeController($"{root}/Animators/AC_{kind}.controller", kind, path);
        if (controller == null) return null;

        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        go.name = kind;
        if (!go.TryGetComponent(out Animator animator)) animator = go.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) { r.quality = SkinQuality.Bone4; r.updateWhenOffscreen = false; }
        var roam = go.AddComponent<AnimalRoam>();
        roam.clipPrefix = kind;
        roam.walkSpeed = k.walk;
        roam.walkClipSpeed = k.walkClip;
        roam.runSpeed = k.run;
        roam.runClipSpeed = k.runClip;
        roam.bodyRadius = k.radius;
        roam.turnSpeed = k.turn;
        roam.playful = k.young;
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{root}/Prefabs/{kind}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static AnimatorController MakeController(string path, string kind, string model)
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath(model).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).OrderBy(c => c.name).ToArray();
        if (clips.All(c => c.name != kind + "_Idle")) { Debug.LogError($"No {kind}_Idle clip in {Path.GetFileName(model)}"); return null; }
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (ac == null) ac = AnimatorController.CreateAnimatorControllerAtPath(path);
        var machine = ac.layers[0].stateMachine;
        foreach (var s in machine.states) machine.RemoveState(s.state);
        AddPace(ac);
        foreach (var c in clips)
        {
            var state = machine.AddState(c.name);
            state.motion = c;
            if (c.name == kind + "_Walk" || c.name == kind + "_Run") FollowPace(state);
            if (c.name == kind + "_Idle") machine.defaultState = state;
        }
        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
        return ac;
    }

    /// <summary>The controller's Pace number: AnimalRoam sets the speed of the Walk and Run clips with it.</summary>
    internal static void AddPace(AnimatorController ac)
    {
        if (ac.parameters.All(p => p.name != "Pace"))
            ac.AddParameter(new AnimatorControllerParameter { name = "Pace", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
    }

    internal static void FollowPace(AnimatorState state) { state.speedParameter = "Pace"; state.speedParameterActive = true; }

    /// <summary>Turns off (doesn't delete) the earlier animals if they are in the scene.</summary>
    static int HideOldAnimals(Transform group)
    {
        int n = 0;
        foreach (var r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
        {
            if (!r.name.StartsWith("SK_") || !Kinds.ContainsKey(r.name.Substring(3)) || r.transform.IsChildOf(group)) continue;
            var animator = r.GetComponentInParent<Animator>();
            var go = animator != null ? animator.gameObject : r.transform.parent != null ? r.transform.parent.gameObject : r.gameObject;
            Undo.RecordObject(go, "Turn off old animal");
            go.SetActive(false);
            n++;
        }
        return n;
    }
}
