using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Build Workshop: lays out the two gers, the workshop station and its tools, and the
    /// player start. Safe to run again: it repositions what exists instead of duplicating it.
    /// </summary>
    public static class WorkshopBuilder
    {
        // ---- Layout (world) ----
        static readonly Vector3 LivingPos = new Vector3(7f, 0.03f, 5.6f);
        const float LivingScale = 1.5f;
        static readonly Vector3 WorkshopPos = new Vector3(7f, 0.03f, 17f);
        const float WorkshopScale = 1.3f;
        const float FloorTopLocal = 0.14f;          // ger floor top above its origin (unscaled)
        const float StationFromCentre = 2.3f;       // m toward the khoimor, inside the 1.3x ger
        const float SpawnFromCentre = 1.8f;         // m toward the door, inside the living ger
        const float RigHeightAboveFloor = 1.97f;    // the rig sat at y 2.00 over ground at 0.03 before

        const string StationPrefab = "Assets/Manzmaa/Prefabs/StationBoard.prefab";
        const string BoardModel = StationBoardImport.Dir + "StationBoard_v3_Felt.fbx";
        const string GerPrefab = "Assets/LivingGer/Prefabs/LivingGer_Ger.prefab";

        [MenuItem("Tools/Manzmaa/Build Workshop")]
        public static string BuildWorkshop()
        {
            var log = new StringBuilder("[Workshop] BUILD\n");
            LivingGer.EditorTools.LivingGerTools.SetupMaterials();   // door material gets emission
            LivingGer.EditorTools.LivingGerTools.BuildPrefabs();     // ger door: GerDoor + Furniture layer
            SetupBoardMaterials();
            BuildStationPrefab();

            var scene = EditorSceneManager.GetActiveScene();
            Vector3 sheep = SheepCentre();
            log.AppendLine($"  sheep field centre {sheep:F1}");

            // 1. Living ger: 1.5x, door toward the sheep
            var living = Root("Ger_Living");
            if (living == null) { Debug.LogError("[Workshop] Ger_Living missing: run Tools/Living Ger first."); return "no Ger_Living"; }
            Place(living.transform, LivingPos, YawToward(LivingPos, sheep), LivingScale);
            log.AppendLine($"  Ger_Living  pos {LivingPos} yaw {living.transform.eulerAngles.y:F1} scale {LivingScale}");

            // 2. Workshop ger: the ger shell only (no furniture), 1.3x, door toward the sheep
            var workshop = Root("Ger_Workshop");
            if (workshop == null) { workshop = new GameObject("Ger_Workshop"); Undo.RegisterCreatedObjectUndo(workshop, "Build Workshop"); }
            if (workshop.transform.Find("LivingGer_Ger") == null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(GerPrefab), workshop.transform);
                inst.name = "LivingGer_Ger";
            }
            var shell = workshop.transform.Find("LivingGer_Ger");
            shell.localPosition = Vector3.zero; shell.localRotation = Quaternion.identity; shell.localScale = Vector3.one;
            Place(workshop.transform, WorkshopPos, YawToward(WorkshopPos, sheep), WorkshopScale);
            log.AppendLine($"  Ger_Workshop pos {WorkshopPos} yaw {workshop.transform.eulerAngles.y:F1} scale {WorkshopScale}");

            // 3. Station board inside the workshop ger, at the khoimor, facing the door
            var station = PlaceStation(workshop.transform, log);

            // 4. Tools onto the station
            var stationComp = station.GetComponent<WorkshopStation>();
            var tools = HomeTools(station.transform, log);
            ConfigureStages(stationComp, tools);

            // 5. Player start inside the living ger
            PlaceSpawn(living.transform, log);

            // 6. Soft warm fill light inside each ger (Baked: no runtime cost; re-bake lighting after a build)
            EnsureFillLight(living.transform, 5f);
            EnsureFillLight(workshop.transform, 5f);
            EnsureOutsideProbes(living.transform);
            EnsureOutsideProbes(workshop.transform);

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log(log.ToString());
            return log.ToString();
        }

        /// <summary>
        /// A ring of light probes just outside the ger wall and over the roof. Without it, Unity's probe
        /// tetrahedra stretch from the bright interior probes (next to the warm fill light) to the far
        /// field probes, and that warm light leaks onto sheep and wool outside.
        /// </summary>
        public static void EnsureOutsideProbes(Transform ger)
        {
            var t = ger.Find("Outside_LightProbes");
            if (t == null)
            {
                t = new GameObject("Outside_LightProbes").transform;
                Undo.RegisterCreatedObjectUndo(t.gameObject, "Build Workshop");
                t.SetParent(ger, false);
            }
            t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
            var g = t.GetComponent<LightProbeGroup>();
            if (g == null) g = t.gameObject.AddComponent<LightProbeGroup>();
            // Ger-local units (unscaled model): wall outer radius ~3.3, floor top 0.14, roof ring top ~2.9.
            var pts = new List<Vector3>();
            const int around = 16;
            for (int i = 0; i < around; i++)
            {
                float a = i * Mathf.PI * 2f / around;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                foreach (float y in new[] { 0.35f, 1.2f, 2.3f }) pts.Add(d * 3.75f + Vector3.up * y);   // outside the wall
                pts.Add(d * 2.2f + Vector3.up * 3.3f);                                                   // above the roof
            }
            pts.Add(Vector3.up * 3.9f);                                                                  // over the crown
            g.probePositions = pts.ToArray();
        }

        /// <summary>A baked, warm point light under the roof crown so the ger inside isn't lit only by the door.</summary>
        static void EnsureFillLight(Transform ger, float intensity)
        {
            var t = ger.Find("Interior_FillLight");
            if (t == null)
            {
                t = new GameObject("Interior_FillLight").transform;
                Undo.RegisterCreatedObjectUndo(t.gameObject, "Build Workshop");
                t.SetParent(ger, false);
            }
            t.localPosition = new Vector3(0f, 1.75f, 0f);   // ~2.3-2.6 m up, below the toono
            t.localRotation = Quaternion.identity;
            var light = t.GetComponent<Light>();
            if (light == null) light = t.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.lightmapBakeType = LightmapBakeType.Baked;
            light.color = new Color(1f, 0.86f, 0.68f);         // warm, like stove / lamp light
            light.intensity = intensity;
            light.bounceIntensity = 1.2f;
            light.range = 5.5f * ger.lossyScale.x;            // reaches the walls
            light.shadows = LightShadows.Soft;                 // baked soft shadows from furniture
            light.shadowAngle = 0f;
            var so = new SerializedObject(light);
            var radius = so.FindProperty("m_ShapeRadius");
            if (radius != null) { radius.floatValue = 0.4f; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        // =====================================================================
        // Board materials + prefab
        // =====================================================================

        static void SetupBoardMaterials()
        {
            EnsureFolder(StationBoardImport.MatDir.TrimEnd('/'));
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var felt = Shader.Find("LivingGer/Felt");
            var detail = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LivingGer/Textures/T_Felt_Detail.png");   // shared with the ger
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(StationBoardImport.TexDir + "T_Felt_Ornament_Atlas.png");
            var medallion = AssetDatabase.LoadAssetAtPath<Texture2D>(StationBoardImport.TexDir + "T_Medallion_Placeholder.png");
            if (felt == null || detail == null) { Debug.LogError("[Workshop] LivingGer/Felt or T_Felt_Detail missing: board materials not changed."); return; }

            // StationBoard_v3_Felt: needle-felted board, same LivingGer/Felt shader as the ger furniture
            // (Unity_StationBoards_Instructions.md, Step 3). M_X slots remap to SB_X by name.
            string dir = StationBoardImport.MatDir;
            LivingGer.EditorTools.LivingGerTools.Felt("SB_Felt_Orange", felt, detail, null, Hex("#D47A2C"), dir);
            LivingGer.EditorTools.LivingGerTools.Felt("SB_Felt_Green", felt, detail, null, Hex("#2E7A5A"), dir);
            LivingGer.EditorTools.LivingGerTools.Felt("SB_Felt_Yellow", felt, detail, null, Hex("#E9B44C"), dir);
            LivingGer.EditorTools.LivingGerTools.Felt("SB_Felt_Cream", felt, detail, null, Hex("#F2E8D6"), dir);
            LivingGer.EditorTools.LivingGerTools.Felt("SB_Felt_Red", felt, detail, null, Hex("#C23B40"), dir);
            LivingGer.EditorTools.LivingGerTools.Felt("SB_Felt_Blue", felt, detail, null, Hex("#4C8CC4"), dir);
            LivingGer.EditorTools.LivingGerTools.Felt("SB_Felt_Ornament", felt, detail, atlas, Color.white, dir);
            LivingGer.EditorTools.LivingGerTools.Felt("SB_Medallion", felt, detail, medallion, Color.white, dir);
            Mat("SB_Screen", unlit, null, Color.white, 0f, 0f);
            // Optional fuzz shell (Board_Fuzz) stays off, so its slot just borrows the cream felt.
            var fuzz = AssetDatabase.LoadAssetAtPath<Material>(dir + "SB_Felt_Cream.mat");
            AssetDatabase.SaveAssets();
            var mi = AssetImporter.GetAtPath(BoardModel) as ModelImporter;
            if (mi != null && fuzz != null) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_Felt_Fuzz"), fuzz);
            AssetDatabase.ImportAsset(BoardModel, ImportAssetOptions.ForceUpdate);   // StationBoardImport remaps M_* → SB_*
        }

        static Material Mat(string name, Shader shader, Texture2D baseMap, Color color, float metallic, float smoothness)
        {
            string path = StationBoardImport.MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_BaseMap", baseMap);
            m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        static void BuildStationPrefab()
        {
            EnsureFolder("Assets/Manzmaa/Prefabs");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BoardModel);
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(StationPrefab) == null
                ? (GameObject)PrefabUtility.InstantiatePrefab(model)
                : null;
            if (root != null) { PrefabUtility.SaveAsPrefabAsset(root, StationPrefab); Object.DestroyImmediate(root); }

            root = PrefabUtility.LoadPrefabContents(StationPrefab);
            var t = root.transform;
            int ignore = LayerMask.NameToLayer("Ignore Raycast");

            // No text on the board (removed at the user's request): delete any text objects from earlier builds.
            foreach (var n in new[] { "TitleMN", "TitleEN", "StepNumber", "ScreenLabel" })
            {
                var old = t.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            TMP_Text mn = null, en = null, num = null, label = null;

            // Screen: shared unlit material, per-board texture through a MaterialPropertyBlock.
            var screen = t.Find("Screen").GetComponent<MeshRenderer>();
            screen.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(StationBoardImport.MatDir + "SB_Screen.mat");
            screen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Optional loose-fibre shell: off by default (the ger furniture has none; ~9.7k tris of overdraw).
            var fuzzShell = t.Find("Board_Fuzz");
            if (fuzzShell != null && fuzzShell.TryGetComponent<MeshRenderer>(out var fuzzMr))
            {
                fuzzMr.enabled = false;
                GameObjectUtility.SetStaticEditorFlags(fuzzShell.gameObject, 0);
            }

            // Audio at the screen centre, 3D.
            var audioGo = Child(t, "ScreenAudio");
            audioGo.localPosition = new Vector3(0f, 1.35f, 0.06f);
            var audio = GetOrAdd<AudioSource>(audioGo);
            audio.playOnAwake = false; audio.spatialBlend = 1f; audio.rolloffMode = AudioRolloffMode.Logarithmic;
            audio.minDistance = 1f; audio.maxDistance = 6f;

            var vp = GetOrAdd<VideoPlayer>(t);
            vp.playOnAwake = false; vp.isLooping = true; vp.renderMode = VideoRenderMode.RenderTexture;

            // Colliders: a few boxes on Ignore Raycast so they never block the pointer rays.
            var cols = Child(t, "Colliders");
            cols.gameObject.layer = ignore;
            Box(cols, "Body", new Vector3(-0.36f, 0.14f, -0.07f), new Vector3(0.36f, 1.575f, 0.03f), ignore);
            Box(cols, "Plinth", new Vector3(-0.38f, 0f, -0.16f), new Vector3(0.38f, 0.14f, 0.19f), ignore);
            Box(cols, "Shelf", new Vector3(-0.275f, 0.575f, 0.03f), new Vector3(0.275f, 0.635f, 0.18f), ignore);

            Child(t, "Tools");

            var ws = GetOrAdd<WorkshopStation>(t);
            var so = new SerializedObject(ws);
            so.FindProperty("screen").objectReferenceValue = screen;
            so.FindProperty("videoPlayer").objectReferenceValue = vp;
            so.FindProperty("audioSource").objectReferenceValue = audio;
            so.FindProperty("titleMN").objectReferenceValue = mn;
            so.FindProperty("titleEN").objectReferenceValue = en;
            so.FindProperty("stepNumber").objectReferenceValue = num;
            so.FindProperty("screenLabel").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, StationPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static TextMeshPro Text(Transform parent, string name, Vector3 pos, Vector2 size, float fontSize, FontStyles style)
        {
            var tr = Child(parent, name);
            var tmp = GetOrAdd<TextMeshPro>(tr);
            tr = tmp.transform;   // adding TMP swaps the Transform for a RectTransform
            tr.localPosition = pos;
            tr.localRotation = Quaternion.Euler(0f, 180f, 0f);
            tmp.rectTransform.sizeDelta = size;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = fontSize * 0.3f; tmp.fontSizeMax = fontSize;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.text = "";
            if (name == "ScreenLabel") tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        static void Box(Transform parent, string name, Vector3 min, Vector3 max, int layer)
        {
            var tr = Child(parent, name);
            tr.gameObject.layer = layer;
            var b = GetOrAdd<BoxCollider>(tr);
            b.center = (min + max) * 0.5f; b.size = max - min;
        }

        // =====================================================================
        // Scene placement
        // =====================================================================

        static GameObject PlaceStation(Transform workshop, StringBuilder log)
        {
            var station = Root("Workshop_Station");
            if (station == null)
            {
                station = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(StationPrefab));
                station.name = "Workshop_Station";
                Undo.RegisterCreatedObjectUndo(station, "Build Workshop");
            }
            Vector3 c = workshop.position + Vector3.up * FloorTopLocal * workshop.lossyScale.y;
            Vector3 door = workshop.forward; door.y = 0; door.Normalize();
            Vector3 k = -door;
            Vector3 pos = c + k * StationFromCentre;
            station.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(door, Vector3.up)); // front (+Z) faces the door
            station.transform.localScale = Vector3.one;
            log.AppendLine($"  Workshop_Station pos {pos:F3} yaw {station.transform.eulerAngles.y:F1} (front toward the door)");
            return station;
        }

        class Tools { public StationTool cutter, stickR, stickL, bottle; }

        static Tools HomeTools(Transform station, StringBuilder log)
        {
            var holder = station.Find("Tools");
            var rig = Object.FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
            var result = new Tools();

            // Hair cutter: lies flat on the shelf, centre.
            var cutter = FindTool("Hair_Cutter", null);
            if (cutter != null)
            {
                result.cutter = Prepare(cutter, rig, log);
                LayOnShelf(result.cutter, holder, xOffset: 0f, upright: null);
            }

            // Sticks: stand on the floor either side of the board, right-hand stick on the viewer's right (-X).
            foreach (var s in FindAll("Stick1"))
            {
                var tool = Prepare(s, rig, log);
                bool right = tool.ToolHand == StationTool.Hand.Right;
                if (right) result.stickR = tool; else result.stickL = tool;
                float half = s.lossyScale.y;   // unit cylinder is 2 m tall along local Y
                var lp = new Vector3(right ? -0.50f : 0.50f, half + 0.005f, 0.12f);
                tool.SetHome(holder, lp, Quaternion.identity);
            }

            // Water bottle (FeltingSequence's): stands on the shelf; FeltingSequence shows it for the pouring steps.
            var fs = Object.FindAnyObjectByType<FeltingSequence>(FindObjectsInactive.Include);
            var bottleRef = fs != null ? new SerializedObject(fs).FindProperty("waterBottle").objectReferenceValue as WaterPourer : null;
            if (bottleRef != null)
            {
                result.bottle = Prepare(bottleRef.transform, rig, log);
                var spout = new SerializedObject(bottleRef).FindProperty("spout").objectReferenceValue as Transform;
                LayOnShelf(result.bottle, holder, xOffset: 0.15f, upright: spout != null ? spout : bottleRef.transform);
            }
            else log.AppendLine("  WARNING FeltingSequence has no water bottle");

            foreach (var t in new[] { result.cutter, result.stickR, result.stickL, result.bottle })
                if (t != null) log.AppendLine($"  tool {t.name,-12} hand {t.ToolHand,-5} home {t.transform.localPosition:F3} active {t.gameObject.activeSelf}");
            return result;
        }

        static StationTool Prepare(Transform tool, OVRCameraRig rig, StringBuilder log)
        {
            var st = tool.GetComponent<StationTool>();
            if (st == null)
            {
                st = Undo.AddComponent<StationTool>(tool.gameObject);
                bool left = rig != null && tool.IsChildOf(rig.leftHandAnchor);
                st.CaptureHeldPose(left ? StationTool.Hand.Left : StationTool.Hand.Right);
                log.AppendLine($"  {tool.name}: held pose captured from {tool.parent.name}");
            }
            Undo.RecordObject(tool, "Home tool");
            return st;
        }

        /// <summary>Rest a tool on the shelf (Mount_Shelf_Center, top at y 0.600). Upright = keep that
        /// transform's up vertical; otherwise pick the flattest orientation, long side along the shelf.</summary>
        static void LayOnShelf(StationTool tool, Transform holder, float xOffset, Transform upright)
        {
            var t = tool.transform;
            var held = t.localScale;
            t.SetParent(holder, false);
            t.localScale = held;

            Quaternion best = Quaternion.identity;
            if (upright != null)
            {
                t.localRotation = Quaternion.identity;
                var fix = Quaternion.FromToRotation(holder.InverseTransformDirection(upright.up), Vector3.up);
                best = fix;
            }
            else
            {
                float bestScore = float.MaxValue;
                foreach (var e in new[] { Vector3.zero, new Vector3(90, 0, 0), new Vector3(0, 0, 90), new Vector3(90, 90, 0), new Vector3(0, 90, 90), new Vector3(90, 0, 90) })
                    foreach (float yaw in new[] { 0f, 90f })
                    {
                        var q = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(e);
                        t.localRotation = q; t.localPosition = Vector3.zero;
                        var b = LocalBounds(t, holder);
                        float score = b.size.y * 10f - b.size.x + (b.size.z > 0.15f ? 5f : 0f);
                        if (score < bestScore) { bestScore = score; best = q; }
                    }
            }
            t.localRotation = best; t.localPosition = Vector3.zero;
            var bb = LocalBounds(t, holder);
            var pos = new Vector3(xOffset - bb.center.x, 0.600f + 0.003f - bb.min.y, 0.1035f - bb.center.z);
            tool.SetHome(holder, pos, best);
        }

        static Bounds LocalBounds(Transform t, Transform space)
        {
            bool any = false; var res = new Bounds();
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r is LineRenderer || r is ParticleSystemRenderer) continue;
                var b = r.localBounds; var m = space.worldToLocalMatrix * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { res = new Bounds(p, Vector3.zero); any = true; } else res.Encapsulate(p);
                }
            }
            return res;
        }

        static void ConfigureStages(WorkshopStation ws, Tools tools)
        {
            var so = new SerializedObject(ws);
            var stages = so.FindProperty("stages");
            var defs = new[]
            {
                (id: "shearing", phase: PhaseManager.Phase.Shearing, mn: "Ноос хяргах", en: "Shearing", col: new Color(0.30f, 0.45f, 0.25f), t: new[] { tools.cutter }),
                (id: "beating",  phase: PhaseManager.Phase.Beating,  mn: "Ноос савах", en: "Beating the wool", col: new Color(0.55f, 0.35f, 0.15f), t: new[] { tools.stickR, tools.stickL }),
                (id: "felting",  phase: PhaseManager.Phase.Felting,  mn: "Эсгий хийх", en: "Making the felt", col: new Color(0.20f, 0.35f, 0.55f), t: new[] { tools.bottle }),
            };
            stages.arraySize = defs.Length;
            for (int i = 0; i < defs.Length; i++)
            {
                var s = stages.GetArrayElementAtIndex(i);
                s.FindPropertyRelative("id").stringValue = defs[i].id;
                s.FindPropertyRelative("phase").enumValueIndex = (int)defs[i].phase;
                s.FindPropertyRelative("titleMN").stringValue = defs[i].mn;
                s.FindPropertyRelative("titleEN").stringValue = defs[i].en;
                s.FindPropertyRelative("placeholderColor").colorValue = defs[i].col;
                var arr = s.FindPropertyRelative("tools");
                var list = defs[i].t.Where(x => x != null).ToArray();
                arr.arraySize = list.Length;
                for (int j = 0; j < list.Length; j++) arr.GetArrayElementAtIndex(j).objectReferenceValue = list[j];
                // video / poster stay as the user set them (placeholders until then)
            }
            so.ApplyModifiedProperties();
            ws.ShowStage(0);
        }

        static void PlaceSpawn(Transform living, StringBuilder log)
        {
            var spawn = Root("PlayerStart_LivingGer");
            if (spawn == null) { spawn = new GameObject("PlayerStart_LivingGer"); Undo.RegisterCreatedObjectUndo(spawn, "Build Workshop"); }
            GetOrAdd<PlayerSpawn>(spawn.transform);
            Vector3 door = living.forward; door.y = 0; door.Normalize();
            Vector3 c = living.position + Vector3.up * FloorTopLocal * living.lossyScale.y;
            Vector3 pos = c + door * SpawnFromCentre;
            spawn.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(door));

            // Also move the rig there so the Editor view matches (same height above the floor as before).
            var rig = Object.FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
            if (rig != null)
            {
                Undo.RecordObject(rig.transform, "Move rig");
                rig.transform.SetPositionAndRotation(new Vector3(pos.x, pos.y + RigHeightAboveFloor, pos.z), Quaternion.LookRotation(door));
            }
            log.AppendLine($"  PlayerStart_LivingGer pos {pos:F3} facing the door (yaw {spawn.transform.eulerAngles.y:F1}); rig moved there");
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        static Vector3 SheepCentre()
        {
            var shear = Root("Shear");
            if (shear == null) return new Vector3(-26.6f, 0f, 13f);
            var rs = shear.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return shear.transform.position;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b.center;
        }

        static float YawToward(Vector3 from, Vector3 to)
        {
            var d = to - from; d.y = 0;
            return Quaternion.LookRotation(d).eulerAngles.y;
        }

        static void Place(Transform t, Vector3 pos, float yaw, float scale)
        {
            Undo.RecordObject(t, "Build Workshop");
            t.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            t.localScale = Vector3.one * scale;
        }

        static GameObject Root(string name) =>
            EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == name);

        static Transform FindTool(string name, Transform preferParent)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name && t.gameObject.scene.IsValid()) return t;
            return null;
        }

        static IEnumerable<Transform> FindAll(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                  .Where(t => t.name == name && t.gameObject.scene.IsValid());

        static Transform Child(Transform parent, string name)
        {
            var c = parent.Find(name);
            if (c != null) return c;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static T GetOrAdd<T>(Component c) where T : Component
        {
            var x = c.GetComponent<T>();
            return x != null ? x : c.gameObject.AddComponent<T>();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
