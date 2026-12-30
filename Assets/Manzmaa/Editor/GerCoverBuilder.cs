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
    ///   - takes the cover out of static batching, because batched pieces can't move
    ///   - adds GerCoverState and lists the cover's pieces with the order and timing below
    ///
    /// Tools/Manzmaa/Bake Light (Bare And Covered Ger): bakes the scene's light twice. Use it instead of
    /// the Lighting window's button, which only bakes the covered ger.
    /// </summary>
    public static class GerCoverBuilder
    {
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
            new Step("GER_Felt_Wall_1", GerCoverState.Motion.Rise, 0.00f, 0.13f),
            new Step("GER_Felt_Wall_2", GerCoverState.Motion.Rise, 0.05f, 0.18f),
            new Step("GER_Felt_Wall_3", GerCoverState.Motion.Rise, 0.10f, 0.23f),
            new Step("GER_Felt_Wall_4", GerCoverState.Motion.Rise, 0.15f, 0.28f),
            new Step("GER_Felt_Roof_Back", GerCoverState.Motion.Spread, 0.25f, 0.42f),
            new Step("GER_Felt_Roof_Front", GerCoverState.Motion.Spread, 0.33f, 0.50f),
            new Step("GER_Canvas_Wall_E", GerCoverState.Motion.Unroll, 0.46f, 0.60f, true),
            new Step("GER_Canvas_Wall_W", GerCoverState.Motion.Unroll, 0.49f, 0.63f, true),
            new Step("GER_Canvas_Roof_Back", GerCoverState.Motion.Spread, 0.56f, 0.70f),
            new Step("GER_Canvas_Roof_Front", GerCoverState.Motion.Spread, 0.61f, 0.75f),
            new Step("GER_Liner_Wall_E", GerCoverState.Motion.Show),
            new Step("GER_Liner_Wall_W", GerCoverState.Motion.Show),
            new Step("GER_Liner_Roof_Back", GerCoverState.Motion.Show),
            new Step("GER_Liner_Roof_Front", GerCoverState.Motion.Show),
            new Step("GER_Skirt_E", GerCoverState.Motion.Rise, 0.74f, 0.81f, true),
            new Step("GER_Skirt_W", GerCoverState.Motion.Rise, 0.74f, 0.81f, true),
            new Step("GER_Belt_1", GerCoverState.Motion.Tighten, 0.76f, 0.83f, true),
            new Step("GER_Belt_2", GerCoverState.Motion.Tighten, 0.79f, 0.86f, true),
            new Step("GER_Belt_3", GerCoverState.Motion.Tighten, 0.82f, 0.89f, true),
            new Step("GER_Uudevch", GerCoverState.Motion.Spread, 0.78f, 0.90f),
            new Step("GER_Urkh", GerCoverState.Motion.Spread, 0.84f, 0.96f, true),
            new Step("GER_UrkhRope_1", GerCoverState.Motion.Spread, 0.87f, 0.97f, true),
            new Step("GER_UrkhRope_2", GerCoverState.Motion.Spread, 0.87f, 0.97f, true),
            new Step("GER_UrkhRope_3", GerCoverState.Motion.Spread, 0.87f, 0.97f, true),
            new Step("GER_UrkhRope_4", GerCoverState.Motion.Spread, 0.87f, 0.97f, true),
        };

        // =====================================================================
        // Set up
        // =====================================================================

        [MenuItem("Tools/Manzmaa/Set Up Ger Cover")]
        public static void Run()
        {
            Transform living = FindGer(out Transform ger);
            if (living == null) return;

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
                if (Steps[i].Name.StartsWith("GER_Felt"))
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
            Debug.Log($"[GerCoverBuilder] {Steps.Length} cover pieces set up on {living.name}. Bake the light again if the models changed.");
        }

        static Transform FindGer(out Transform ger)
        {
            var living = GameObject.Find("Ger_Living");
            ger = living != null ? living.transform.Find("LivingGer_Ger") : null;
            if (ger != null) return living.transform;
            Debug.LogError("GerCoverBuilder: Ger_Living/LivingGer_Ger not found in the open scene.");
            return null;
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
                .Select(i => ((MeshRenderer)list.GetArrayElementAtIndex(i).FindPropertyRelative("renderer").objectReferenceValue).transform).ToList();
            // The stove and the furniture come last too (GerStory): while the frame is bare, they aren't there.
            Transform room = living.Find("Furniture");
            if (room != null) cover.AddRange(room.Cast<Transform>());
            var rest = cover.Select(t => t.localPosition).ToArray();
            Transform fill = living.Find("Interior_FillLight");   // the light indoors
            Vector3 fillRest = fill != null ? fill.localPosition : Vector3.zero;

            // Each state under the clear and under the rainy sky; the scene itself keeps clear + covered, so it's last.
            // For the bare ones the cover and the fill light go far up into the sky instead of being switched off, so
            // that the cover keeps its place in the lightmap and the sun its number in the light probes: all bakes have
            // to share one layout. The pieces are kept apart there, so each is lit as it looks while it's going on.
            var mood = new Sky();
            // For the empty place the frame goes up there as well.
            Transform[] frame = living.Find("LivingGer_Ger").Cast<Transform>().Where(t => !cover.Contains(t)).ToArray();
            Vector3[] frameRest = frame.Select(t => t.localPosition).ToArray();
            void PutAllBack()
            {
                for (int i = 0; i < cover.Count; i++) PutBack(cover[i], rest[i]);
                for (int i = 0; i < frame.Length; i++) if (frame[i].localPosition != frameRest[i]) PutBack(frame[i], frameRest[i]);
            }
            string folder = Path.ChangeExtension(scene.path, null);
            var layouts = new List<Dictionary<Renderer, Vector4>>();
            try
            {
                foreach (var (light, bare, rain) in new[] { ("rainBareLight", true, true), ("rainCoveredLight", false, true), ("emptyLight", true, false), ("bareLight", true, false), ("", false, false) })
                {
                    for (int i = 0; i < cover.Count; i++) if (bare) cover[i].position += Vector3.up * (400f + 40f * i); else PutBack(cover[i], rest[i]);
                    if (light == "emptyLight") for (int i = 0; i < frame.Length; i++) frame[i].position += Vector3.up * (1200f + 30f * i);
                    if (fill != null) fill.localPosition = bare ? fillRest + Vector3.up * 200f : fillRest;
                    if (rain) mood.Rain(); else mood.Clear();
                    double from = EditorApplication.timeSinceStartup;
                    if (!Lightmapping.Bake()) { Debug.LogError("GerCoverBuilder: baking failed or was cancelled. Run it again."); return; }
                    Debug.Log($"[GerCoverBuilder] {(light == "emptyLight" ? "empty" : bare ? "bare" : "covered")}, {(rain ? "rain" : "clear")}: {EditorApplication.timeSinceStartup - from:F0} s");
                    layouts.Add(Layout());
                    if (light != "") SaveLight(so, light, folder + (light == "bareLight" ? "/BareGer" : light == "emptyLight" ? "/NoGer" : light == "rainBareLight" ? "/RainBareGer" : "/RainGer"));
                    PutAllBack();
                }
            }
            finally
            {
                PutAllBack();
                if (fill != null) fill.localPosition = fillRest;
                mood.Clear();
            }

            var last = layouts[layouts.Count - 1];
            int moved = layouts.Sum(l => last.Count(p => !l.TryGetValue(p.Key, out Vector4 was) || (was - p.Value).sqrMagnitude > 1e-8f) + Mathf.Abs(l.Count - last.Count));
            EditorSceneManager.SaveScene(scene);
            if (moved > 0)
                Debug.LogError($"GerCoverBuilder: {moved} objects don't have the same place in all the lightmaps, so the light will look wrong. Run it again.");
            else
                Debug.Log($"[GerCoverBuilder] Light baked for the empty place, the bare and the covered ger, clear and rainy ({last.Count} objects, {LightmapSettings.lightmaps.Length} lightmap(s) each).");
        }

        /// <summary>The sun and the sky's light: as the scene has them, or as DayProgression makes them for the rain.</summary>
        class Sky
        {
            readonly Light _sun = RenderSettings.sun;
            readonly Color _colour, _sky = RenderSettings.ambientSkyColor, _side = RenderSettings.ambientEquatorColor, _ground = RenderSettings.ambientGroundColor;
            readonly float _intensity;
            readonly SerializedProperty _rain;

            public Sky()
            {
                _colour = _sun.color; _intensity = _sun.intensity;
                _rain = new SerializedObject(Object.FindAnyObjectByType<DayProgression>(FindObjectsInactive.Include)).FindProperty("overcast");
            }

            public void Clear() => Set(_colour, _intensity, _sky, _side, _ground);
            public void Rain() => Set(C("sun"), _rain.FindPropertyRelative("sunIntensity").floatValue, C("ambientSky"), C("ambientEquator"), C("ambientGround"));
            Color C(string name) => _rain.FindPropertyRelative(name).colorValue;

            void Set(Color sun, float intensity, Color sky, Color side, Color ground)
            {
                _sun.color = sun; _sun.intensity = intensity;
                RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = side; RenderSettings.ambientGroundColor = ground;
            }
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

        static void SaveLight(SerializedObject state, string which, string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));

            LightmapData[] maps = LightmapSettings.lightmaps;
            var light = state.FindProperty(which);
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
