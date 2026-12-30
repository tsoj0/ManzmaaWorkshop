using System.Collections.Generic;
using System.IO;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Manzmaa > Set Up New Manzmaa: puts the Assets/Manzmaa_Unity model into the scene's Manzmaa, with her
/// moods, her acting (ManzmaaActing) and the speech bubble.
/// Tools > Manzmaa > Build Milk Tea Ending: splits the pot off the stove and makes the tea phase
/// (MilkTeaSequence): argal pieces, basket, match, pot, water, milk, dry tea and salt, and wires it all up.
/// Both can be run again: they replace what they made before. Save the scene afterwards.
/// </summary>
static class MilkTeaBuilder
{
    const string Art = "Assets/Manzmaa/Art/MilkTea";
    const string ModelPrefab = "Assets/Manzmaa_Unity/Manzmaa.prefab";
    const string StoveFbx = "Assets/LivingGerKit/Models/LivingGer_Stove.fbx";
    const string FurnitureFbx = "Assets/LivingGerKit/Models/LivingGer_Interior.fbx";
    const string LayoutFbx = "Assets/LivingGerKit/Models/LivingGer_Camp.fbx";
    const string TuftPrefab = "Assets/Prefabs/WetWoolTuft.prefab";

    // ---- Manzmaa ------------------------------------------------------------------------

    [MenuItem("Tools/Manzmaa/Set Up New Manzmaa")]
    static void SetUpManzmaa()
    {
        var her = Object.FindAnyObjectByType<ManzmaaCharacter>(FindObjectsInactive.Include);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPrefab);
        if (her == null || model == null) { Debug.LogError("Set Up New Manzmaa: no ManzmaaCharacter in the scene, or no " + ModelPrefab); return; }

        var so = new SerializedObject(her);
        so.FindProperty("modelPrefab").objectReferenceValue = model;
        so.FindProperty("headBone").stringValue = "mixamorig:Head";
        so.FindProperty("modelYaw").floatValue = 0f;
        var moods = so.FindProperty("moods");
        moods.arraySize = 3;
        // Turns from her T-pose, as seen from her: X forward, Y to her right, Z tilts to her left.
        Mood(moods.GetArrayElementAtIndex(0), ManzmaaCharacter.Mood.Worried, 0f,
            ("Spine", 6, 0, 0), ("Head", 8, 0, 5), ("LeftArm", -28, 0, 52), ("LeftForeArm", -30, 62, 0), ("RightArm", -28, 0, -52), ("RightForeArm", -30, -62, 0));
        Mood(moods.GetArrayElementAtIndex(1), ManzmaaCharacter.Mood.Hopeful, 1f,
            ("Spine", -2, 0, 0), ("Head", -2, 0, -3), ("LeftArm", -6, 0, 56), ("LeftForeArm", -18, 12, 0), ("RightArm", -6, 0, -56), ("RightForeArm", -18, -12, 0));
        Mood(moods.GetArrayElementAtIndex(2), ManzmaaCharacter.Mood.Happy, 1f,
            ("Spine", -4, 0, 0), ("Head", -4, 0, 4), ("LeftArm", -14, 0, 42), ("LeftForeArm", -26, 6, 6), ("RightArm", -14, 0, -42), ("RightForeArm", -26, -6, -6));
        so.ApplyModifiedPropertiesWithoutUndo();

        if (her.GetComponent<ManzmaaActing>() == null) her.gameObject.AddComponent<ManzmaaActing>();
        BuildBubble();
        EditorSceneManager.MarkSceneDirty(her.gameObject.scene);
        Debug.Log("Set Up New Manzmaa: done. Save the scene.");
    }

    static void Mood(SerializedProperty p, ManzmaaCharacter.Mood mood, float looks, params (string bone, float x, float y, float z)[] turns)
    {
        p.FindPropertyRelative("mood").enumValueIndex = (int)mood;
        p.FindPropertyRelative("poseModel").objectReferenceValue = null;
        p.FindPropertyRelative("animation").objectReferenceValue = null;
        p.FindPropertyRelative("face").stringValue = "";      // ManzmaaActing does the face
        p.FindPropertyRelative("looksAtPlayer").floatValue = looks;
        var pose = p.FindPropertyRelative("pose");
        pose.arraySize = turns.Length;
        for (int i = 0; i < turns.Length; i++)
        {
            pose.GetArrayElementAtIndex(i).FindPropertyRelative("bone").stringValue = "mixamorig:" + turns[i].bone;
            pose.GetArrayElementAtIndex(i).FindPropertyRelative("turn").vector3Value = new Vector3(turns[i].x, turns[i].y, turns[i].z);
        }
    }

    static void BuildBubble()
    {
        foreach (var old in Object.FindObjectsByType<ManzmaaSpeechBubble>(FindObjectsInactive.Include)) Object.DestroyImmediate(old.gameObject);
        Sprite box = BubbleSprite("T_Bubble", false), tip = BubbleSprite("T_BubbleTail", true);

        var root = new GameObject("ManzmaaSpeechBubble", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        root.transform.localScale = Vector3.one * 0.0016f;
        ((RectTransform)root.transform).sizeDelta = new Vector2(600f, 260f);

        var panel = Child(root.transform, "Panel", typeof(Image));
        panel.sizeDelta = new Vector2(600f, 220f);
        var img = panel.GetComponent<Image>();
        img.sprite = box; img.type = Image.Type.Sliced; img.raycastTarget = false; img.pixelsPerUnitMultiplier = 1f;

        var tail = Child(panel, "Tail", typeof(Image));
        tail.pivot = new Vector2(1f, 0.5f);
        tail.sizeDelta = new Vector2(58f, 58f);
        var ti = tail.GetComponent<Image>(); ti.sprite = tip; ti.raycastTarget = false;

        var label = Child(panel, "Text", typeof(TextMeshProUGUI));
        var text = label.GetComponent<TextMeshProUGUI>();
        text.fontSize = 34f;
        text.fontStyle = FontStyles.Bold;
        text.color = new Color(0.12f, 0.06f, 0.03f);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        text.text = "Manzmaa's words";

        var bubble = root.AddComponent<ManzmaaSpeechBubble>();
        var so = new SerializedObject(bubble);
        so.FindProperty("panel").objectReferenceValue = panel;
        so.FindProperty("tail").objectReferenceValue = tail;
        so.FindProperty("text").objectReferenceValue = text;
        so.FindProperty("group").objectReferenceValue = root.GetComponent<CanvasGroup>();
        var posts = new List<Object>();
        foreach (string post in new[] { "GER_Bagana_E", "GER_Bagana_W", "STV_Pipe_1", "STV_Pipe_2" }) { var go = GameObject.Find(post); if (go != null) posts.Add(go.GetComponent<Renderer>()); }
        Refs(so, "posts", posts.ToArray());
        so.ApplyModifiedPropertiesWithoutUndo();
        root.GetComponent<CanvasGroup>().alpha = 0f;
        var her = Object.FindAnyObjectByType<ManzmaaCharacter>(FindObjectsInactive.Include);
        if (her != null) root.transform.SetSiblingIndex(her.transform.GetSiblingIndex() + 1);
    }

    static RectTransform Child(Transform parent, string name, System.Type type)
    {
        var go = new GameObject(name, typeof(RectTransform), type);
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    /// <summary>A cream felt patch with a brown edge: a rounded box, or the tail (pointing left).</summary>
    static Sprite BubbleSprite(string name, bool tail)
    {
        Directory.CreateDirectory(Art);
        string path = Art + "/" + name + ".png";
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color cream = new Color(1f, 0.965f, 0.89f), edge = new Color(0.55f, 0.27f, 0.12f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d;      // pixels inside the shape
                if (!tail)
                {
                    const float r = 44f;
                    float qx = Mathf.Max(Mathf.Abs(x + 0.5f - n / 2f) - (n / 2f - 2f - r), 0f), qy = Mathf.Max(Mathf.Abs(y + 0.5f - n / 2f) - (n / 2f - 2f - r), 0f);
                    d = r - Mathf.Sqrt(qx * qx + qy * qy);
                }
                else
                {
                    // Edges run from the point at the left, a bit low, to the right side.
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f), a = new Vector2(4f, 30f), up = new Vector2(128f, 116f), low = new Vector2(128f, 30f);
                    float d1 = Side(p, a, up), d2 = -Side(p, a, low);
                    d = Mathf.Min(d1, d2);
                }
                Color c = Color.Lerp(edge, cream, Mathf.Clamp01(d - 7f));
                c.a = Mathf.Clamp01(d);
                tex.SetPixel(x, y, c);
            }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spriteBorder = tail ? Vector4.zero : Vector4.one * 52f;
        imp.alphaIsTransparency = true; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Clamp;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static float Side(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 d = (b - a).normalized;
        return d.x * -(p.y - a.y) + d.y * (p.x - a.x);
    }

    // ---- The tea phase --------------------------------------------------------------------

    // Places in the ger's own space (x: its right side, z: towards the door; the floor is at 0.14). The stove stands
    // where Tools/Manzmaa/Living Ger Kit puts it, with its opening to -x, the right side as you come in.
    static readonly Vector3 PotSocket = new Vector3(-0.08f, 0.79f, 0.49f);
    static readonly Vector3 Opening = new Vector3(-0.33f, 0.56f, 0.49f);
    static readonly Vector3 FireBed = new Vector3(-0.09f, 0.46f, 0.49f);
    static readonly Vector3 LidRest = new Vector3(0.25f, 0.15f, -0.13f);
    // On the grate, in the stove's own space (z: towards the fire door).
    static readonly Vector3[] OnGrate = { new Vector3(-0.09f, 0.055f, 0.11f), new Vector3(0.09f, 0.055f, 0.1f), new Vector3(0f, 0.1f, 0.06f) };

    static Vector3 InGer(float x, float y, float z) => GameObject.Find("Ger_Living").transform.TransformPoint(new Vector3(x, y, z));
    static float GerYaw => GameObject.Find("Ger_Living").transform.eulerAngles.y;

    [MenuItem("Tools/Manzmaa/Build Milk Tea Ending")]
    static void Build()
    {
        var stove = GameObject.Find("F_Stove");
        var ending = Object.FindAnyObjectByType<GerEnding>(FindObjectsInactive.Include);
        var phases = Object.FindAnyObjectByType<PhaseManager>(FindObjectsInactive.Include);
        var steppe = GameObject.Find("Argal_Steppe");
        var arag = GameObject.Find("SM_Arag_Basket");
        if (stove == null || ending == null || phases == null || steppe == null || arag == null)
        { Debug.LogError("Build Milk Tea Ending: F_Stove, GerEnding, PhaseManager, Argal_Steppe or SM_Arag_Basket isn't in the open scene."); return; }
        Directory.CreateDirectory(Art);
        AssetDatabase.Refresh();

        foreach (var old in Object.FindObjectsByType<MilkTeaSequence>(FindObjectsInactive.Include)) Object.DestroyImmediate(old.gameObject);
        var root = new GameObject("MilkTeaEnding");
        root.transform.SetSiblingIndex(ending.transform.GetSiblingIndex() + 1);
        var tea = root.AddComponent<MilkTeaSequence>();
        Transform props = Empty(root.transform, "TeaProps", Vector3.zero);
        Transform spots = Empty(root.transform, "Spots", Vector3.zero);

        // The pot on the stool behind the stove, and its place in the hole of the stove.
        KitchenItem pot = Pot(root.transform, out Transform liquid, out float sinks);
        Vector3 potSeat = InGer(PotSocket.x, PotSocket.y, PotSocket.z) + Vector3.down * sinks;
        Transform potSpot = Empty(spots, "PotOnStove", potSeat);
        Transform fireDoor = Empty(spots, "FireDoor", InGer(Opening.x, Opening.y, Opening.z));
        fireDoor.rotation = Quaternion.Euler(0f, GerYaw - 90f, 0f);

        // The lid on top, where it lies when it's off, and the places for the argal on the grate behind the fire door.
        KitchenItem lid = Lid(stove.transform.Find("STV_Lid").gameObject);
        Transform lidRest = Empty(spots, "LidRest", InGer(LidRest.x, LidRest.y, LidRest.z));
        lidRest.rotation = stove.transform.rotation;
        var grate = new Transform[3];
        for (int i = 0; i < grate.Length; i++)
        {
            grate[i] = Empty(spots, "Grate_" + (i + 1), stove.transform.TransformPoint(OnGrate[i]));
            grate[i].rotation = stove.transform.rotation * Quaternion.Euler(i == 2 ? 14f : 4f, 20f + i * 125f, i == 2 ? 6f : -3f);
        }

        // The basket.
        GameObject basket = Object.Instantiate(arag, props);
        basket.name = "ArgalBasket";
        Strip(basket);
        Transform outside = Empty(spots, "BasketOutside", Floor(new Vector3(0f, 1.5f, 3.3f)));
        Transform inside = Empty(spots, "BasketInside", Floor(InGer(-0.92f, 0.8f, 1.1f)));
        basket.transform.position = outside.position;
        Transform light = Empty(spots, "InsideLight", new Vector3(8.21f, 0.98f, 6.92f));

        // Argal: near the ger front, and single pieces cut from the cluster's shape.
        NearClusters(steppe.transform);
        KitchenItem[] pieces = ArgalPieces(Empty(root.transform, "ArgalShapes", Vector3.zero), steppe.transform);

        // Match, dry tea, salt.
        KitchenItem match = Match(props, out Transform tip, out ParticleSystem flame);
        KitchenItem dryTea = Bowl(root.transform, "DryTea", "Dry tea", KitchenItem.Kind.Tea, new Vector3(4.066f, 1.07f, 3.073f), 0.075f, 0.12f,
            Mat("M_TeaJar", "Felt_Env_Wood", new Color(0.55f, 0.16f, 0.1f)), Mat("M_DryTea", "Felt_Env_FeltMaterial_Dung", new Color(0.2f, 0.14f, 0.07f)));
        KitchenItem salt = Bowl(root.transform, "Salt", "Salt", KitchenItem.Kind.Salt, new Vector3(3.945f, 1.07f, 3.206f), 0.06f, 0.06f,
            Mat("M_SaltBowl", "Felt_Env_Wood", new Color(0.2f, 0.42f, 0.62f)), Mat("M_Salt", "Felt_Env_M_Ger_Metal", new Color(1f, 1f, 1f)));
        dryTea.sprinkle = Bits(dryTea.transform, "Leaves", true, 170f, 0.04f, new Vector2(0.01f, 0.022f), new Color(0.13f, 0.09f, 0.04f), new Color(0.36f, 0.3f, 0.13f));
        salt.sprinkle = Bits(salt.transform, "Grains", false, 420f, 0.032f, new Vector2(0.003f, 0.006f), new Color(0.9f, 0.93f, 0.97f), Color.white);
        ParticleSystem floating = Bits(root.transform, "FloatingLeaves", true, 0f, 0f, new Vector2(0.01f, 0.022f), new Color(0.13f, 0.09f, 0.04f), new Color(0.36f, 0.3f, 0.13f));

        // The containers that are already there.
        KitchenItem barrel = Container("F_WaterBarrel", "Water", KitchenItem.Kind.Water, 0.4f, true);
        KitchenItem blue = Container("SM_BlueBarrel", "Water", KitchenItem.Kind.Water, 0.38f, false);
        var can = GameObject.Find("SM_MilkCan");
        can.transform.position = Floor(new Vector3(5.1f, 1.2f, 3.75f));
        KitchenItem milk = Container("SM_MilkCan", "Milk", KitchenItem.Kind.Milk, 0.7f, true);

        // The table: the teapot and two bowls come off the tea set.
        KitchenItem[] set = SplitTeaSet(root.transform, liquid.GetComponent<Renderer>().sharedMaterial, light, out Transform mineTea, out Transform hersTea);
        Transform tableView = Empty(spots, "TableView", new Vector3(8.05f, 0.26f, 5.3f));
        tableView.rotation = Quaternion.Euler(0f, 98f, 0f);
        PlaceHer(ManzmaaCharacter.Spot.Table, new Vector3(9.98f, 0.36f, 4.98f), 282f);

        // Steam comes from the pot, not from the stove's middle.
        var steam = ending.transform.Find("Steam/PotSteam");
        if (steam != null) steam.position = potSeat + Vector3.up * 0.26f;

        // The flames burn on the argal, behind the open door.
        foreach (var ps0 in ending.GetComponentsInChildren<ParticleSystem>(true))
        {
            Quaternion turned = Quaternion.Euler(0f, -90f, 0f);     // they were made for a stove that faced the door
            if (ps0.name == "Flames" || ps0.name == "Glow") ps0.transform.SetPositionAndRotation(InGer(FireBed.x, FireBed.y, FireBed.z), turned);
            if (ps0.name == "Flames") GerEndingBuilder.FlameLook(ps0);
            if (ps0.name == "Glow") { var glow = ps0.main; glow.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.6f); glow.startColor = new Color(1f, 0.5f, 0.15f, 0.3f); }
            if (ps0.name == "ChimneySmoke") ps0.transform.position = InGer(0.28f, 3.4f, 0.49f);
        }

        // The player stands in front of the opening, Manzmaa on the other side of the stove.
        var view = ending.transform.Find("InsideView");
        if (view != null) view.SetPositionAndRotation(new Vector3(5.9f, view.position.y, 4.1f), Quaternion.Euler(0f, 18f, 0f));
        PlaceHer(ManzmaaCharacter.Spot.Inside, Floor(new Vector3(5.5f, 1.2f, 6.85f)), 172f);

        var so = new SerializedObject(tea);
        Ref(so, "basket", basket.transform); Ref(so, "basketOutside", outside); Ref(so, "basketInside", inside); Ref(so, "insideLight", light);
        Ref(so, "argalClusters", steppe.transform); Refs(so, "argalPieces", pieces);
        Ref(so, "fireDoor", fireDoor); Ref(so, "potSpot", potSpot);
        Ref(so, "stoveDoor", stove.transform.Find("STV_Door").GetComponent<GerDoor>());
        Ref(so, "stoveLid", lid); Ref(so, "lidRest", lidRest); Refs(so, "argalPlaces", grate); Ref(so, "floatingLeaves", floating);
        Ref(so, "match", match); Ref(so, "matchTip", tip); Ref(so, "matchFlame", flame);
        Ref(so, "pot", pot); Ref(so, "liquid", liquid);
        Refs(so, "ingredients", new[] { barrel, blue, dryTea, milk, salt });
        Ref(so, "teapot", set[0]); Ref(so, "playerBowl", set[1]); Ref(so, "herBowl", set[2]);
        Ref(so, "playerTea", mineTea); Ref(so, "herTea", hersTea);
        so.FindProperty("bowlHeight").vector2Value = new Vector2(0.022f, 0.052f);
        so.FindProperty("bowlWidth").vector2Value = new Vector2(0.07f, 0.118f);
        so.ApplyModifiedPropertiesWithoutUndo();

        var ps = new SerializedObject(phases);
        var group = ps.FindProperty("teaGroup");
        group.arraySize = 1;
        group.GetArrayElementAtIndex(0).objectReferenceValue = props.gameObject;
        ps.ApplyModifiedPropertiesWithoutUndo();
        var es = new SerializedObject(ending);
        Ref(es, "tableView", tableView);
        es.FindProperty("insideBeforeRestart").floatValue = 7f;
        es.ApplyModifiedPropertiesWithoutUndo();

        props.gameObject.SetActive(false);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("Build Milk Tea Ending: done. Save the scene.");
    }

    static void Ref(SerializedObject so, string field, Object value) => so.FindProperty(field).objectReferenceValue = value;
    static void Refs(SerializedObject so, string field, Object[] values)
    {
        var p = so.FindProperty(field);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    static Transform Empty(Transform parent, string name, Vector3 at)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.position = at;
        return t;
    }

    /// <summary>The floor or ground under a point, not furniture or props.</summary>
    static Vector3 Floor(Vector3 at)
    {
        int mask = ~LayerMask.GetMask("Furniture");
        if (Physics.Raycast(at, Vector3.down, out RaycastHit hit, 5f, mask, QueryTriggerInteraction.Ignore)) at.y = hit.point.y;
        return at;
    }

    static void Strip(GameObject go)
    {
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var c in go.GetComponentsInChildren<FurnitureInfo>(true)) Object.DestroyImmediate(c);
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) { t.gameObject.layer = 0; GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); }
    }

    // ---- Splitting meshes -------------------------------------------------------------------

    static Mesh FbxMesh(string path, string name)
    {
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Mesh m && m.name == name) return m;
        throw new System.Exception($"No mesh {name} in {path}");
    }

    /// <summary>Which connected part each vertex belongs to (vertices at the same place are connected).</summary>
    internal static int[] Parts(Mesh mesh)
    {
        Vector3[] v = mesh.vertices;
        int[] tris = mesh.triangles, parent = new int[v.Length];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        float k = 4000f / Mathf.Max(0.001f, mesh.bounds.size.magnitude);
        var same = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < v.Length; i++)
        {
            var key = Vector3Int.RoundToInt(v[i] * k);
            if (same.TryGetValue(key, out int j)) parent[Root(i)] = Root(j); else same[key] = i;
        }
        for (int i = 0; i < tris.Length; i += 3) { parent[Root(tris[i])] = Root(tris[i + 1]); parent[Root(tris[i + 1])] = Root(tris[i + 2]); }
        for (int i = 0; i < parent.Length; i++) parent[i] = Root(i);
        return parent;
    }

    /// <summary>A mesh asset with only the vertices that <paramref name="keep"/> wants, moved by <paramref name="move"/>.</summary>
    internal static Mesh Cut(Mesh from, System.Func<int, bool> keep, Matrix4x4 move, string asset)
    {
        var map = new int[from.vertexCount];
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<Vector4>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>();
        Vector3[] fv = from.vertices, fn = from.normals; Vector4[] ft = from.tangents; Vector2[] fu = from.uv, fu2 = from.uv2;
        for (int i = 0; i < map.Length; i++)
        {
            map[i] = -1;
            if (!keep(i)) continue;
            map[i] = v.Count;
            v.Add(move.MultiplyPoint3x4(fv[i]));
            n.Add(move.MultiplyVector(fn[i]).normalized);
            if (ft.Length > 0) { Vector3 x = move.MultiplyVector(ft[i]).normalized; t.Add(new Vector4(x.x, x.y, x.z, ft[i].w)); }
            if (fu.Length > 0) uv.Add(fu[i]);
            if (fu2.Length > 0) uv2.Add(fu2[i]);
        }
        var tris = new List<int>();
        int[] f = from.triangles;
        for (int i = 0; i < f.Length; i += 3) if (map[f[i]] >= 0) { tris.Add(map[f[i]]); tris.Add(map[f[i + 1]]); tris.Add(map[f[i + 2]]); }
        return Save(asset, mesh =>
        {
            mesh.SetVertices(v); mesh.SetNormals(n);
            if (t.Count > 0) mesh.SetTangents(t);
            if (uv.Count > 0) mesh.SetUVs(0, uv);
            if (uv2.Count > 0) mesh.SetUVs(1, uv2);
            mesh.SetTriangles(tris, 0);
        });
    }

    /// <summary>Fills a mesh asset, keeping the asset itself when it's already there.</summary>
    static Mesh Save(string asset, System.Action<Mesh> fill)
    {
        string path = asset.EndsWith(".asset") ? asset : Art + "/" + asset + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool made = mesh == null;
        if (made) mesh = new Mesh { name = Path.GetFileNameWithoutExtension(asset) }; else mesh.Clear();
        fill(mesh);
        mesh.RecalculateBounds();
        mesh.UploadMeshData(false);
        if (made) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    internal static Dictionary<int, Bounds> PartBounds(Mesh mesh, int[] part)
    {
        Vector3[] v = mesh.vertices;
        var bounds = new Dictionary<int, Bounds>();
        for (int i = 0; i < v.Length; i++)
        {
            if (!bounds.TryGetValue(part[i], out Bounds b)) b = new Bounds(v[i], Vector3.zero);
            b.Encapsulate(v[i]);
            bounds[part[i]] = b;
        }
        return bounds;
    }

    /// <summary>The kit's open pot, at the ger's size, standing on its bottom. <paramref name="sinks"/>: how far below the stove's top its bottom hangs.</summary>
    static KitchenItem Pot(Transform root, out Transform liquid, out float sinks)
    {
        Mesh model = FbxMesh(StoveFbx, "STV_Pot");
        float scale = GameObject.Find("Ger_Living").transform.lossyScale.x;
        sinks = -model.bounds.min.y * scale;
        var pot = new GameObject("MilkTeaPot", typeof(MeshFilter), typeof(MeshRenderer));
        pot.transform.SetParent(root, false);
        var stool = GameObject.Find("F_Stool_2").GetComponent<Renderer>().bounds;
        pot.transform.position = new Vector3(stool.center.x, stool.max.y, stool.center.z);
        pot.GetComponent<MeshRenderer>().sharedMaterial = GameObject.Find("F_Stove").GetComponent<MeshRenderer>().sharedMaterial;
        Matrix4x4 move = Matrix4x4.TRS(Vector3.up * sinks, Quaternion.Euler(0f, GerYaw, 0f), Vector3.one * scale);
        Mesh potMesh = Cut(model, i => true, move, "MilkTeaPot");
        pot.GetComponent<MeshFilter>().sharedMesh = potMesh;
        Box(pot, potMesh.bounds);

        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "Tea";
        Object.DestroyImmediate(disc.GetComponent<Collider>());
        disc.transform.SetParent(pot.transform, false);
        disc.transform.localPosition = Vector3.up * 0.1f;
        disc.transform.localScale = new Vector3(0.36f, 0.002f, 0.36f);
        string path = Art + "/M_PotLiquid.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
        mat.SetFloat("_Smoothness", 0.6f);
        disc.GetComponent<Renderer>().sharedMaterial = mat;
        disc.SetActive(false);
        liquid = disc.transform;
        Transform rim = Empty(pot.transform, "Spout", Vector3.zero);
        rim.localPosition = Vector3.up * 0.28f;
        KitchenItem item = Item(pot, KitchenItem.Kind.Pot, "Pot", rim, 1f, true);
        item.pourAngle = 45f;
        item.mouthRadius = 0.23f;
        return item;
    }

    /// <summary>The stove's lid, that KitModels put over the hole.</summary>
    static KitchenItem Lid(GameObject go)
    {
        foreach (Transform t in go.transform.Cast()) if (t.name == "GrabInteraction" || t.name == "PullToHand") Object.DestroyImmediate(t.gameObject);
        foreach (var c in go.GetComponents<BoxCollider>()) Object.DestroyImmediate(c);
        Bounds b = go.GetComponent<MeshFilter>().sharedMesh.bounds;
        b.Expand(new Vector3(0f, 0.04f, 0f));
        Box(go, b);
        return Item(go, KitchenItem.Kind.Lid, "Stove lid", null, 1f, true);
    }

    /// <summary>Loose bits for MilkTeaSequence.Sprinkle: tumbling tea leaves, or grains of salt.</summary>
    static ParticleSystem Bits(Transform parent, string name, bool leaves, float perSecond, float spread, Vector2 size, Color dark, Color light)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var bits = go.AddComponent<ParticleSystem>();
        bits.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        bool falls = perSecond > 0f;
        var main = bits.main;
        main.playOnAwake = false; main.loop = true; main.maxParticles = 160;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.3f;
        main.startSpeed = falls ? new ParticleSystem.MinMaxCurve(0.02f, 0.14f) : new ParticleSystem.MinMaxCurve(0f);
        main.gravityModifier = falls ? 1f : 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = new ParticleSystem.MinMaxGradient(dark, light);
        var em = bits.emission; em.rateOverTime = perSecond;
        var shape = bits.shape; shape.enabled = falls; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = Mathf.Max(0.001f, spread);
        if (leaves)
        {
            const float turn = 360f * Mathf.Deg2Rad;
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, turn);
            var spin = bits.rotationOverLifetime;
            spin.enabled = falls; spin.separateAxes = true;
            spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-turn * 1.5f, turn * 1.5f);
        }
        if (!falls)     // they sink at the end
        {
            var shrink = bits.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f)));
        }
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = leaves ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard;
        if (leaves) { r.mesh = LeafMesh(); r.alignment = ParticleSystemRenderSpace.World; }
        r.sharedMaterial = BitsMaterial();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return bits;
    }

    /// <summary>A bit of a dried leaf: long, pointed and folded along the middle. 1 m long: the particles scale it.</summary>
    static Mesh LeafMesh() => Save("TeaLeaf", mesh =>
    {
        mesh.SetVertices(new List<Vector3> { new Vector3(0f, -0.5f, 0f), new Vector3(0.22f, 0.02f, 0.12f), new Vector3(0f, 0.5f, 0.05f), new Vector3(-0.2f, -0.05f, 0.14f) });
        mesh.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0);
        mesh.RecalculateNormals();
    });

    static Material BitsMaterial()
    {
        string path = Art + "/M_TeaBits.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(mat, path); }
        mat.SetFloat("_Surface", 0f);
        mat.SetFloat("_Cull", 0f);      // a leaf has two sides
        mat.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>The flask (Manzmaa's teapot) and the two bowls nearest the player and Manzmaa, each on its own.</summary>
    static KitchenItem[] SplitTeaSet(Transform root, Material tea, Transform light, out Transform mineTea, out Transform hersTea)
    {
        var set = GameObject.Find("F_TeaSet");
        Mesh whole = FbxMesh(FurnitureFbx, "F_TeaSet");
        int[] part = Parts(whole);
        Matrix4x4 world = set.transform.localToWorldMatrix;
        // The flask, the three bowls and the plate each are many small parts: everything over the same spot is one thing.
        // The flat discs in the bowls are tea: ours is poured.
        var box = PartBounds(whole, part);
        var things = new List<Bounds>();
        foreach (Bounds b in box.Values) if (b.size.x > 0.08f && b.size.z > 0.08f && b.size.y > 0.02f && !things.Exists(o => Over(o, b.center))) things.Add(b);
        bool Over(Bounds o, Vector3 p) => new Vector2(p.x - o.center.x, p.z - o.center.z).magnitude < o.extents.x + 0.012f;
        int Thing(int i) => things.FindIndex(o => Over(o, box[part[i]].center));
        bool Disc(int i) => box[part[i]].size.y < 0.001f;
        int Nearest(Vector3 at, System.Predicate<Bounds> which)
        {
            int best = -1; float far = float.MaxValue;
            for (int i = 0; i < things.Count; i++) { float d = (world.MultiplyPoint3x4(things[i].center) - at).sqrMagnitude; if (which(things[i]) && d < far) { far = d; best = i; } }
            return best;
        }
        bool Small(Bounds b) => b.size.x < 0.11f && b.size.y < 0.06f;
        var names = new[] { "Teapot", "BowlPlayer", "BowlManzmaa" };
        var ids = new[] { Nearest(Vector3.zero, b => b.size.y > 0.2f), Nearest(new Vector3(8.998f, 0.78f, 5.114f), Small), 0 };
        ids[2] = Nearest(new Vector3(9.258f, 0.78f, 5.18f), b => Small(b) && b != things[ids[1]]);
        var bases = new Vector3[3];
        for (int k = 0; k < 3; k++) { Bounds b = things[ids[k]]; bases[k] = world.MultiplyPoint3x4(new Vector3(b.center.x, 0f, b.center.z)); }
        set.GetComponent<MeshFilter>().sharedMesh = Cut(whole, i => System.Array.IndexOf(ids, Thing(i)) < 0 && !Disc(i), Matrix4x4.identity, "F_TeaSet_Rest");
        // Too small for the lightmap: the insides of the bowls came out black.
        set.GetComponent<MeshRenderer>().receiveGI = ReceiveGI.LightProbes;
        EditorUtility.SetDirty(set.GetComponent<MeshFilter>());

        var items = new KitchenItem[3];
        var discs = new Transform[3];
        for (int k = 0; k < 3; k++)
        {
            var go = new GameObject(names[k], typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.transform.position = bases[k];
            Mesh mesh = Cut(whole, i => Thing(i) == ids[k] && !Disc(i), Matrix4x4.Translate(-bases[k]) * world, names[k]);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = set.GetComponent<MeshRenderer>().sharedMaterial;
            Box(go, mesh.bounds);
            Transform spout = Empty(go.transform, "Spout", Vector3.zero);
            spout.localPosition = Vector3.up * mesh.bounds.max.y;
            if (k > 0)
            {
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = "Tea";
                Object.DestroyImmediate(disc.GetComponent<Collider>());
                disc.transform.SetParent(go.transform, false);
                disc.transform.localScale = new Vector3(0.11f, 0.001f, 0.11f);
                disc.GetComponent<Renderer>().sharedMaterial = tea;
                disc.SetActive(false);
                discs[k] = disc.transform;
            }
            items[k] = Item(go, k == 0 ? KitchenItem.Kind.Teapot : KitchenItem.Kind.Bowl, k == 0 ? "Teapot" : k == 1 ? "Your bowl" : "", spout, 1f, true);
            items[k].mouthRadius = k == 0 ? 0.03f : 0.08f;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) r.probeAnchor = light;
        }
        mineTea = discs[1]; hersTea = discs[2];
        return items;
    }

    /// <summary>One more place for Manzmaa under ManzmaaSpots.</summary>
    static void PlaceHer(ManzmaaCharacter.Spot spot, Vector3 at, float yaw)
    {
        var parent = GameObject.Find("ManzmaaSpots").transform;
        Transform t = parent.Find(spot.ToString());
        if (t == null) { t = new GameObject(spot.ToString()).transform; t.SetParent(parent, false); }
        t.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        Set(Object.FindAnyObjectByType<ManzmaaCharacter>(FindObjectsInactive.Include), so =>
        {
            var list = so.FindProperty("spots");
            int found = -1;
            for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).FindPropertyRelative("spot").enumValueIndex == (int)spot) found = i;
            if (found < 0) { found = list.arraySize; list.arraySize++; }
            list.GetArrayElementAtIndex(found).FindPropertyRelative("spot").enumValueIndex = (int)spot;
            list.GetArrayElementAtIndex(found).FindPropertyRelative("at").objectReferenceValue = t;
        });
    }

    // ---- Argal ----------------------------------------------------------------------------------

    static void NearClusters(Transform steppe)
    {
        for (int i = steppe.childCount - 1; i >= 0; i--) if (steppe.GetChild(i).name.StartsWith("SM_Argal_Cakes_Near")) Object.DestroyImmediate(steppe.GetChild(i).gameObject);
        var source = GameObject.Find("SM_Argal_Cakes_2");
        var at = new[] { new Vector3(-0.7f, 0f, 1.1f), new Vector3(-2.9f, 0f, 1.7f), new Vector3(0.9f, 0f, 0.4f), new Vector3(-2.6f, 0f, -0.9f) };
        for (int i = 0; i < at.Length; i++)
        {
            var go = Object.Instantiate(source, steppe);
            go.name = "SM_Argal_Cakes_Near_" + (i + 1);
            go.transform.SetPositionAndRotation(Floor(at[i] + Vector3.up * 3f), Quaternion.Euler(0f, 71f * i, 0f));
            go.transform.localScale = Vector3.one * 0.85f;
        }
    }

    static KitchenItem[] ArgalPieces(Transform parent, Transform steppe)
    {
        Mesh cluster = FbxMesh(LayoutFbx, "SM_Argal_Cakes");
        int[] part = Parts(cluster);
        var bounds = PartBounds(cluster, part);
        Material mat = GameObject.Find("SM_Argal_Cakes_2").GetComponent<Renderer>().sharedMaterial;
        var items = new List<KitchenItem>();
        foreach (var p in bounds)
        {
            string name = "ArgalPiece_" + (items.Count + 1);
            Vector3 pivot = p.Value.center;
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot;
            Mesh mesh = Cut(cluster, i => part[i] == p.Key, Matrix4x4.Translate(-pivot), name);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Bounds b = mesh.bounds;
            b.Expand(0.04f);
            Box(go, b);
            items.Add(Item(go, KitchenItem.Kind.Argal, "", null, 1f, true));
            go.SetActive(false);
        }
        return items.ToArray();
    }

    // ---- Small things ------------------------------------------------------------------------------

    static KitchenItem Match(Transform parent, out Transform tip, out ParticleSystem flame)
    {
        var go = new GameObject("Match");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(InGer(-0.39f, 0.458f, 1.14f), Quaternion.Euler(90f, 20f, 0f));
        Material wood = Mat("M_MatchWood", "Felt_Env_Wood", new Color(0.86f, 0.68f, 0.42f)), red = Mat("M_MatchHead", "Felt_Env_Wood", new Color(0.7f, 0.1f, 0.06f));
        Primitive(PrimitiveType.Cylinder, go.transform, "Stick", Vector3.zero, new Vector3(0.014f, 0.13f, 0.014f), wood);
        Primitive(PrimitiveType.Sphere, go.transform, "Head", new Vector3(0f, 0.135f, 0f), new Vector3(0.024f, 0.034f, 0.024f), red);
        tip = Empty(go.transform, "Tip", Vector3.zero);
        tip.localPosition = new Vector3(0f, 0.15f, 0f);
        Box(go, new Bounds(new Vector3(0f, 0.01f, 0f), new Vector3(0.07f, 0.32f, 0.07f)));

        flame = new GameObject("Flame").AddComponent<ParticleSystem>();
        flame.transform.SetParent(tip, false);
        flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = flame.main;
        main.playOnAwake = true; main.loop = true; main.maxParticles = 12; main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.35f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.055f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.8f, 0.35f), new Color(1f, 0.45f, 0.12f));
        var em = flame.emission; em.rateOverTime = 28f;
        var shape = flame.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.006f;
        var vel = flame.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); vel.y = new ParticleSystem.MinMaxCurve(0.1f, 0.2f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var size = flame.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f));
        var r = flame.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Manzmaa/Art/Weather/M_Fire.mat");
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return Item(go, KitchenItem.Kind.Match, "Match", null, 1f, true);
    }

    static KitchenItem Bowl(Transform parent, string name, string label, KitchenItem.Kind kind, Vector3 at, float radius, float height, Material outer, Material content)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        // Outside up, over the rim, and down inside.
        go.GetComponent<MeshFilter>().sharedMesh = Lathe(name + "_Bowl", new[]
        {
            new Vector2(0f, 0f), new Vector2(radius * 0.6f, 0f), new Vector2(radius * 0.92f, height * 0.35f), new Vector2(radius, height),
            new Vector2(radius * 0.9f, height), new Vector2(radius * 0.8f, height * 0.5f), new Vector2(0f, height * 0.4f)
        });
        go.GetComponent<MeshRenderer>().sharedMaterial = outer;
        var heap = new GameObject("Content", typeof(MeshFilter), typeof(MeshRenderer));
        heap.transform.SetParent(go.transform, false);
        heap.GetComponent<MeshFilter>().sharedMesh = Lathe(name + "_Heap", new[]
        {
            new Vector2(radius * 0.9f, height * 0.8f), new Vector2(radius * 0.55f, height * 0.8f + radius * 0.25f), new Vector2(radius * 0.2f, height * 0.8f + radius * 0.38f), new Vector2(0f, height * 0.8f + radius * 0.4f)
        });
        heap.GetComponent<MeshRenderer>().sharedMaterial = content;
        Box(go, new Bounds(new Vector3(0f, height * 0.6f, 0f), new Vector3(radius * 2.3f, height * 1.4f, radius * 2.3f)));
        Transform spout = Empty(go.transform, "Spout", Vector3.zero);
        spout.localPosition = Vector3.up * height;
        return Item(go, kind, label, spout, 1f, true);
    }

    /// <summary>A round shape from a profile (x = radius, y = height), from the outside bottom on.</summary>
    static Mesh Lathe(string asset, Vector2[] profile, Vector2? colour = null)
    {
        const int around = 20;
        return Save(asset, mesh =>
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            float along = 0f;
            for (int j = 0; j < profile.Length; j++)
            {
                if (j > 0) along += Vector2.Distance(profile[j], profile[j - 1]);
                for (int i = 0; i <= around; i++)
                {
                    float a = i / (float)around * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(a) * profile[j].x, profile[j].y, Mathf.Sin(a) * profile[j].x));
                    uv.Add(colour ?? new Vector2(i / (float)around, along * 2f));
                }
            }
            for (int j = 0; j < profile.Length - 1; j++)
                for (int i = 0; i < around; i++)
                {
                    int p = j * (around + 1) + i, q = p + around + 1;
                    tris.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 });
                }
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents();
        });
    }

    /// <summary>A copy of one of the camp's felt materials in another colour.</summary>
    static Material Mat(string name, string like, Color colour)
    {
        string path = Art + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Material source = null;
            foreach (string guid in AssetDatabase.FindAssets(like + " t:Material"))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m != null && m.name == like) source = m;
            }
            mat = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", colour);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void Primitive(PrimitiveType type, Transform parent, string name, Vector3 at, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    // ---- Making things grabbable ---------------------------------------------------------------------

    /// <summary>A barrel or can that's already in the scene. <paramref name="far"/>: can be pulled to the hand from a distance.</summary>
    static KitchenItem Container(string name, string label, KitchenItem.Kind kind, float carryScale, bool far)
    {
        var go = GameObject.Find(name);
        GameObjectUtility.SetStaticEditorFlags(go, 0);
        foreach (Transform t in go.transform.Cast()) if (t.name == "Spout" || t.name == "GrabInteraction" || t.name == "PullToHand") Object.DestroyImmediate(t.gameObject);
        foreach (var c in go.GetComponents<MeshCollider>()) Object.DestroyImmediate(c);     // grabbing needs a simple shape
        foreach (var c in go.GetComponents<BoxCollider>()) if (!c.isTrigger) Object.DestroyImmediate(c);
        Bounds b = go.GetComponent<MeshFilter>().sharedMesh.bounds;
        Box(go, b);
        Transform spout = Empty(go.transform, "Spout", go.transform.position);
        // The mesh's own up can be another axis: measure in the world.
        Bounds w = go.GetComponent<Renderer>().bounds;
        spout.SetPositionAndRotation(new Vector3(w.center.x, w.max.y, w.center.z), Quaternion.identity);
        return Item(go, kind, label, spout, carryScale, far);
    }

    static List<Transform> Cast(this Transform t) { var l = new List<Transform>(); foreach (Transform c in t) l.Add(c); return l; }

    static void Box(GameObject go, Bounds b)
    {
        var box = go.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = b.size;
    }

    static KitchenItem Item(GameObject go, KitchenItem.Kind kind, string label, Transform spout, float carryScale, bool far)
    {
        foreach (var old in go.GetComponents<KitchenItem>()) Object.DestroyImmediate(old);
        foreach (var old in go.GetComponents<Grabbable>()) Object.DestroyImmediate(old);
        if (!go.TryGetComponent(out Rigidbody rb)) rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true; rb.useGravity = false;

        var grabbable = go.AddComponent<Grabbable>();
        Set(grabbable, so =>
        {
            Ref(so, "_targetTransform", go.transform); Ref(so, "_rigidbody", rb);
            so.FindProperty("_kinematicWhileSelected").boolValue = true;
            so.FindProperty("_throwWhenUnselected").boolValue = false;
        });
        // The same grab parts, with the same settings, as the wool tufts.
        var tuft = AssetDatabase.LoadAssetAtPath<GameObject>(TuftPrefab);
        CopyPart(tuft, "GrabInteraction", go, grabbable, rb);
        if (far) CopyPart(tuft, "PullToHand", go, grabbable, rb);

        var item = go.AddComponent<KitchenItem>();
        item.kind = kind; item.label = label; item.spout = spout; item.carryScale = carryScale;
        Set(item, so => Ref(so, "grabbable", grabbable));
        return item;
    }

    static void CopyPart(GameObject tuft, string part, GameObject to, Grabbable grabbable, Rigidbody rb)
    {
        var go = Object.Instantiate(tuft.transform.Find(part).gameObject, to.transform);
        go.name = part;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        var provider = go.GetComponent<MoveTowardsTargetProvider>();
        foreach (MonoBehaviour b in go.GetComponents<MonoBehaviour>())
        {
            if (!(b is IInteractable)) continue;
            Set(b, so =>
            {
                Ref(so, "_pointableElement", grabbable);
                Ref(so, "_rigidbody", rb);
                if (provider != null && so.FindProperty("_movementProvider") != null) Ref(so, "_movementProvider", provider);
            });
        }
    }

    static void Set(Object target, System.Action<SerializedObject> edit)
    {
        var so = new SerializedObject(target);
        edit(so);
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
