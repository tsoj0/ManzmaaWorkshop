using System.Collections.Generic;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Setup Sheep Zones And Felting (safe to re-run):
    ///   1. registers the "SheepBlocked" NavMesh area (only sheep avoid it; the guide trail still uses it)
    ///   2. makes the felting wool grid 3 x 3
    ///   3. puts a SheepBlocked zone over the workshop area (felting + beating) and over every ger
    ///   4. gives every fence / corral / pen mesh a solid MeshCollider so sheep can't walk through
    ///   5. checks every sheep has a solid collider
    ///   6. builds the RiverPasture (the river bank near camp, where sheared sheep graze)
    ///   7. adds an empty, looping RiverAmbience AudioSource at the river for a sound later
    ///   8. re-bakes the NavMesh
    /// Then save the scene once the bake has finished.
    /// </summary>
    public static class SheepZonesSetup
    {
        const string ZonesName = "SheepNoGo_Zones";
        const float ZonePadding = 1.5f;        // metres kept clear around the workshop and gers
        const float MaxZoneSide = 40f;         // bigger than this is probably a mistake: skipped
        const float PastureRadius = 60f;       // river points this close to camp are the pasture

        static readonly string[] FenceWords = { "fence", "corral", "lambpen", "khorzon", "hashaa", "khashaa" };

        [MenuItem("Tools/Manzmaa/Setup Sheep Zones And Felting")]
        public static void Run()
        {
            var log = new StringBuilder("[SheepZonesSetup]\n");
            int area = EnsureArea(SheepWanderer.BlockedArea, log);

            GridTo3x3(log);

            var surfaceGo = GameObject.Find("Terrain_Tiles");
            if (surfaceGo == null) log.AppendLine("No Terrain_Tiles: zones skipped.");
            else BuildZones(surfaceGo.transform, area, log);

            FenceColliders(log);
            PropColliders(log);
            PlayerCollision(log);
            SheepColliders(log);
            BuildPasture(log);

            log.AppendLine(FeltRiver.BakeNavMesh());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            log.AppendLine("Done. Save the scene (Ctrl+S) once the NavMesh bake has finished.");
            Debug.Log(log.ToString());
        }

        // ---- 1. NavMesh area -------------------------------------------------

        static int EnsureArea(string name, StringBuilder log)
        {
            var settings = Unsupported.GetSerializedAssetInterfaceSingleton("NavMeshProjectSettings");
            var so = new SerializedObject(settings);
            var areas = so.FindProperty("areas");
            int free = -1;
            for (int i = 3; i < areas.arraySize; i++)   // 0..2 are built in
            {
                var n = areas.GetArrayElementAtIndex(i).FindPropertyRelative("name");
                if (n.stringValue == name) { log.AppendLine($"NavMesh area '{name}' is #{i}."); return i; }
                if (free < 0 && string.IsNullOrEmpty(n.stringValue)) free = i;
            }
            if (free < 0) { log.AppendLine("No free NavMesh area slot: using Not Walkable."); return 1; }
            var el = areas.GetArrayElementAtIndex(free);
            el.FindPropertyRelative("name").stringValue = name;
            el.FindPropertyRelative("cost").floatValue = 1f;
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            log.AppendLine($"Added NavMesh area '{name}' as #{free}.");
            return free;
        }

        // ---- 2. Wool grid ----------------------------------------------------

        static void GridTo3x3(StringBuilder log)
        {
            foreach (var grid in Object.FindObjectsByType<WoolGrid>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(grid, "Wool grid 3x3");
                grid.columns = 3;
                grid.rows = 3;
                EditorUtility.SetDirty(grid);
                log.AppendLine($"Wool grid on {grid.name}: 3 x 3.");
            }
        }

        // ---- 3. No-go zones --------------------------------------------------

        static void BuildZones(Transform surface, int area, StringBuilder log)
        {
            var old = surface.Find(ZonesName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            var parent = new GameObject(ZonesName);
            Undo.RegisterCreatedObjectUndo(parent, "Sheep zones");
            parent.transform.SetParent(surface, false);

            var targets = new List<GameObject>();
            foreach (var n in new[] { "Ger_Workshop", "Ger_Living", "FeltingGroup", "BeatingGroup" })
            {
                var go = FindIncludingInactive(n);
                if (go != null) targets.Add(go); else log.AppendLine($"  (no '{n}' in the scene)");
            }
            foreach (var st in Object.FindObjectsByType<WorkshopStation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                targets.Add(st.gameObject);

            foreach (var go in targets)
            {
                if (!MeshBounds(go, out Bounds b)) { log.AppendLine($"  {go.name}: no meshes, skipped"); continue; }
                b.Expand(new Vector3(ZonePadding * 2f, 0f, ZonePadding * 2f));
                if (b.size.x > MaxZoneSide || b.size.z > MaxZoneSide)
                {
                    log.AppendLine($"  {go.name}: {b.size.x:0.0} x {b.size.z:0.0} m is too big, skipped (check it by hand)");
                    continue;
                }

                var z = new GameObject("NoGo_" + go.name);
                z.transform.SetParent(parent.transform, false);
                z.transform.position = new Vector3(b.center.x, b.center.y, b.center.z);
                z.transform.rotation = Quaternion.identity;
                Vector3 ls = z.transform.lossyScale;
                Vector3 size = new Vector3(b.size.x / ls.x, (b.size.y + 20f) / ls.y, b.size.z / ls.z);

                var zone = z.AddComponent<SheepNoGoZone>();
                zone.center = Vector3.zero;
                zone.size = size;

                var vol = z.AddComponent<NavMeshModifierVolume>();
                vol.center = Vector3.zero;
                vol.size = size;
                vol.area = area;
                log.AppendLine($"  zone over {go.name}: {b.size.x:0.0} x {b.size.z:0.0} m");
            }
        }

        // ---- 4. Fences -------------------------------------------------------

        static void FenceColliders(StringBuilder log)
        {
            int added = 0, had = 0;
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mf.sharedMesh == null || !IsFence(mf.transform)) continue;
                var existing = mf.GetComponent<Collider>();
                if (existing != null && !existing.isTrigger) { had++; continue; }
                var mc = Undo.AddComponent<MeshCollider>(mf.gameObject);
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                added++;
            }
            log.AppendLine($"Fences: {added} mesh colliders added, {had} already solid.");
        }

        static bool IsFence(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                string n = t.name.ToLowerInvariant().Replace("_", "").Replace(" ", "");
                foreach (var w in FenceWords) if (n.Contains(w)) return true;
            }
            return false;
        }

        // ---- 4b. Every prop solid, and the player's body bumping into them -----

        const float MinSolidHeight = 0.12f;   // flatter than this (dung cakes, rugs, a whip) stays walk-through
        const float PlayerStep = 0.45f;       // stools, rocks, the trough: you can step up onto them

        [MenuItem("Tools/Manzmaa/Make Props Solid")]
        public static void PropsMenu()
        {
            var log = new StringBuilder("[MakePropsSolid]\n");
            FenceColliders(log);
            PropColliders(log);
            PlayerCollision(log);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log(log.ToString());
        }

        /// <summary>The camp props only had trigger boxes (for tap-to-info), so nothing was solid. Each
        /// prop mesh gets a MeshCollider on the same object, so taps still find its info.</summary>
        static void PropColliders(StringBuilder log)
        {
            int added = 0, had = 0, flat = 0;
            var env = FindIncludingInactive("Environment");
            if (env == null) { log.AppendLine("No Environment: props skipped."); return; }
            foreach (var mf in env.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                bool solid = false;
                foreach (var c in mf.GetComponents<Collider>()) if (!c.isTrigger) solid = true;
                if (solid) { had++; continue; }
                Vector3 size = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
                if (Mathf.Abs(size.y) < MinSolidHeight) { flat++; continue; }
                var mc = Undo.AddComponent<MeshCollider>(mf.gameObject);
                mc.sharedMesh = mf.sharedMesh;
                added++;
            }
            log.AppendLine($"Props: {added} made solid, {had} already solid, {flat} flat ones left walk-through.");
        }

        /// <summary>The player's body (Meta's CharacterController) only collided with Default, TransparentFX,
        /// Ignore Raycast and Water. Add the Furniture layer the props live on, and a step tall enough
        /// for stools and the trough.</summary>
        static void PlayerCollision(StringBuilder log)
        {
            int furniture = LayerMask.NameToLayer("Furniture");
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb.GetType().FullName != "Oculus.Interaction.Locomotion.CharacterController") continue;
                var so = new SerializedObject(mb);
                var mask = so.FindProperty("_layerMask");
                var step = so.FindProperty("_maxStep");
                if (mask != null && furniture >= 0) mask.intValue |= 1 << furniture;
                if (step != null) step.floatValue = Mathf.Max(step.floatValue, PlayerStep);
                so.ApplyModifiedProperties();
                log.AppendLine($"Player body on {mb.name}: collides with Furniture, step {PlayerStep} m.");
            }
        }

        // ---- 5. Sheep --------------------------------------------------------

        static void SheepColliders(StringBuilder log)
        {
            int ok = 0, added = 0;
            foreach (var sheep in Object.FindObjectsByType<SheepWanderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                bool solid = false;
                foreach (var c in sheep.GetComponents<Collider>()) if (!c.isTrigger) solid = true;
                if (solid) { ok++; continue; }

                // A capsule along the body, from the mesh bounds.
                MeshBounds(sheep.gameObject, out Bounds b);
                var cap = Undo.AddComponent<CapsuleCollider>(sheep.gameObject);
                Vector3 local = sheep.transform.InverseTransformPoint(b.center);
                Vector3 s = sheep.transform.InverseTransformVector(b.size);
                s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                cap.center = local;
                cap.direction = s.x > s.z ? 0 : 2;
                cap.height = Mathf.Max(s.x, s.z);
                cap.radius = Mathf.Min(s.x, s.z, s.y) * 0.5f;
                added++;
            }
            log.AppendLine($"Sheep: {ok} already solid, {added} given a capsule collider.");
        }

        // ---- 6 + 7. River pasture and ambience --------------------------------

        static void BuildPasture(StringBuilder log)
        {
            if (GameObject.Find("FeltRiver") == null) { log.AppendLine("No FeltRiver: river pasture skipped."); return; }

            Vector3 camp = Vector3.zero;
            var campGo = FindIncludingInactive("Ger_Workshop") ?? FindIncludingInactive("FeltingGroup");
            if (campGo != null) camp = campGo.transform.position;

            var terrains = Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var pts = new List<Vector3>();
            var widths = new List<float>();
            var path = FeltRiver.Path();
            for (int i = 0; i < path.Count; i += 4)   // every 2 m
            {
                var p = path[i].p;
                if (Vector2.Distance(p, new Vector2(camp.x, camp.z)) > PastureRadius) continue;
                pts.Add(new Vector3(p.x, Ground(terrains, p.x, p.y), p.y));
                widths.Add(FeltRiver.HalfWidth(path[i].s));
            }

            var go = FindIncludingInactive("RiverPasture");
            if (go == null)
            {
                go = new GameObject("RiverPasture");
                Undo.RegisterCreatedObjectUndo(go, "River pasture");
            }
            var pasture = go.GetComponent<RiverPasture>();
            if (pasture == null) pasture = Undo.AddComponent<RiverPasture>(go);
            Undo.RecordObject(pasture, "River pasture");
            pasture.points = pts.ToArray();
            pasture.halfWidths = widths.ToArray();
            pasture.campCenter = camp;
            EditorUtility.SetDirty(pasture);
            log.AppendLine($"River pasture: {pts.Count} bank points within {PastureRadius:0} m of camp.");

            if (pts.Count == 0) return;
            int nearest = pasture.Nearest(camp);

            var amb = go.transform.Find("RiverAmbience");
            if (amb == null)
            {
                amb = new GameObject("RiverAmbience").transform;
                amb.SetParent(go.transform, false);
            }
            amb.position = pts[nearest] + Vector3.up * 0.3f;
            var src = amb.GetComponent<AudioSource>();
            if (src == null) src = amb.gameObject.AddComponent<AudioSource>();
            src.clip = null;            // drop the river sound in here later
            src.loop = true;
            src.playOnAwake = true;
            src.spatialBlend = 1f;
            src.volume = 0.6f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 4f;
            src.maxDistance = 40f;
            EditorUtility.SetDirty(src);
            log.AppendLine("RiverAmbience: looping 3D AudioSource at the river, no clip yet.");
        }

        // ---- Helpers ---------------------------------------------------------

        /// <summary>World bounds of every mesh under go, active or not (renderer bounds are empty while inactive).</summary>
        static bool MeshBounds(GameObject go, out Bounds bounds)
        {
            var result = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            void Add(Mesh m, Transform t)
            {
                if (m == null) return;
                Bounds lb = m.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var w = t.TransformPoint(c);
                    if (!any) { result = new Bounds(w, Vector3.zero); any = true; }
                    else result.Encapsulate(w);
                }
            }
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) Add(mf.sharedMesh, mf.transform);
            foreach (var sk in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Add(sk.sharedMesh, sk.transform);
            bounds = result;
            return any;
        }

        static GameObject FindIncludingInactive(string name)
        {
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t.gameObject;
            return null;
        }

        static float Ground(Terrain[] ts, float x, float z)
        {
            foreach (var t in ts)
            {
                var o = t.GetPosition(); var s = t.terrainData.size;
                if (x >= o.x && x <= o.x + s.x && z >= o.z && z <= o.z + s.z)
                    return t.SampleHeight(new Vector3(x, 0f, z)) + o.y;
            }
            return 0f;
        }
    }
}
