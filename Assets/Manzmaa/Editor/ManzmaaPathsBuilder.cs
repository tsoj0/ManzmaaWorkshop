using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Bake Manzmaa's Paths (safe to re-run): Manzmaa's own walking area, for ManzmaaActing and
    /// ManzmaaGuide. Unlike the sheep's it goes into the ger and round its furniture and the felting table.
    /// Run it again after moving furniture or camp props.
    ///   - an agent type "Manzmaa" (Window > AI > Navigation > Agents), as slim and as tall as she is
    ///   - the area, saved next to the scene and loaded by the NavMesh_Manzmaa object
    ///   - the wool clumps of the beating step cut a hole in it while they lie there
    ///   - her ManzmaaGuide component
    /// Made from the solid colliders. Left out: animals, the player, doors (she opens them) and the things of
    /// the milk tea steps (they get carried about).
    /// </summary>
    public static class ManzmaaPathsBuilder
    {
        const string AgentName = "Manzmaa", ObjectName = "NavMesh_Manzmaa";
        const string DataPath = "Assets/Scenes/Scene1/NavMesh-Manzmaa.asset";
        static readonly Bounds Camp = new Bounds(new Vector3(-12f, 1f, 8f), new Vector3(80f, 10f, 56f));

        [MenuItem("Tools/Manzmaa/Bake Manzmaa's Paths")]
        public static void Run()
        {
            var acting = Object.FindAnyObjectByType<ManzmaaActing>(FindObjectsInactive.Include);
            if (acting == null) { Debug.LogError("Bake Manzmaa's Paths: there's no Manzmaa in this scene."); return; }

            int agent = AgentType();
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(agent);
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.07f;
            settings.minRegionArea = 0.3f;

            List<NavMeshBuildSource> sources = Sources(settings);
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, Camp, Vector3.zero, Quaternion.identity);
            data.name = "NavMesh-Manzmaa";
            var saved = AssetDatabase.LoadAssetAtPath<NavMeshData>(DataPath);
            if (saved != null) { EditorUtility.CopySerialized(data, saved); Object.DestroyImmediate(data); data = saved; EditorUtility.SetDirty(saved); }
            else AssetDatabase.CreateAsset(data, DataPath);

            // ---- the object that loads it
            GameObject go = GameObject.Find("/" + ObjectName);
            if (go == null) { go = new GameObject(ObjectName); Undo.RegisterCreatedObjectUndo(go, "Bake Manzmaa's Paths"); }
            if (!go.TryGetComponent(out NavMeshSurface surface)) surface = Undo.AddComponent<NavMeshSurface>(go);
            surface.enabled = false;
            surface.agentTypeID = agent;
            surface.collectObjects = CollectObjects.Volume;
            surface.center = Camp.center;
            surface.size = Camp.size;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true;
            surface.voxelSize = settings.voxelSize;
            surface.navMeshData = data;
            surface.enabled = true;

            foreach (WoolBeating clump in Object.FindObjectsByType<WoolBeating>(FindObjectsInactive.Include))
            {
                if (!clump.TryGetComponent(out NavMeshObstacle hole)) hole = Undo.AddComponent<NavMeshObstacle>(clump.gameObject);
                Renderer r = clump.GetComponentInChildren<Renderer>(true);
                hole.shape = NavMeshObstacleShape.Capsule;
                hole.center = clump.transform.InverseTransformPoint(r.bounds.center);
                hole.radius = Mathf.Max(r.bounds.extents.x, r.bounds.extents.z) / Mathf.Abs(clump.transform.lossyScale.x);
                hole.height = 2f / Mathf.Abs(clump.transform.lossyScale.y);
                hole.carving = true;
            }

            var so = new SerializedObject(acting);
            so.FindProperty("agentType").intValue = agent;
            so.ApplyModifiedProperties();
            if (!acting.TryGetComponent(out ManzmaaGuide _)) Undo.AddComponent<ManzmaaGuide>(acting.gameObject);
            // The player can walk through her, so she never blocks the way (the player's body skips this layer).
            Undo.RecordObject(acting.gameObject, "Bake Manzmaa's Paths");
            acting.gameObject.layer = KitchenItem.GrabLayer;

            EditorSceneManager.MarkSceneDirty(go.scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"Manzmaa's paths baked from {sources.Count} shapes. Save the scene (Ctrl+S).", go);
        }

        static List<NavMeshBuildSource> Sources(NavMeshBuildSettings settings)
        {
            // The felting table is off until its step.
            var off = Object.FindObjectsByType<FeltingSequence>(FindObjectsInactive.Include)
                .Select(f => f.gameObject).Where(g => !g.activeSelf).ToList();
            foreach (GameObject g in off) g.SetActive(true);
            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            int layers = ~LayerMask.GetMask("UI", "Ignore Raycast");
            NavMeshBuilder.CollectSources(Camp, layers, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(s => s.component is Collider c && LeaveOut(c));
            for (int i = 0; i < sources.Count; i++)
            {
                // Round the furniture, never on top of it (a rug or a step is low enough to walk on).
                NavMeshBuildSource s = sources[i];
                if (!(s.component is Collider c) || c is MeshCollider || c is TerrainCollider || c.bounds.size.y < settings.agentClimb) continue;
                s.area = 1;           // not walkable
                sources[i] = s;
            }
            foreach (NavMeshModifierVolume river in Object.FindObjectsByType<NavMeshModifierVolume>())
                if (river.area == 1)      // not walkable: the river
                    sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.ModifierBox, area = 1, size = river.size,
                        transform = Matrix4x4.TRS(river.transform.TransformPoint(river.center), river.transform.rotation, Vector3.one)
                    });
            foreach (GameObject g in off) g.SetActive(false);
            return sources;
        }

        static bool LeaveOut(Collider c) =>
            c.isTrigger || c.attachedRigidbody != null
            || c.GetComponentInParent<ManzmaaCharacter>() != null || c.GetComponentInParent<OVRCameraRig>() != null
            || c.GetComponentInParent<NavMeshAgent>() != null || c.GetComponentInParent<SheepWoolMeter>() != null
            || c.GetComponentInParent<GerDoor>() != null || c.GetComponentInParent<KitchenItem>() != null
            || c.GetComponentInParent<MilkTeaSequence>() != null;

        /// <summary>The "Manzmaa" agent type, made if it isn't there.</summary>
        static int AgentType()
        {
            var project = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
            SerializedProperty names = project.FindProperty("m_SettingNames"), all = project.FindProperty("m_Settings");
            int index = Enumerable.Range(0, names.arraySize).FirstOrDefault(i => names.GetArrayElementAtIndex(i).stringValue == AgentName);
            if (index == 0)     // 0 is the built-in one
            {
                NavMesh.CreateSettings();
                project.Update();
                index = all.arraySize - 1;
                names.arraySize = all.arraySize;
                names.GetArrayElementAtIndex(index).stringValue = AgentName;
            }
            SerializedProperty her = all.GetArrayElementAtIndex(index);
            her.FindPropertyRelative("agentRadius").floatValue = 0.24f;
            her.FindPropertyRelative("agentHeight").floatValue = 1.6f;
            her.FindPropertyRelative("agentClimb").floatValue = 0.3f;
            her.FindPropertyRelative("agentSlope").floatValue = 45f;
            int id = her.FindPropertyRelative("agentTypeID").intValue;
            project.ApplyModifiedProperties();
            return id;
        }
    }
}
