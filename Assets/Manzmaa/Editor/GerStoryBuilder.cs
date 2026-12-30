using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools/Manzmaa/Build Ger Story (safe to re-run): the building of the ger as part of the story. Run it after a new
/// Living Ger Kit was copied in, and after Build Ger Ending or Build Milk Tea Ending. Bake the light afterwards.
///   - gives the ger in the scene the kit's newest pieces and places (KitModels)
///   - takes everything that the building moves out of static batching, because batched pieces can't move
///   - writes the kit's plan again with this scene's names (F_Stove for STV_Body, ...) and puts GerBuild on Ger_Living/Building
///   - lets the ger, its cloths and its ropes fly out of the shipping container, whose doors open for it. The furniture
///     has the kit's own animation, in the ger
///   - stores the camp in the container until the ger is ready (GerCamp); what is made of wood and the animals stay
///   - makes the GerStory object, and puts the player and Manzmaa outside, in front of the door
/// The kit's own Tools/Living Ger/Build Ger isn't for this scene: it makes a second ger and a second camp.
/// </summary>
static class GerStoryBuilder
{
    const string Kit = "Assets/LivingGerKit/Building/";
    const string Art = "Assets/Manzmaa/Art/GerStory";
    // In the ger's own space (the door is at +z). Everything comes from the container, far behind on the player's left, so
    // Manzmaa stands on the right.
    static readonly Vector3 Player = new Vector3(1f, 0f, 7f), Her = new Vector3(-0.1f, 0f, 5.9f);

    static readonly Dictionary<string, string> Renamed = new Dictionary<string, string> { { "STV_Body", "F_Stove" }, { "STV_FuelBox", "F_FuelBox" } };

    [MenuItem("Tools/Manzmaa/Build Ger Story")]
    static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("Build Ger Story: leave Play mode first."); return; }
        var living = GameObject.Find("Ger_Living");
        var cover = living != null ? living.GetComponent<GerCoverState>() : null;
        var arrival = Object.FindAnyObjectByType<ArrivalSequence>(FindObjectsInactive.Include);
        if (cover == null || arrival == null) { Debug.LogError("Build Ger Story: Ger_Living with its GerCoverState, or the ArrivalSequence, isn't in the open scene."); return; }
        Transform ger = living.transform;

        int renewed = KitModels.UpdateGer(ger);
        Transform container = Container(out GerDoor[] leaves);
        TextAsset plan = Plan(ger, container, out int tracks, out List<string> left);
        Building(ger, plan);
        Set(cover, so => so.FindProperty("lightOnly").boolValue = true);

        // Where people stand.
        Vector3 player = Ground(ger.TransformPoint(Player)), her = Ground(ger.TransformPoint(Her));
        float toGer = Yaw(ger.position - player), look = Mathf.LerpAngle(toGer, Yaw(container.position - player), 0.2f);   // the container is just in view
        GameObject.Find("PlayerStart_LivingGer").transform.SetPositionAndRotation(player, Quaternion.Euler(0f, look, 0f));
        // The headset's rig starts there as well: from inside the ger's walls it can end up on the roof before PlayerSpawn moves it.
        var rig = Object.FindAnyObjectByType<OVRCameraRig>();
        if (rig != null) rig.transform.SetPositionAndRotation(player, Quaternion.Euler(0f, look, 0f));
        GameObject.Find("GerEnding").transform.Find("CoverView").SetPositionAndRotation(player, Quaternion.Euler(0f, look, 0f));
        Transform spots = GameObject.Find("ManzmaaSpots").transform;
        foreach (string spot in new[] { "Arrival", "Door" }) spots.Find(spot).SetPositionAndRotation(her, Quaternion.Euler(0f, Yaw(player - her), 0f));
        GameObject.Find("Manzmaa").transform.SetPositionAndRotation(her, Quaternion.Euler(0f, Yaw(player - her), 0f));

        // The story.
        var root = GameObject.Find("GerStory");
        if (root == null) root = new GameObject("GerStory");
        var story = root.TryGetComponent(out GerStory s) ? s : root.AddComponent<GerStory>();
        Transform watch = Child(root.transform, "WatchPoint");
        watch.position = ger.position + Vector3.up * 1.7f;
        Transform door = Child(root.transform, "Doorway");
        Transform threshold = ger.Find("LivingGer_Ger/GER_Door_Threshold");
        door.SetPositionAndRotation(threshold.position, threshold.rotation);
        door.localScale = ger.lossyScale;
        door.gameObject.layer = ger.Find("LivingGer_Ger/GER_Liner").gameObject.layer;
        var block = door.TryGetComponent(out BoxCollider b) ? b : door.gameObject.AddComponent<BoxCollider>();
        block.center = new Vector3(0f, 0.8f, 0f);
        block.size = new Vector3(1.4f, 1.8f, 0.2f);
        block.enabled = false;
        Transform shearing = Child(root.transform, "PlayerStart_Shearing"), beating = Child(root.transform, "PlayerStart_Beating");
        shearing.SetPositionAndRotation(player, Quaternion.Euler(0f, Yaw(spots.Find("Sheep").position - player), 0f));
        Vector3 bench = Ground(new Vector3(-2.6f, 0f, 7.9f));
        beating.SetPositionAndRotation(bench, Quaternion.Euler(0f, Yaw(new Vector3(-4.2f, 0f, 10.6f) - bench), 0f));

        // The camp.
        List<Transform> indoors = Indoors(ger), outdoors = Outdoors(container, indoors);
        var camp = root.TryGetComponent(out GerCamp gc) ? gc : root.AddComponent<GerCamp>();
        Transform inside = Child(root.transform, "ContainerInside"), mouth = Child(root.transform, "ContainerMouth");
        inside.position = container.TransformPoint(ContainerInside);
        mouth.position = container.TransformPoint(ContainerMouth);
        Set(camp, so =>
        {
            List(so, "outdoors", outdoors); List(so, "indoors", indoors); List(so, "containerDoors", leaves);
            so.FindProperty("inside").objectReferenceValue = inside;
            so.FindProperty("mouth").objectReferenceValue = mouth;
        });
        Set(story, so =>
        {
            so.FindProperty("build").objectReferenceValue = ger.Find("Building").GetComponent<GerBuild>();
            so.FindProperty("cover").objectReferenceValue = cover;
            so.FindProperty("doorway").objectReferenceValue = block;
            so.FindProperty("watchPoint").objectReferenceValue = watch;
            so.FindProperty("camp").objectReferenceValue = camp;
            List(so, "doors", new[] { "GER_Door_Leaf_E", "GER_Door_Leaf_W" }.Select(n => ger.Find("LivingGer_Ger/" + n).GetComponent<GerDoor>()));
        });
        Set(Object.FindAnyObjectByType<PlayerSpawn>(FindObjectsInactive.Include), so =>
        {
            so.FindProperty("whenShearing").objectReferenceValue = shearing;
            so.FindProperty("whenBeating").objectReferenceValue = beating;
        });

        EditorSceneManager.MarkSceneDirty(living.scene);
        Debug.Log($"[GerStoryBuilder] {renewed} ger pieces, {tracks} parts in the building. Not in this scene: {string.Join(", ", left)}. "
                + $"In the container: {outdoors.Count} things of the camp. In the ger with the furniture: {string.Join(", ", indoors.Select(r => r.name))}. Player {player}, Manzmaa {her}.");
    }

    // ---- The plan --------------------------------------------------------------------------

    // The kit's plan, field by field, so that it can be written again (GerBuild reads it).
    [System.Serializable] class Step { public string name, mongolian; public float start, end; }
    [System.Serializable]
    class Cloth
    {
        public string name; public int kind; public float[] numbers, line; public float coilLength, coilInner, coilGap; public int coilTurns;
        public float[] origin; public float first, last; public int at, points, triangles;
    }
    [System.Serializable]
    class Track
    {
        public string part; public int cloth; public float start, carry, wait, roll; public float[] pile, turn, pivot, over; public float lift;
        public bool appear; public float[] home; public float angle; public float[] way, centre;
    }
    [System.Serializable] class PlanFile { public float length; public Step[] steps; public Cloth[] cloths; public Track[] tracks; }

    /// <summary>The way from the container is long: this much more time (s) for every part, per step.</summary>
    const float Longer = 1.2f;
    const float FirstWait = 0.5f;      // before the first part comes
    const float DoorsFirst = 0.9f;     // the ger's doors open before the first piece of furniture appears

    // In the container's own space: its doors are at +z.
    static readonly Vector3 ContainerInside = new Vector3(0f, 1.1f, 1.4f), ContainerMouth = new Vector3(0f, 1.4f, 4.4f);

    static Vector3 Plan3(Vector3 v) => new Vector3(-v.x, -v.z, v.y);          // Unity's axes to the plan's (z up)
    static Vector3 V(float[] f) => new Vector3(f[0], f[1], f[2]);
    static float[] F(Vector3 v) => new[] { v.x, v.y, v.z };

    /// <summary>The kit's plan with this scene's names, without the parts that aren't here (the story has its own pot and
    /// tea pot), and with every part of the ger coming out of the container instead of from a pile beside it.
    /// The furniture's own animation stays as the kit has it.</summary>
    static TextAsset Plan(Transform ger, Transform container, out int tracks, out List<string> left)
    {
        var here = new Dictionary<string, Transform>();
        foreach (Transform t in ger.GetComponentsInChildren<Transform>(true)) here[t.name] = t;
        var plan = JsonUtility.FromJson<PlanFile>(File.ReadAllText(Kit + "GerBuild_Plan.json"));
        int furniture = plan.steps.Length - 1;
        left = new List<string>();
        Vector3 inside = Plan3(ger.InverseTransformPoint(container.TransformPoint(ContainerInside)));
        Vector3 mouth = Plan3(ger.InverseTransformPoint(container.TransformPoint(ContainerMouth)));

        var starts = plan.steps.Select(st => st.start).ToArray();
        var kept = new List<Track>();
        foreach (Track t in plan.tracks)
        {
            if (Renamed.TryGetValue(t.part, out string mine)) t.part = mine;
            if (!here.TryGetValue(t.part, out Transform part)) { left.Add(t.part); continue; }
            int step = System.Array.FindLastIndex(starts, x => t.start >= x - 0.001f);
            if (step == furniture)
            {
                t.start += step * Longer + DoorsFirst;
                kept.Add(t);
                // The pot's lid lies on the floor here, the kit has no turn for it: it comes with the grate.
                if (t.part == "STV_Grate" && here.ContainsKey("STV_PotLid"))
                {
                    var lid = JsonUtility.FromJson<Track>(JsonUtility.ToJson(t));
                    lid.part = "STV_PotLid";
                    kept.Add(lid);
                }
                continue;
            }
            t.appear = false;
            t.lift = 0f;
            kept.Add(t);
            t.start += step * Longer + (step == 0 ? FirstWait : 0f);
            if (t.carry <= 0f) continue;                    // the ties round the wall: they are tied where they are
            t.carry += Longer - (step == 0 ? FirstWait : 0f);
            Vector3 centre = t.cloth >= 0 ? V(t.pivot) : Centre(ger, part), end = centre + V(t.over);
            Vector2 away = new Vector2(centre.x, centre.y), from = new Vector2(mouth.x, mouth.y).normalized;
            bool farSide = Vector2.Dot(away, from) < 0.5f;
            Vector3 a = Vector3.Lerp(mouth, end, 0.3f), b = Vector3.Lerp(mouth, end, 0.7f);
            a.z = 3.6f; b.z = Mathf.Max(3.4f, end.z) + 1.9f;
            Way(t, centre, inside, mouth, a, b, end + new Vector3(0f, 0f, farSide ? 2.2f : 1f));
        }

        for (int i = 0; i < plan.steps.Length; i++)
        {
            plan.steps[i].start += i * Longer;
            plan.steps[i].end += i < furniture ? (i + 1) * Longer : i * Longer + DoorsFirst;
        }
        plan.length = plan.steps[furniture].end;
        plan.tracks = kept.ToArray();
        tracks = kept.Count;

        if (!AssetDatabase.IsValidFolder(Art)) AssetDatabase.CreateFolder(Path.GetDirectoryName(Art).Replace('\\', '/'), Path.GetFileName(Art));
        string path = Art + "/GerBuild_Plan_Workshop.json";
        File.WriteAllText(path, JsonUtility.ToJson(plan));
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var moving = new HashSet<string>(kept.Select(k => k.part));
        foreach (Transform t in ger.GetComponentsInChildren<Transform>(true))
        {
            if (!moving.Contains(t.name)) continue;
            foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>(true))
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, GameObjectUtility.GetStaticEditorFlags(r.gameObject) & ~StaticEditorFlags.BatchingStatic);
        }
        return AssetDatabase.LoadAssetAtPath<TextAsset>(path);
    }

    static void Building(Transform ger, TextAsset plan)
    {
        Transform t = Child(ger, "Building");
        var build = t.TryGetComponent(out GerBuild g) ? g : t.gameObject.AddComponent<GerBuild>();
        build.ger = ger;
        build.plan = plan;
        build.shapes = AssetDatabase.LoadAssetAtPath<TextAsset>(Kit + "GerBuild_Shapes.bytes");
        build.playOnStart = build.showPiles = build.stepByStep = build.controllerButtons = false;
        EditorUtility.SetDirty(build);
    }

    // ---- Helpers ----------------------------------------------------------------------------

    static void Way(Track t, Vector3 centre, params Vector3[] points)
    {
        t.centre = F(centre);
        t.way = points.SelectMany(F).ToArray();
    }

    /// <summary>The box round a part, in ger space (Unity's axes).</summary>
    static Bounds Box(Transform ger, Transform part)
    {
        Bounds box = default;
        bool any = false;
        foreach (MeshRenderer r in part.GetComponentsInChildren<MeshRenderer>())
        {
            Bounds b = r.localBounds;
            for (int c = 0; c < 8; c++)
            {
                Vector3 p = ger.InverseTransformPoint(r.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1))));
                if (any) box.Encapsulate(p); else { box = new Bounds(p, Vector3.zero); any = true; }
            }
        }
        return box;
    }

    static Vector3 Centre(Transform ger, Transform part) => Plan3(Box(ger, part).center);

    // ---- The container and the camp ------------------------------------------------------------

    /// <summary>The kit's container is one piece with its doors shut: here its two doors become pieces of their own that swing.</summary>
    static Transform Container(out GerDoor[] leaves)
    {
        Transform t = GameObject.Find("Environment").transform.Find("SM_ShippingContainer");
        var filter = t.GetComponent<MeshFilter>();
        Mesh whole = KitModels.Pieces()["SM_ShippingContainer"].GetComponent<MeshFilter>().sharedMesh;
        if (!AssetDatabase.IsValidFolder(Art)) AssetDatabase.CreateFolder(Path.GetDirectoryName(Art).Replace('\\', '/'), Path.GetFileName(Art));
        int[] part = MilkTeaBuilder.Parts(whole);
        var box = MilkTeaBuilder.PartBounds(whole, part);
        // The seal round both doors is one piece: it stays on the frame.
        int Leaf(int i) { Bounds b = box[part[i]]; return b.min.z < 3.005f || b.size.x > 1.5f ? 0 : b.center.x > 0f ? 1 : -1; }
        filter.sharedMesh = MilkTeaBuilder.Cut(whole, i => Leaf(i) == 0, Matrix4x4.identity, Art + "/Container_Body.asset");
        InsideToo(filter.sharedMesh);
        leaves = new GerDoor[2];
        for (int k = 0; k < 2; k++)
        {
            int side = k == 0 ? 1 : -1;
            Vector3 hinge = new Vector3(1.17f * side, 0f, 3.04f);
            Transform leaf = Child(t, side > 0 ? "Container_Door_R" : "Container_Door_L");
            leaf.localPosition = hinge;
            leaf.localRotation = Quaternion.identity;
            var mf = leaf.TryGetComponent(out MeshFilter f) ? f : leaf.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = MilkTeaBuilder.Cut(whole, i => Leaf(i) == side, Matrix4x4.Translate(-hinge), Art + $"/Container_Door_{(side > 0 ? "R" : "L")}.asset");
            InsideToo(mf.sharedMesh);
            var r = leaf.TryGetComponent(out MeshRenderer m) ? m : leaf.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterials = t.GetComponent<MeshRenderer>().sharedMaterials;
            leaves[k] = leaf.TryGetComponent(out GerDoor d) ? d : leaf.gameObject.AddComponent<GerDoor>();
            leaves[k].OpenAngle = 125f * side;
            EditorUtility.SetDirty(leaves[k]);
        }
        EditorUtility.SetDirty(filter);
        return t;
    }

    /// <summary>The sheets of the container only have an outside, so an open one would be see-through: every triangle also the other way round.</summary>
    static void InsideToo(Mesh mesh)
    {
        int n = mesh.vertexCount;
        int[] t = mesh.triangles;
        var tris = new List<int>(t);
        for (int i = 0; i < t.Length; i += 3) { tris.Add(t[i] + n); tris.Add(t[i + 2] + n); tris.Add(t[i + 1] + n); }
        T[] Twice<T>(T[] a, System.Func<T, T> second = null) => a.Length == 0 ? a : a.Concat(second == null ? a : a.Select(second)).ToArray();
        Vector3[] v = Twice(mesh.vertices), normals = Twice(mesh.normals, x => -x);
        Vector4[] tangents = Twice(mesh.tangents);
        Vector2[] uv = Twice(mesh.uv), uv2 = Twice(mesh.uv2);
        mesh.Clear();
        mesh.vertices = v; mesh.normals = normals; mesh.tangents = tangents; mesh.uv = uv; mesh.uv2 = uv2;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
    }

    static bool IsInside(Transform ger, Vector3 at)
    {
        at = ger.InverseTransformPoint(at);
        return new Vector2(at.x, at.z).magnitude < 3.05f && at.y < 3f;
    }

    /// <summary>What stands or hangs in the ger without being part of Ger_Living.</summary>
    static List<Transform> Indoors(Transform ger)
    {
        var found = new List<Transform>();
        foreach (Transform t in GameObject.Find("Environment").transform)
            if (t.TryGetComponent(out MeshRenderer r) && IsInside(ger, r.bounds.center)) found.Add(t);
        Transform tea = GameObject.Find("MilkTeaEnding").transform;
        foreach (Transform t in tea)
            if (t.GetComponent<MeshRenderer>() != null && IsInside(ger, t.position)) found.Add(t);
        Transform match = tea.Find("TeaProps/Match");
        if (match != null) found.Add(match);
        return found;
    }

    /// <summary>Made of wood: they stand in their places from the start.</summary>
    static readonly HashSet<string> Wooden = new HashSet<string>
    {
        "SM_AaruulRack", "SM_AntennaPole", "SM_BortsLine", "SM_ChoppingBlock_Axe", "SM_Corral", "SM_Firewood_Pile", "SM_HitchingPost",
        "SM_KhasagCart", "SM_KhiimoriFlag", "SM_LambPen", "SM_LassoPole", "SM_Outhouse", "SM_Outhouse (1)", "SM_Rake", "SM_SaddleRack",
        "SM_Shelter", "SM_Trough", "SM_WaterCart",
    };

    /// <summary>What the container holds of the camp: everything but the wooden things. The animals have a parent of their own.</summary>
    static List<Transform> Outdoors(Transform container, List<Transform> indoors)
    {
        var found = new List<Transform>();
        foreach (Transform t in GameObject.Find("Environment").transform)
        {
            if (t == container || Wooden.Contains(t.name) || indoors.Contains(t)) continue;
            if (t.name == "Argal_Steppe") found.AddRange(t.Cast<Transform>());       // lies all over the steppe: piece by piece
            else found.Add(t);
        }
        return found;
    }

    static void List(SerializedObject so, string name, IEnumerable<Object> items)
    {
        var list = so.FindProperty(name);
        Object[] all = items.ToArray();
        list.arraySize = all.Length;
        for (int i = 0; i < all.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
    }

    static Transform Child(Transform parent, string name)
    {
        Transform t = parent.Find(name);
        if (t != null) return t;
        t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static float Yaw(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;

    static Vector3 Ground(Vector3 at)
    {
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 p = at - t.transform.position, size = t.terrainData.size;
            if (p.x >= 0f && p.z >= 0f && p.x <= size.x && p.z <= size.z) at.y = t.SampleHeight(at) + t.transform.position.y;
        }
        return at;
    }

    static void Set(Object target, System.Action<SerializedObject> change)
    {
        var so = new SerializedObject(target);
        change(so);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }
}
