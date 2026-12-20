using System.Linq;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds the Felting phase into the open scene: the WetWoolTuft prefab, the quilt lying on the
/// ground (WoolGrid + QuiltRoller), the wool basket beside it, the roll rod, and a placeholder water
/// bottle in the right hand. Wires it all into FeltingSequence and PhaseManager's felting group, and
/// sets every beating clump to turn into a quilt tuft once it's fully beaten.
///
/// Tools > Manzmaa > Build Felting Area          — refuses if FeltingGroup already exists (delete it to rebuild;
///                                                 an existing WaterBottle is reused, not rebuilt).
///                                                 This builds it on the ground: run Raise Felting Area
///                                                 afterwards to put it on the table.
/// Tools > Manzmaa > Use Selected As Water Bottle — swap the placeholder bottle for a real model.
/// </summary>
public static class FeltingSetup
{
    const string WoolModel = "Assets/Models/Wool.fbx";
    const string QuiltModel = "Assets/Models/Quilt.fbx";
    const string BasketModel = "Assets/Models/Basket.fbx";
    const string WoodMaterial = "Assets/Manzmaa/Materials/FeltMaterial_Wood.mat";
    const string TuftPrefab = "Assets/Prefabs/WetWoolTuft.prefab";
    const string BottleMaterial = "Assets/Materials/WaterBottle_Placeholder.mat";

    const int GridSize = 4;             // 4 x 4 squares = 16 pieces of wool
    const float QuiltScale = 2.4f;      // Quilt.fbx is 2 m square -> 4.8 m on the ground
    const float WoolModelSquare = 0.25f; // square size Wool.fbx is modelled for at scale 1
    const float WoolModelWidth = 0.26f;  // Wool.fbx tuft width at scale 1
    const float WoolModelHeight = 0.107f;

    static float QuiltWidth => 2f * QuiltScale;
    static float TuftScale => QuiltWidth / GridSize / WoolModelSquare;

    [MenuItem("Tools/Manzmaa/Build Felting Area")]
    public static void Build()
    {
        var phases = Object.FindAnyObjectByType<PhaseManager>(FindObjectsInactive.Include);
        if (phases == null) { Debug.LogError("Felting setup: no PhaseManager in the open scene."); return; }
        if (GameObject.Find("FeltingGroup") != null || Object.FindAnyObjectByType<FeltingSequence>(FindObjectsInactive.Include) != null)
        {
            Debug.LogWarning("Felting setup: a FeltingGroup already exists in this scene. Delete it first to rebuild.");
            return;
        }
        var rig = Object.FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
        if (rig == null) { Debug.LogError("Felting setup: no OVRCameraRig in the open scene."); return; }

        EnsureWoolReadable();
        var tuft = BuildTuftPrefab();
        var wood = AssetDatabase.LoadAssetAtPath<Material>(WoodMaterial);

        // Root = centre of the quilt, on open ground just south of the beating clumps, facing south
        // (local +Z) so the player can stand where they beat the wool and look across the quilt.
        // Move/turn FeltingGroup in the Scene view to put it somewhere else.
        var root = new GameObject("FeltingGroup");
        Undo.RegisterCreatedObjectUndo(root, "Build Felting Area");
        root.transform.SetPositionAndRotation(new Vector3(-4.25f, 0.03f, 5.6f), Quaternion.Euler(0f, 180f, 0f));
        var sequence = root.AddComponent<FeltingSequence>();
        var playerStart = NewChild(root.transform, "PlayerStart", new Vector3(0f, 0f, -(QuiltWidth * 0.5f + 0.6f)));

        // Quilt lying on the ground, with its grid and roller.
        var quilt = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(QuiltModel), root.transform);
        quilt.name = "Quilt";
        quilt.transform.localPosition = new Vector3(0f, 0.01f, 0f);   // just above the ground, no z-fighting
        quilt.transform.localScale = Vector3.one * QuiltScale;

        var placed = new GameObject("PlacedWool").transform;
        placed.SetParent(root.transform, false);

        var grid = quilt.AddComponent<WoolGrid>();
        grid.columns = GridSize;
        grid.rows = GridSize;
        grid.quiltSize = new Vector2(2f, 2f);
        grid.surfaceHeight = 0.03f;
        grid.woolPrefab = tuft;
        grid.woolParent = placed;
        grid.clickToPlace = false;
        grid.lineWidth = 0.025f;

        var roller = quilt.AddComponent<QuiltRoller>();
        roller.rollClip = AssetDatabase.LoadAllAssetsAtPath(QuiltModel).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
        roller.grid = grid;

        var supply = BuildBasket(root.transform, grid, tuft, placed);
        var handle = BuildRollHandle(root.transform, roller, wood);
        var bottle = Object.FindAnyObjectByType<WaterPourer>(FindObjectsInactive.Include) ?? BuildWaterBottle(rig.rightHandAnchor);

        SetFields(sequence, so =>
        {
            so.FindProperty("grid").objectReferenceValue = grid;
            so.FindProperty("roller").objectReferenceValue = roller;
            so.FindProperty("supply").objectReferenceValue = supply;
            so.FindProperty("waterBottle").objectReferenceValue = bottle;
            so.FindProperty("rollHandle").objectReferenceValue = handle;
            so.FindProperty("playerStart").objectReferenceValue = playerStart;
            so.FindProperty("barMargin").floatValue = 1.4f;
        });

        SetFields(phases, so =>
        {
            var group = so.FindProperty("feltingGroup");
            group.arraySize = 1;
            group.GetArrayElementAtIndex(0).objectReferenceValue = root;
        });

        int clumps = SetBeatenClumpsToTufts();

        root.SetActive(false);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log($"Felting setup: built FeltingGroup ({QuiltWidth:0.#} m quilt on the ground, {GridSize}x{GridSize} grid, wool basket, roll rod), " +
                  $"assigned it to PhaseManager's felting group, and set {clumps} beating clumps to turn into tufts. Save the scene to keep it.");
    }

    [MenuItem("Tools/Manzmaa/Use Selected As Water Bottle")]
    public static void UseSelectedAsWaterBottle()
    {
        var model = Selection.activeObject as GameObject;
        var pourer = Object.FindAnyObjectByType<WaterPourer>(FindObjectsInactive.Include);
        if (model == null || pourer == null)
        {
            Debug.LogWarning("Select your water bottle model (in the Project window), then run this again. " +
                             "The scene needs the WaterBottle made by Build Felting Area.");
            return;
        }

        var bottle = pourer.transform;
        Undo.RegisterFullObjectHierarchyUndo(bottle.gameObject, "Use Selected As Water Bottle");
        var old = bottle.Find("BottleModel");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var placeholder = bottle.Find("PlaceholderModel");
        if (placeholder != null) placeholder.gameObject.SetActive(false);

        var instance = PrefabUtility.IsPartOfPrefabAsset(model)
            ? (GameObject)PrefabUtility.InstantiatePrefab(model, bottle)
            : Object.Instantiate(model, bottle);
        instance.name = "BottleModel";
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        Undo.RegisterCreatedObjectUndo(instance, "Use Selected As Water Bottle");
        foreach (var c in instance.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);   // the stream must not hit the bottle itself

        EditorSceneManager.MarkSceneDirty(bottle.gameObject.scene);
        Selection.activeGameObject = instance;
        Debug.Log("Water bottle model added under WaterBottle. Turn/scale 'BottleModel' so it stands upright in the hand, " +
                  "then move 'Spout' to the bottle's mouth (green arrow pointing out of the opening).");
    }

    // ---- Pieces -------------------------------------------------------------

    static void EnsureWoolReadable()
    {
        // QuiltRoller re-skins the wool to the quilt's bones, which needs the mesh data on the CPU.
        var importer = (ModelImporter)AssetImporter.GetAtPath(WoolModel);
        if (importer.isReadable) return;
        importer.isReadable = true;
        importer.SaveAndReimport();
    }

    static GameObject BuildTuftPrefab()
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(TuftPrefab);
        if (existing != null)
        {
            SetDropHeight(existing.GetComponent<PlaceableWool>());
            return existing;
        }

        var root = new GameObject("WetWoolTuft");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(WoolModel), root.transform);
        model.name = "Wool";

        var bounds = model.GetComponentInChildren<Renderer>().bounds;
        var box = root.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = bounds.size;

        var rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;      // sits in the basket / on the quilt; WoolGrid and PlaceableWool move it
        rb.useGravity = false;

        root.AddComponent<WetWool>();
        var grabbable = AddGrabbable(root, rb);
        var placeable = root.AddComponent<PlaceableWool>();
        SetFields(placeable, so => so.FindProperty("_grabbable").objectReferenceValue = grabbable);
        SetDropHeight(placeable);

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, TuftPrefab);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // The quilt is on the ground, so a tuft held at standing hand height must still snap.
    static void SetDropHeight(PlaceableWool placeable)
    {
        if (placeable == null) return;
        SetFields(placeable, so => so.FindProperty("maxDropHeight").floatValue = 1.8f);
        EditorUtility.SetDirty(placeable);
        AssetDatabase.SaveAssetIfDirty(placeable.gameObject);
    }

    /// <summary>A wide, shallow basket on the ground beside the quilt's near-right corner, with three
    /// tufts lying inside it.</summary>
    static WoolSupply BuildBasket(Transform parent, WoolGrid grid, GameObject tuft, Transform placed)
    {
        float tuftWidth = WoolModelWidth * TuftScale;
        float ring = tuftWidth * 0.62f;                       // tuft centres sit on this circle
        float basketWidth = 2f * ring + tuftWidth + 0.2f;
        float basketHeight = WoolModelHeight * TuftScale * 0.6f;   // rim reaches a bit over half the tuft height

        var basket = new GameObject("WoolBasket");
        basket.transform.SetParent(parent, false);
        basket.transform.localPosition = new Vector3(QuiltWidth * 0.5f + basketWidth * 0.5f + 0.3f, 0f, -QuiltWidth * 0.25f);

        // Widened across (X/Z) to hold the tufts; only made as tall as needed (Y).
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BasketModel), basket.transform);
        model.transform.localScale = new Vector3(basketWidth / 0.236f, basketHeight / 0.088f, basketWidth / 0.236f);

        var slots = new Transform[3];
        for (int i = 0; i < slots.Length; i++)
        {
            float a = (90f + i * 120f) * Mathf.Deg2Rad;
            slots[i] = NewChild(basket.transform, $"Slot{i + 1}", new Vector3(Mathf.Cos(a) * ring, 0.03f + i * 0.04f, Mathf.Sin(a) * ring));
            slots[i].localRotation = Quaternion.Euler(0f, 40f + i * 75f, 0f);
        }

        var supply = basket.AddComponent<WoolSupply>();
        SetFields(supply, so =>
        {
            so.FindProperty("grid").objectReferenceValue = grid;
            so.FindProperty("woolPrefab").objectReferenceValue = tuft;
            var slotsProp = so.FindProperty("slots");
            slotsProp.arraySize = slots.Length;
            for (int i = 0; i < slots.Length; i++) slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
            so.FindProperty("fitToGrid").boolValue = true;
            so.FindProperty("modelSquareSize").floatValue = WoolModelSquare;
            so.FindProperty("placedParent").objectReferenceValue = placed;
        });
        return supply;
    }

    static QuiltRollHandle BuildRollHandle(Transform parent, QuiltRoller roller, Material wood)
    {
        float length = QuiltWidth + 0.2f;

        var go = new GameObject("RollHandle");
        go.transform.SetParent(parent, false);

        var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rod.name = "Rod";
        Object.DestroyImmediate(rod.GetComponent<Collider>());
        rod.transform.SetParent(go.transform, false);
        rod.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);   // lie along the quilt's width
        rod.transform.localScale = new Vector3(0.07f, length * 0.5f, 0.07f);
        if (wood != null) rod.GetComponent<Renderer>().sharedMaterial = wood;

        var box = go.AddComponent<BoxCollider>();
        box.size = new Vector3(length, 0.12f, 0.12f);
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        var grabbable = AddGrabbable(go, rb);
        var handle = go.AddComponent<QuiltRollHandle>();
        SetFields(handle, so =>
        {
            so.FindProperty("roller").objectReferenceValue = roller;
            so.FindProperty("_grabbable").objectReferenceValue = grabbable;
            so.FindProperty("restHeight").floatValue = 0.06f;
        });
        go.SetActive(false);
        return handle;
    }

    static WaterPourer BuildWaterBottle(Transform hand)
    {
        var bottle = new GameObject("WaterBottle");
        Undo.RegisterCreatedObjectUndo(bottle, "Build Felting Area");
        bottle.transform.SetParent(hand, false);
        bottle.transform.localPosition = new Vector3(0f, -0.02f, 0.03f);

        var mat = AssetDatabase.LoadAssetAtPath<Material>(BottleMaterial);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.55f, 0.8f, 1f) };
            AssetDatabase.CreateAsset(mat, BottleMaterial);
        }

        var model = new GameObject("PlaceholderModel").transform;
        model.SetParent(bottle.transform, false);
        Cylinder(model, "Body", new Vector3(0f, 0.1f, 0f), new Vector3(0.075f, 0.1f, 0.075f), mat);
        Cylinder(model, "Neck", new Vector3(0f, 0.215f, 0f), new Vector3(0.03f, 0.02f, 0.03f), mat);
        Cylinder(model, "Cap", new Vector3(0f, 0.24f, 0f), new Vector3(0.034f, 0.008f, 0.034f), mat);

        var spout = NewChild(bottle.transform, "Spout", new Vector3(0f, 0.25f, 0f));
        var pourer = bottle.AddComponent<WaterPourer>();
        SetFields(pourer, so => so.FindProperty("spout").objectReferenceValue = spout);
        bottle.SetActive(false);
        return pourer;
    }

    /// <summary>Every beating clump turns into a quilt-sized Wool.fbx tuft once fully beaten.</summary>
    static int SetBeatenClumpsToTufts()
    {
        var woolModel = AssetDatabase.LoadAssetAtPath<GameObject>(WoolModel);
        var clumps = Object.FindObjectsByType<WoolBeating>(FindObjectsInactive.Include);
        foreach (var clump in clumps)
        {
            Undo.RecordObject(clump, "Beaten clumps to tufts");
            SetFields(clump, so =>
            {
                so.FindProperty("beatenTuftPrefab").objectReferenceValue = woolModel;
                so.FindProperty("beatenTuftWidth").floatValue = WoolModelWidth * TuftScale;
            });
        }
        return clumps.Length;
    }

    /// <summary>Grabbable on the object plus controller and hand grab interactables on a child —
    /// the same setup the Meta "Grab Interaction" building block gives the sheep.</summary>
    static Grabbable AddGrabbable(GameObject go, Rigidbody rb)
    {
        var grabbable = go.AddComponent<Grabbable>();
        SetFields(grabbable, so =>
        {
            so.FindProperty("_targetTransform").objectReferenceValue = go.transform;
            so.FindProperty("_rigidbody").objectReferenceValue = rb;
            so.FindProperty("_kinematicWhileSelected").boolValue = true;
            so.FindProperty("_throwWhenUnselected").boolValue = false;
        });

        var interaction = new GameObject("GrabInteraction");
        interaction.transform.SetParent(go.transform, false);
        var grab = interaction.AddComponent<GrabInteractable>();
        var handGrab = interaction.AddComponent<HandGrabInteractable>();
        foreach (var c in new Component[] { grab, handGrab })
            SetFields(c, so =>
            {
                so.FindProperty("_pointableElement").objectReferenceValue = grabbable;
                so.FindProperty("_rigidbody").objectReferenceValue = rb;
            });
        return grabbable;
    }

    // ---- Helpers ------------------------------------------------------------

    static Transform NewChild(Transform parent, string name, Vector3 localPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }

    static void Cylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());   // the stream must not hit the bottle itself
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static void SetFields(Object target, System.Action<SerializedObject> edit)
    {
        var so = new SerializedObject(target);
        edit(so);
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
