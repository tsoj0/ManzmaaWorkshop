using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Set Up Ger Cover (safe to re-run): prepares Ger_Living for GerCoverState.
    ///   - cuts the white canvas into walls and roof (GER_Canvas keeps the walls, GER_Canvas_Roof is new)
    ///   - takes the cover out of static batching, because batched pieces can't move
    ///   - adds GerCoverState and lists the cover's pieces with the order and timing below
    ///
    /// Tools/Manzmaa/Bake Light (Bare And Covered Ger): bakes the scene's light twice. Use it instead of
    /// the Lighting window's button, which only bakes the covered ger.
    /// </summary>
    public static class GerCoverBuilder
    {
        const string MeshFolder = "Assets/Manzmaa/Art/GerCover";
        const string GerModel = "Assets/LivingGer/Models/LivingGer_Ger.fbx";
        const float EaveHeight = 1.87f;   // ger space: just above the canvas's widest ring

        const float SwitchLightAt = 0.92f;
        // The felt is only seen for a few seconds, so it gets a small part of the lightmap.
        const float FeltLightmapScale = 2f;

        struct Step
        {
            public string Name; public GerCoverState.Motion Motion; public float Start, End; public bool FinalLight;
            public Step(string name, GerCoverState.Motion motion, float start = 0f, float end = 1f, bool finalLight = false)
            { Name = name; Motion = motion; Start = start; End = end; FinalLight = finalLight; }
        }

        static readonly Step[] Steps =
        {
            new Step("GER_Felt_Wall_1", GerCoverState.Motion.Rise, 0.00f, 0.14f),
            new Step("GER_Felt_Wall_2", GerCoverState.Motion.Rise, 0.07f, 0.21f),
            new Step("GER_Felt_Wall_3", GerCoverState.Motion.Rise, 0.14f, 0.28f),
            new Step("GER_Felt_Roof_Back", GerCoverState.Motion.Spread, 0.25f, 0.42f),
            new Step("GER_Felt_Roof_Front", GerCoverState.Motion.Spread, 0.33f, 0.50f),
            new Step("GER_Canvas", GerCoverState.Motion.Unroll, 0.47f, 0.62f, true),
            new Step("GER_Canvas_Roof", GerCoverState.Motion.Spread, 0.57f, 0.74f),
            new Step("GER_Liner", GerCoverState.Motion.Show),
            new Step("GER_Band", GerCoverState.Motion.Show),
            new Step("GER_Toono_Glass", GerCoverState.Motion.Spread, 0.74f, 0.84f),
            new Step("GER_Skirt", GerCoverState.Motion.Rise, 0.74f, 0.81f, true),
            new Step("GER_Strap_1", GerCoverState.Motion.Tighten, 0.76f, 0.83f, true),
            new Step("GER_Strap_2", GerCoverState.Motion.Tighten, 0.79f, 0.86f, true),
            new Step("GER_Strap_3", GerCoverState.Motion.Tighten, 0.82f, 0.89f, true),
            new Step("GER_Orkh", GerCoverState.Motion.Spread, 0.84f, 0.96f, true),
            new Step("GER_Rope_E", GerCoverState.Motion.Spread, 0.87f, 0.97f, true),
            new Step("GER_Rope_N", GerCoverState.Motion.Spread, 0.87f, 0.97f, true),
            new Step("GER_Rope_W", GerCoverState.Motion.Spread, 0.87f, 0.97f, true),
            new Step("GER_Stone_E", GerCoverState.Motion.Grow, 0.94f, 1f, true),
            new Step("GER_Stone_W", GerCoverState.Motion.Grow, 0.94f, 1f, true),
        };

        // =====================================================================
        // Set up
        // =====================================================================

        [MenuItem("Tools/Manzmaa/Set Up Ger Cover")]
        public static void Run()
        {
            Transform living = FindGer(out Transform ger);
            if (living == null) return;

            if (!SplitCanvas(ger)) return;

            var state = living.GetComponent<GerCoverState>();
            if (state == null) state = Undo.AddComponent<GerCoverState>(living.gameObject);
            var so = new SerializedObject(state);
            var list = so.FindProperty("pieces");
            list.arraySize = Steps.Length;
            for (int i = 0; i < Steps.Length; i++)
            {
                Transform part = ger.Find(Steps[i].Name);
                if (part == null) { Debug.LogError("GerCoverBuilder: no " + Steps[i].Name + " under " + ger.name + "."); return; }

                var flags = GameObjectUtility.GetStaticEditorFlags(part.gameObject) & ~StaticEditorFlags.BatchingStatic;
                GameObjectUtility.SetStaticEditorFlags(part.gameObject, flags);

                var renderer = part.GetComponent<MeshRenderer>();
                if (Steps[i].Name.StartsWith("GER_Felt") || Steps[i].Name == "GER_Band")
                {
                    Undo.RecordObject(renderer, "Set Up Ger Cover");
                    renderer.scaleInLightmap = FeltLightmapScale;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }

                var piece = list.GetArrayElementAtIndex(i);
                piece.FindPropertyRelative("renderer").objectReferenceValue = renderer;
                piece.FindPropertyRelative("motion").enumValueIndex = (int)Steps[i].Motion;
                piece.FindPropertyRelative("start").floatValue = Steps[i].Start;
                piece.FindPropertyRelative("end").floatValue = Steps[i].End;
                piece.FindPropertyRelative("finalLight").boolValue = Steps[i].FinalLight;
            }
            so.FindProperty("switchLightAt").floatValue = SwitchLightAt;
            so.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(living.gameObject.scene);
            Debug.Log($"[GerCoverBuilder] {Steps.Length} cover pieces set up on {living.name}. Bake the light again if the canvas was cut just now.");
        }

        static Transform FindGer(out Transform ger)
        {
            var living = GameObject.Find("Ger_Living");
            ger = living != null ? living.transform.Find("LivingGer_Ger") : null;
            if (ger != null) return living.transform;
            Debug.LogError("GerCoverBuilder: Ger_Living/LivingGer_Ger not found in the open scene.");
            return null;
        }

        static bool SplitCanvas(Transform ger)
        {
            Transform walls = ger.Find("GER_Canvas");
            Mesh whole = AssetDatabase.LoadAllAssetsAtPath(GerModel).OfType<Mesh>().FirstOrDefault(m => m.name == "GER_Canvas");
            if (walls == null || whole == null) { Debug.LogError("GerCoverBuilder: GER_Canvas not found in the scene or the model."); return false; }

            Transform roof = ger.Find("GER_Canvas_Roof");
            if (roof == null)
            {
                roof = Object.Instantiate(walls.gameObject, ger).transform;
                roof.name = "GER_Canvas_Roof";
                roof.SetSiblingIndex(walls.GetSiblingIndex() + 1);
                Undo.RegisterCreatedObjectUndo(roof.gameObject, "Split Canvas");
            }

            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(MeshFolder).Replace('\\', '/'), Path.GetFileName(MeshFolder));
            walls.GetComponent<MeshFilter>().sharedMesh = Part(whole, "GER_Canvas_Walls", false);
            roof.GetComponent<MeshFilter>().sharedMesh = Part(whole, "GER_Canvas_Roof", true);
            return true;
        }

        /// <summary>The triangles above (or not completely above) the eave, saved as a mesh of their own.</summary>
        static Mesh Part(Mesh whole, string name, bool roof)
        {
            string path = MeshFolder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            Vector3[] v = whole.vertices, n = whole.normals;
            Vector4[] tan = whole.tangents;
            Vector2[] uv = whole.uv;
            int[] tris = whole.triangles;

            var index = new Dictionary<int, int>();
            var keep = new List<int>();
            var newTris = new List<int>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                bool above = Mathf.Min(v[tris[i]].y, v[tris[i + 1]].y, v[tris[i + 2]].y) > EaveHeight;
                if (above != roof) continue;
                for (int k = 0; k < 3; k++)
                {
                    int old = tris[i + k];
                    if (!index.TryGetValue(old, out int now)) { now = keep.Count; index[old] = now; keep.Add(old); }
                    newTris.Add(now);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(keep.Select(i => v[i]).ToList());
            mesh.SetNormals(keep.Select(i => n[i]).ToList());
            if (tan.Length == v.Length) mesh.SetTangents(keep.Select(i => tan[i]).ToList());
            mesh.SetUVs(0, keep.Select(i => uv[i]).ToList());
            mesh.SetTriangles(newTris, 0);
            mesh.RecalculateBounds();
            Unwrapping.GenerateSecondaryUVSet(mesh);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // =====================================================================
        // Light
        // =====================================================================

        [MenuItem("Tools/Manzmaa/Bake Light (Bare And Covered Ger)")]
        public static void BakeLight()
        {
            Transform living = FindGer(out _);
            if (living == null) return;
            var state = living.GetComponent<GerCoverState>();
            if (state == null) { Debug.LogError("GerCoverBuilder: run Set Up Ger Cover first."); return; }
            var scene = living.gameObject.scene;
            if (!EditorSceneManager.SaveScene(scene)) { Debug.LogError("GerCoverBuilder: the scene has to be saved before baking."); return; }

            var so = new SerializedObject(state);
            var list = so.FindProperty("pieces");
            var cover = Enumerable.Range(0, list.arraySize)
                .Select(i => ((MeshRenderer)list.GetArrayElementAtIndex(i).FindPropertyRelative("renderer").objectReferenceValue).transform).ToArray();
            var rest = cover.Select(t => t.localPosition).ToArray();
            Transform fill = living.Find("Interior_FillLight");   // the light indoors
            Vector3 fillRest = fill != null ? fill.localPosition : Vector3.zero;

            // Bare. The cover and the fill light go far up into the sky instead of being switched off, so
            // that the cover keeps its place in the lightmap and the sun its number in the light probes:
            // both bakes have to share one layout. The pieces are kept apart there, so each is lit as it
            // looks while it's going on.
            Dictionary<Renderer, Vector4> bareLayout;
            string bareFolder = Path.ChangeExtension(scene.path, null) + "/BareGer";
            try
            {
                for (int i = 0; i < cover.Length; i++) cover[i].position += Vector3.up * (400f + 40f * i);
                if (fill != null) fill.position += Vector3.up * 200f;
                if (!Lightmapping.Bake()) { Debug.LogError("GerCoverBuilder: baking the bare ger failed or was cancelled."); return; }
                bareLayout = Layout();
                SaveBareLight(so, bareFolder);
            }
            finally
            {
                for (int i = 0; i < cover.Length; i++) PutBack(cover[i], rest[i]);
                if (fill != null) fill.localPosition = fillRest;
            }

            // Covered: the light the scene itself keeps.
            if (!Lightmapping.Bake()) { Debug.LogError("GerCoverBuilder: baking the covered ger failed or was cancelled. Run it again."); return; }

            var coveredLayout = Layout();
            int moved = coveredLayout.Count(p => !bareLayout.TryGetValue(p.Key, out Vector4 was) || (was - p.Value).sqrMagnitude > 1e-8f);
            EditorSceneManager.SaveScene(scene);
            if (moved > 0 || bareLayout.Count != coveredLayout.Count)
                Debug.LogError($"GerCoverBuilder: {moved} objects have another place in the covered lightmap than in the bare one, so the bare ger's light will look wrong. Run it again.");
            else
                Debug.Log($"[GerCoverBuilder] Light baked for the bare and the covered ger ({coveredLayout.Count} objects, {LightmapSettings.lightmaps.Length} lightmap(s) each).");
        }

        /// <summary>Without leaving a prefab override behind when that's where the prefab has it anyway.</summary>
        static void PutBack(Transform part, Vector3 position)
        {
            part.localPosition = position;
            var source = PrefabUtility.GetCorrespondingObjectFromSource(part);
            if (source == null || source.localPosition != position) return;
            PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            var property = new SerializedObject(part).FindProperty("m_LocalPosition");
            if (property.prefabOverride) PrefabUtility.RevertPropertyOverride(property, InteractionMode.AutomatedAction);
        }

        static Dictionary<Renderer, Vector4> Layout() =>
            Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)
                .Where(r => r.lightmapIndex >= 0 && r.lightmapIndex < 0xFFFE)
                .ToDictionary(r => (Renderer)r, r => r.lightmapScaleOffset + new Vector4(0f, 0f, 2f * r.lightmapIndex, 0f));

        static void SaveBareLight(SerializedObject state, string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));

            LightmapData[] maps = LightmapSettings.lightmaps;
            var light = state.FindProperty("bareLight");
            var colours = light.FindPropertyRelative("lightmaps");
            var masks = light.FindPropertyRelative("shadowmasks");
            colours.arraySize = masks.arraySize = maps.Length;
            for (int i = 0; i < maps.Length; i++)
            {
                colours.GetArrayElementAtIndex(i).objectReferenceValue = Copy(maps[i].lightmapColor, folder);
                masks.GetArrayElementAtIndex(i).objectReferenceValue = Copy(maps[i].shadowMask, folder);
            }

            string probesPath = folder + "/LightProbes.asset";
            AssetDatabase.DeleteAsset(probesPath);
            LightProbes probes = null;
            if (LightmapSettings.lightProbes != null)
            {
                probes = Object.Instantiate(LightmapSettings.lightProbes);
                probes.name = "LightProbes";
                AssetDatabase.CreateAsset(probes, probesPath);
            }
            light.FindPropertyRelative("probes").objectReferenceValue = probes;
            state.ApplyModifiedPropertiesWithoutUndo();

            // Lightmaps left over from an earlier bake that needed more of them.
            var used = new HashSet<string> { probesPath };
            foreach (var data in maps)
                foreach (var texture in new[] { data.lightmapColor, data.shadowMask })
                    if (texture != null) used.Add(folder + "/" + Path.GetFileName(AssetDatabase.GetAssetPath(texture)));
            foreach (string path in AssetDatabase.FindAssets("Lightmap-", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath))
                if (!used.Contains(path)) AssetDatabase.DeleteAsset(path);
        }

        static Texture2D Copy(Texture2D texture, string folder)
        {
            if (texture == null) return null;
            string from = AssetDatabase.GetAssetPath(texture), to = folder + "/" + Path.GetFileName(from);
            if (File.Exists(to))
            {
                File.Copy(from, to, true);   // keeps the asset's id
                AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceUpdate);
            }
            else if (!AssetDatabase.CopyAsset(from, to)) Debug.LogError("GerCoverBuilder: couldn't copy " + from);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(to);
        }
    }
}
