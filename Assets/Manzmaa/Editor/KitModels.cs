using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Puts the models of Assets/LivingGerKit into the workshop's own scene. The kit's "Build Ger" menu makes a new
/// ger with its own layout; this keeps the ger, the furniture and the camp where they are, with their info cards,
/// colliders and jobs in the story, and only changes what they look like.
/// </summary>
static partial class KitModels
{
    const string Kit = "Assets/LivingGerKit";

    [MenuItem("Tools/Manzmaa/Living Ger Kit/1. Import Models")]
    static void Import()
    {
        KitSetup.SetTexture(Kit, "T_GerKit_Atlas_Felt", 2048, true);
        KitSetup.SetTexture(Kit, "T_GerTools_Atlas_Felt", 2048, true);
        KitSetup.SetTexture(Kit, "T_Felt_Detail", 1024, false);
        foreach (string f in new[] { "Materials", "Prefabs", "Animators" })
            if (!AssetDatabase.IsValidFolder(Kit + "/" + f)) AssetDatabase.CreateFolder(Kit, f);
        Shader felt = Shader.Find("LivingGer/Felt"), wind = Shader.Find("LivingGer/Felt Wind");
        var slots = new Dictionary<string, Material>
        {
            { "M_GerKit", KitSetup.FeltMaterial(Kit, felt, "LG_GerKit", "T_GerKit_Atlas_Felt") },
            { "M_Tools", KitSetup.FeltMaterial(Kit, felt, "LG_Tools", "T_GerTools_Atlas_Felt") },
            { "M_Rope", KitSetup.FeltMaterial(Kit, wind, "LG_Rope", "T_GerKit_Atlas_Felt") },
            { "M_Fabric", KitSetup.FeltMaterial(Kit, wind, "LG_Fabric", "T_GerKit_Atlas_Felt") },
        };
        AssetDatabase.SaveAssets();
        foreach (string model in new[] { "GerKit", "Stove", "Interior", "Camp", "Tools" })
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath($"{Kit}/Models/LivingGer_{model}.fbx");
            mi.globalScale = 1f; mi.useFileUnits = true; mi.bakeAxisConversion = false; mi.preserveHierarchy = true;
            mi.importCameras = mi.importLights = mi.importVisibility = mi.importBlendShapes = mi.addCollider = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            // The ger, the stove and the furniture are in the baked light.
            mi.generateSecondaryUV = model == "GerKit" || model == "Stove" || model == "Interior";
            mi.secondaryUVMarginMethod = ModelImporterSecondaryUVMarginMethod.Calculate;
            mi.secondaryUVMinLightmapResolution = 32f;
            mi.secondaryUVMinObjectScale = 1f;
            foreach (var s in slots) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), s.Key), s.Value);
            mi.SaveAndReimport();
        }
        Debug.Log("[KitModels] imported.");
    }

    /// <summary>Every piece of the kit by name, as it stands in its model.</summary>
    internal static Dictionary<string, Transform> Pieces()
    {
        var all = new Dictionary<string, Transform>();
        foreach (string model in new[] { "GerKit", "Stove", "Interior", "Camp", "Tools" })
            foreach (Transform t in AssetDatabase.LoadAssetAtPath<GameObject>($"{Kit}/Models/LivingGer_{model}.fbx").GetComponentsInChildren<Transform>(true))
                all[t.name] = t;
        return all;
    }
}

static partial class KitModels
{
    const StaticEditorFlags Moves = StaticEditorFlags.ContributeGI | StaticEditorFlags.OccludeeStatic;   // in the baked light, but not merged: wind or the cover moves it
    const StaticEditorFlags Still = Moves | StaticEditorFlags.BatchingStatic;
    // Clusters of argal this near the workshop get the new model. Further out nobody can see the difference.
    const float NewArgalWithin = 24f;

    [MenuItem("Tools/Manzmaa/Living Ger Kit/2. Swap Models In Scene")]
    static void Swap()
    {
        var kit = Pieces();
        var living = GameObject.Find("Ger_Living");
        foreach (string part in new[] { "LivingGer_Ger", "Furniture" })
        {
            var go = living.transform.Find(part).gameObject;
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go)) PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        Ger(living.transform.Find("LivingGer_Ger"), kit);
        Furniture(living.transform.Find("Furniture"), kit);
        int camp = Camp(GameObject.Find("Environment").transform, kit);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(living.scene);
        Debug.Log($"[KitModels] ger, furniture and {camp} camp pieces have the new models.");
    }

    // ---- The ger -------------------------------------------------------------------------

    static void Ger(Transform ger, Dictionary<string, Transform> kit)
    {
        // The old floor and lining stay as invisible walls, so walking works as before.
        foreach (string name in new[] { "GER_Floor", "GER_Liner" })
        {
            Transform t = ger.Find(name);
            Object.DestroyImmediate(t.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(t.GetComponent<MeshFilter>());
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        }

        // One leaf becomes two.
        Transform leaf = ger.Find("GER_Door_Leaf");
        if (leaf != null)
        {
            foreach (Transform c in leaf.Cast<Transform>().ToList()) Object.DestroyImmediate(c.gameObject);
            leaf.name = "GER_Door_Leaf_E";
            Object.Instantiate(leaf.gameObject, ger).name = "GER_Door_Leaf_W";
        }

        foreach (string old in new[] { "GER_Band", "GER_Canvas", "GER_Canvas_Roof", "GER_Door_Frame", "GER_Door_Hardware", "GER_Khana", "GER_Orkh", "GER_Rope_E", "GER_Rope_N", "GER_Rope_W",
                                       "GER_Skirt", "GER_Stone_E", "GER_Stone_W", "GER_Strap_1", "GER_Strap_2", "GER_Strap_3", "GER_Toono_Glass", "GER_Uni" })
        {
            Transform t = ger.Find(old);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }

        string[] cover = { "GER_Felt", "GER_Canvas", "GER_Liner", "GER_Skirt", "GER_Belt", "GER_Uudevch", "GER_Urkh", "GER_Chagtaga" };
        foreach (var k in kit.Values.Where(t => t.name.StartsWith("GER_")).OrderBy(t => t.name))
        {
            Transform t = Same(ger, k, k.name.StartsWith("GER_Door_Leaf") ? StaticEditorFlags.OccludeeStatic : cover.Any(k.name.StartsWith) ? Moves : Still);
            if (k.name.StartsWith("GER_Uni_")) t.GetComponent<MeshRenderer>().scaleInLightmap = 0.5f;
        }

        var doors = new List<GerDoor>();
        foreach (string side in new[] { "E", "W" })
        {
            Transform t = ger.Find("GER_Door_Leaf_" + side);
            Bounds b = t.GetComponent<MeshFilter>().sharedMesh.bounds;
            var box = t.GetComponent<BoxCollider>();
            box.center = b.center; box.size = b.size;
            var door = t.GetComponent<GerDoor>();
            door.OpenAngle = side == "E" ? -100f : 100f;      // both outward
            doors.Add(door);
        }
        for (int i = 0; i < 2; i++)
        {
            var so = new SerializedObject(doors[i]);
            so.FindProperty("otherLeaf").objectReferenceValue = doors[1 - i];
            if (i == 1) so.FindProperty("swingSound").objectReferenceValue = null;      // one sound for the two
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        // The second leaf has no sound of its own, so the first one always plays it.
    }

    /// <summary>A newer kit: every piece of the ger gets its place and model from it, new pieces are added. The rest of
    /// Ger_Living (furniture, stove, doors) keeps what was set up on it. Tools/Manzmaa/Build Ger Story calls this.</summary>
    internal static int UpdateGer(Transform living)
    {
        Transform ger = living.Find("LivingGer_Ger");
        int n = 0;
        foreach (var k in Pieces().Values.Where(t => t.name.StartsWith("GER_") && t.GetComponent<MeshFilter>() != null))
        {
            Transform old = ger.Find(k.name);
            Same(ger, k, old != null ? GameObjectUtility.GetStaticEditorFlags(old.gameObject) : Moves);
            n++;
        }
        return n;
    }

    /// <summary>The child with the kit piece's name, made if it's missing, with its model and its place.</summary>
    static Transform Same(Transform parent, Transform k, StaticEditorFlags flags)
    {
        Transform t = parent.Find(k.name);
        if (t == null)
        {
            t = new GameObject(k.name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            t.SetParent(parent, false);
            t.gameObject.layer = parent.gameObject.layer;
            t.localScale = Vector3.one;
        }
        t.localPosition = k.localPosition;
        t.localRotation = k.localRotation;
        t.GetComponent<MeshFilter>().sharedMesh = k.GetComponent<MeshFilter>().sharedMesh;
        t.GetComponent<MeshRenderer>().sharedMaterials = k.GetComponent<MeshRenderer>().sharedMaterials;
        GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
        return t;
    }

    // ---- Any piece that keeps its place ------------------------------------------------------

    static void Look(Transform t, Transform k, StaticEditorFlags childFlags)
    {
        var mf = t.GetComponent<MeshFilter>();
        Mesh mesh = k.GetComponent<MeshFilter>().sharedMesh;
        Bounds was = mf.sharedMesh.bounds, now = mesh.bounds;
        mf.sharedMesh = mesh;
        t.GetComponent<MeshRenderer>().sharedMaterials = k.GetComponent<MeshRenderer>().sharedMaterials;
        foreach (var box in t.GetComponents<BoxCollider>())
        {
            box.center += now.center - was.center;
            box.size = Vector3.Max(box.size + now.size - was.size, Vector3.one * 0.02f);
        }
        foreach (var mc in t.GetComponents<MeshCollider>()) mc.sharedMesh = mesh;
        Parts(t, k, childFlags);     // ropes and cloth
    }

    static void Parts(Transform t, Transform k, StaticEditorFlags flags)
    {
        foreach (Transform c in k) if (c.GetComponent<MeshFilter>() != null) Parts(Same(t, c, flags), c, flags);
    }

    static void Furniture(Transform room, Dictionary<string, Transform> kit)
    {
        foreach (Transform t in room.Cast<Transform>().ToList())
            if (t.name != "F_Stove" && t.name != "F_FuelBox" && kit.TryGetValue(t.name, out Transform k)) Look(t, k, Moves);

        Stove(room, kit);

        Transform box = room.Find("F_FuelBox"), kb = kit["STV_FuelBox"];
        box.localPosition = kb.localPosition;
        box.localRotation = kb.localRotation;
        box.GetComponent<MeshFilter>().sharedMesh = kb.GetComponent<MeshFilter>().sharedMesh;
        box.GetComponent<MeshRenderer>().sharedMaterials = kb.GetComponent<MeshRenderer>().sharedMaterials;
        for (int i = 1; i <= 6; i++)
        {
            Transform k = kit[$"STV_Argal_{i:00}"], t = Same(box, k, Still);
            t.localPosition = Quaternion.Inverse(kb.localRotation) * (k.localPosition - kb.localPosition);
            t.localRotation = Quaternion.Inverse(kb.localRotation) * k.localRotation;
        }
        Fit(box, kb.GetComponent<MeshFilter>().sharedMesh.bounds, 0f);
        Info(box, box.position + Vector3.up * 0.95f);

        Transform lid = Same(room, kit["STV_PotLid"], Still);
        lid.localPosition = new Vector3(lid.localPosition.x, 0.14f, lid.localPosition.z);
    }

    /// <summary>Its body is F_Stove, the other parts hang on it. The fire door and the lid are closed; the player opens
    /// them. The door opens with a tap. Tools/Manzmaa/Build Milk Tea Ending makes the lid something to take off.</summary>
    static void Stove(Transform room, Dictionary<string, Transform> kit)
    {
        Transform stove = room.Find("F_Stove"), body = kit["STV_Body"];
        stove.localPosition = body.localPosition;
        stove.localRotation = body.localRotation;
        stove.GetComponent<MeshFilter>().sharedMesh = body.GetComponent<MeshFilter>().sharedMesh;
        stove.GetComponent<MeshRenderer>().sharedMaterials = body.GetComponent<MeshRenderer>().sharedMaterials;
        foreach (string part in new[] { "Base", "Pad", "Grate", "AshDrawer", "Door", "Lid", "Pipe_1", "Pipe_2", "Pipe_3", "Pipe_Elbow" })
        {
            Transform k = kit["STV_" + part], t = Same(stove, k, part == "Door" || part == "Lid" ? Moves : Still);
            t.localPosition = Quaternion.Inverse(body.localRotation) * (k.localPosition - body.localPosition);
            t.localRotation = Quaternion.Inverse(body.localRotation) * k.localRotation;
        }
        Transform leaf = stove.Find("STV_Door");
        if (!leaf.TryGetComponent(out BoxCollider tap)) tap = leaf.gameObject.AddComponent<BoxCollider>();
        Bounds size = leaf.GetComponent<MeshFilter>().sharedMesh.bounds;
        tap.center = size.center; tap.size = size.size + Vector3.one * 0.02f;
        tap.isTrigger = true;       // open, it mustn't stand in the player's way
        if (!leaf.TryGetComponent(out GerDoor door)) door = leaf.gameObject.AddComponent<GerDoor>();
        door.OpenAngle = 110f;
        Fit(stove, body.GetComponent<MeshFilter>().sharedMesh.bounds, 0.26f);
        Info(stove, room.TransformPoint(kit["Info_F_Stove"].localPosition));
    }

    static void Fit(Transform t, Bounds b, float down)
    {
        b.SetMinMax(b.min + Vector3.down * down, b.max);
        foreach (var box in t.GetComponents<BoxCollider>()) { box.center = b.center; box.size = b.size; }
    }

    static void Info(Transform t, Vector3 at) { Transform i = t.Find("Info_" + t.name); if (i != null) i.position = at; }

    // ---- The camp -----------------------------------------------------------------------------

    static int Camp(Transform env, Dictionary<string, Transform> kit)
    {
        int n = 0;
        foreach (Transform t in env.Cast<Transform>().ToList())
        {
            string name = t.name.Split(' ')[0];
            if (t.GetComponent<MeshFilter>() == null || !kit.TryGetValue(name, out Transform k)) continue;
            if (name == "SM_Outhouse") Outhouse(t, k); else Look(t, k, 0);
            n++;
        }
        Vector3 middle = new Vector3(0f, 0f, 3.3f);
        Transform steppe = env.Find("Argal_Steppe"), cakes = kit["SM_Argal_Cakes"], pile = kit["SM_Argal_Pile"];
        foreach (Transform t in steppe)
        {
            Vector3 d = t.position - middle; d.y = 0f;
            if (t.name.StartsWith("SM_Argal_Cakes")) { if (d.magnitude < NewArgalWithin && t.GetComponent<MeshFilter>() != null) { Look(t, cakes, 0); n++; } }
            else if (t.name.StartsWith("SM_Argal_Pile"))
            {
                // These are prefabs of the old pile with their size in their colliders: the new one is scaled to that size.
                var old = t.GetComponentInChildren<MeshFilter>();
                if (old == null || old.name == "SM_Argal_Pile_New") continue;
                Bounds b = old.GetComponent<Renderer>().bounds;
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
                Transform p = Same(t, pile, 0);
                p.name = "SM_Argal_Pile_New";
                Bounds nb = pile.GetComponent<MeshFilter>().sharedMesh.bounds;
                float size = Mathf.Max(b.size.x, b.size.z) / Mathf.Max(nb.size.x, nb.size.z);
                p.rotation = Quaternion.Euler(0f, t.eulerAngles.y, 0f);
                p.localScale = Vector3.one * (size / t.lossyScale.x);
                p.position = new Vector3(b.center.x, b.min.y, b.center.z);
                n++;
            }
        }
        // The turbine's head and blades, and the saddle that belongs on the rack.
        Transform rack = env.Find("SM_SaddleRack");
        Transform saddle = Same(rack, kit["SM_Saddle"], 0);
        saddle.localPosition = new Vector3(0f, kit["SM_Saddle"].localPosition.y, 0f);
        saddle.localRotation = Quaternion.Inverse(kit["SM_SaddleRack"].localRotation) * kit["SM_Saddle"].localRotation;
        Same(saddle, kit["SM_Saddle_Straps"], 0);
        return n;
    }

    /// <summary>The door swings by itself, and the floor boards over the pit are out: OuthousePits has its own.</summary>
    static void Outhouse(Transform t, Transform k)
    {
        const string dir = "Assets/Manzmaa/Art/Outhouse/";
        Mesh whole = k.GetComponent<MeshFilter>().sharedMesh;
        int[] part = MilkTeaBuilder.Parts(whole);
        var box = MilkTeaBuilder.PartBounds(whole, part);
        bool IsDoor(int i) => box[part[i]].center.z > 0.66f;
        bool IsBoard(int i) { Bounds b = box[part[i]]; return b.max.y < 0.09f && b.size.x > 1f && b.center.z < 0.45f; }
        Vector3 hinge = new Vector3(0.41f, 0f, 0.655f);
        Matrix4x4 shut = Matrix4x4.Rotate(Quaternion.Euler(0f, -14.4f, 0f)) * Matrix4x4.Translate(-hinge);     // it's modelled ajar
        Mesh body = MilkTeaBuilder.Cut(whole, i => !IsDoor(i) && !IsBoard(i), Matrix4x4.identity, dir + "Kit_Outhouse_Body.asset");
        Mesh leaf = MilkTeaBuilder.Cut(whole, IsDoor, shut, dir + "Kit_Outhouse_Door.asset");
        Material mat = k.GetComponent<MeshRenderer>().sharedMaterial;

        t.GetComponent<MeshFilter>().sharedMesh = body;
        t.GetComponent<MeshRenderer>().sharedMaterials = new[] { mat };
        foreach (var mc in t.GetComponents<MeshCollider>()) mc.sharedMesh = body;
        Transform door = t.Find("Door");
        door.localPosition = hinge;
        door.localRotation = Quaternion.identity;
        door.GetComponent<MeshFilter>().sharedMesh = leaf;
        door.GetComponent<MeshRenderer>().sharedMaterials = new[] { mat };
        var c = door.GetComponent<BoxCollider>();
        c.center = leaf.bounds.center;
        c.size = new Vector3(leaf.bounds.size.x, leaf.bounds.size.y, 0.06f);
        door.GetComponent<GerDoor>().OpenAngle = 100f;
        EditorUtility.SetDirty(door.GetComponent<GerDoor>());
    }
}

static partial class KitModels
{
    struct New
    {
        public string Name, Title, Body; public float X, Z, Yaw;
        public New(string name, float x, float z, float yaw, string title, string body) { Name = name; X = x; Z = z; Yaw = yaw; Title = title; Body = body; }
    }

    static readonly New[] NewPieces =
    {
        new New("SM_AaruulRack", 11.2f, -2.6f, 20f, "Aaruul rack", "Aaruul is dried curd. The pieces lie on this rack in the sun and wind until they are hard, and then keep for a very long time."),
        new New("SM_KhiimoriFlag", 1.9f, 12.2f, 0f, "Khiimori flag", "Khiimori means wind horse. The flag flies by the home for good fortune and high spirits."),
        new New("SM_FuelCanister", -9.4f, 16.4f, 350f, "Fuel canisters", "Petrol for the motorcycle, the van and the generator. The nearest pump can be far away, so families keep some at home."),
        new New("SM_FuelCanister_2", -9.8f, 16.8f, 15f, "Fuel canisters", "Petrol for the motorcycle, the van and the generator. The nearest pump can be far away, so families keep some at home."),
        new New("SM_FuelCanister_3", -9.2f, 17f, 265f, "Fuel canisters", "Petrol for the motorcycle, the van and the generator. The nearest pump can be far away, so families keep some at home."),
        new New("SM_HorseSkull_Rocks", -2.5f, -13.5f, 330f, "Horse skull", "The skull of a good horse is laid on a high place or on stones, with a khadag, a blue silk scarf, to honour it."),
        new New("SM_Bones_Scattered", 21f, -19f, 0f, "Bones", "Bones of an animal, washed clean by rain and wind. They are a common sight on the open steppe."),
        new New("SM_Rock_B", 38f, 22f, 320f, null, null),
        new New("SM_Rock_C", -4f, -18f, 0f, null, null),
        new New("SM_Rock_C_3", -0.8f, -12.4f, 0f, null, null),
        new New("SM_Rock_D", 16f, 38f, 290f, null, null),
    };

    struct Beast
    {
        public string Kind, Home, Clip; public float X, Z, Yaw;
        public Beast(string kind, string home, float x, float z, float yaw, string clip) { Kind = kind; Home = home; X = x; Z = z; Yaw = yaw; Clip = clip; }
    }

    // Away from the sheep and from the places where the story happens. No sheep or lambs of the kit: these can't be sheared.
    static readonly Dictionary<string, (Vector2 centre, float radius)> Homes = new Dictionary<string, (Vector2, float)>
    {
        { "Corral", (new Vector2(-14.1f, -2f), 4.2f) },
        { "Horses", (new Vector2(37f, 9f), 5f) },
        { "Camels", (new Vector2(33f, -10f), 4.5f) },
        { "Goats", (new Vector2(11f, 26f), 4.5f) },
        { "Dogs", (new Vector2(8f, 16f), 2.4f) },
    };

    static readonly Beast[] Herd =
    {
        new Beast("Horse", "Tied", 0f, 0f, 0f, "TiedIdle"),
        new Beast("Horse_Grey", "Horses", 35f, 7f, 60f, "Graze"),
        new Beast("Horse_Black", "Horses", 39f, 11.5f, 160f, "LieDown_Idle"),
        new Beast("Horse_Dun", "Horses", 34.5f, 11.5f, 110f, "LookAround"),
        new Beast("Foal", "Horses", 37f, 8.6f, 40f, "Idle"),
        new Beast("Cow", "Corral", -12f, -3f, 200f, "Graze"),
        new Beast("Cow_Brown", "Corral", -11.4f, 0.2f, 330f, "LieDown_Idle"),
        new Beast("Calf", "Corral", -14f, -0.8f, 90f, "LieDown_Idle"),
        new Beast("Yak", "Corral", -16.4f, -4.2f, 150f, "Idle"),
        new Beast("YakCalf", "Corral", -14.6f, -5.2f, 60f, "Graze"),
        new Beast("Camel", "Camels", 32f, -10f, 315f, "LieDown_Idle"),
        new Beast("CamelCalf", "Camels", 34.6f, -8f, 230f, "Idle"),
        new Beast("Goat", "Goats", 9f, 24.4f, 200f, "Graze"),
        new Beast("Goat", "Goats", 13.6f, 27.6f, 40f, "LookAround"),
        new Beast("GoatKid", "Goats", 10f, 26.6f, 90f, "Idle"),
        new Beast("GoatKid", "Goats", 12.4f, 25f, 300f, "Idle"),
        new Beast("Dog", "Dogs", 7.2f, 15.4f, 80f, "ModelIdle"),
        new Beast("Puppy", "Dogs", 8.8f, 16.8f, 250f, "Idle"),
    };

    static float Ground(float x, float z)
    {
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 p = new Vector3(x, 0f, z) - t.transform.position, size = t.terrainData.size;
            if (p.x >= 0f && p.z >= 0f && p.x <= size.x && p.z <= size.z) return t.SampleHeight(new Vector3(x, 0f, z)) + t.transform.position.y;
        }
        return 0f;
    }

    [MenuItem("Tools/Manzmaa/Living Ger Kit/3. Make Animal Prefabs")]
    static void Prefabs()
    {
        Shader felt = Shader.Find("LivingGer/Felt");
        foreach (string kind in Herd.Select(b => b.Kind).Distinct())
        {
            string path = $"{Kit}/Prefabs/{kind}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) AnimalSetup.MakePrefab(Kit, felt, kind, AnimalSetup.Kinds[kind]);
        }
        Debug.Log("[KitModels] animal prefabs made.");
    }

    [MenuItem("Tools/Manzmaa/Living Ger Kit/4. Add New Pieces To Scene")]
    static void Add()
    {
        var kit = Pieces();
        Transform env = GameObject.Find("Environment").transform;
        foreach (New p in NewPieces)
        {
            Transform old = env.Find(p.Name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform t = Same(env, kit[p.Name], 0);
            Parts(t, kit[p.Name], 0);
            t.SetPositionAndRotation(new Vector3(p.X, Ground(p.X, p.Z), p.Z), Quaternion.Euler(0f, p.Yaw, 0f));
            t.gameObject.layer = LayerMask.NameToLayer("Furniture");
            Bounds b = t.GetComponent<MeshFilter>().sharedMesh.bounds;
            var box = t.gameObject.AddComponent<BoxCollider>();
            box.center = b.center; box.size = b.size;
            if (p.Title == null) { t.gameObject.layer = env.Find("SM_Rock_A").gameObject.layer; continue; }
            var info = t.gameObject.AddComponent<FurnitureInfo>();
            info.title = p.Title; info.body = p.Body;
        }

        var wind = GameObject.Find("LivingGerWind");
        if (wind == null) wind = new GameObject("LivingGerWind");
        wind.transform.SetPositionAndRotation(new Vector3(0f, 4f, 20f), Quaternion.Euler(0f, 70f, 0f));
        if (!wind.TryGetComponent(out LivingGerWind blow)) blow = wind.AddComponent<LivingGerWind>();
        blow.strength = 0.4f;
        Transform Deep(string parent, string end) => env.Find(parent).GetComponentsInChildren<Transform>().First(t => t.name.EndsWith(end));
        blow.flag = Deep("SM_KhiimoriFlag", "_Flag");
        blow.turbineHead = Deep("SM_WindTurbine", "_Head");
        blow.turbineRotor = Deep("SM_WindTurbine", "_Rotor");

        Animals(env);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(env.gameObject.scene);
        Debug.Log($"[KitModels] {NewPieces.Length} new pieces, {Herd.Length} animals and the wind are in the scene.");
    }

    static void Animals(Transform env)
    {
        var group = GameObject.Find("Animals_Felt");
        if (group != null) Object.DestroyImmediate(group);
        group = new GameObject("Animals_Felt");
        var around = new List<AnimalField.Obstacle>();
        foreach (Transform t in env)
        {
            if (t.name == "Argal_Steppe" || t.name.StartsWith("SM_Corral") || !t.TryGetComponent(out Renderer r)) continue;
            Bounds b = r.bounds;
            around.Add(new AnimalField.Obstacle { name = t.name, min = new Vector2(b.min.x, b.min.z), max = new Vector2(b.max.x, b.max.z) });
        }
        foreach (var zone in Object.FindObjectsByType<SheepNoGoZone>(FindObjectsSortMode.None))
        {
            if (!zone.TryGetComponent(out Collider c) && zone.name != "NoGo_Ger_Living") continue;
            Bounds b = c != null ? c.bounds : new Bounds(zone.transform.position, new Vector3(14f, 1f, 14f));
            around.Add(new AnimalField.Obstacle { name = zone.name, min = new Vector2(b.min.x, b.min.z), max = new Vector2(b.max.x, b.max.z) });
        }
        group.AddComponent<AnimalField>().obstacles = around.ToArray();

        Transform post = env.Find("SM_HitchingPost");
        foreach (Beast a in Herd)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Kit}/Prefabs/{a.Kind}.prefab"), group.transform);
            Vector3 at = new Vector3(a.X, 0f, a.Z);
            float yaw = a.Yaw;
            if (a.Home == "Tied") { at = post.TransformPoint(new Vector3(0f, 0f, -1.45f)); yaw = post.eulerAngles.y; }
            go.transform.SetPositionAndRotation(new Vector3(at.x, Ground(at.x, at.z), at.z), Quaternion.Euler(0f, yaw + 180f, 0f));     // the models look along -Z
            var roam = go.GetComponent<AnimalRoam>();
            roam.firstClip = a.Clip;
            roam.roams = Homes.TryGetValue(a.Home, out var h);
            roam.home = roam.roams ? h.centre : new Vector2(at.x, at.z);
            roam.homeRadius = roam.roams ? h.radius : 0f;
            if (roam.bodyRadius > 0.5f)      // the big ones can't be walked through
            {
                var body = go.AddComponent<CapsuleCollider>();
                body.radius = roam.bodyRadius * 0.6f;
                body.height = roam.bodyRadius * 2.4f;
                body.direction = 2;
                body.center = Vector3.up * Mathf.Max(body.radius, roam.bodyRadius * 1.2f);
                var rb = go.AddComponent<Rigidbody>();
                rb.isKinematic = true; rb.useGravity = false;
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(roam);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        }
    }
}
