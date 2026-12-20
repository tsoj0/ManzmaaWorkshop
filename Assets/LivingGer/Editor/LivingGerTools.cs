using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace LivingGer.EditorTools
{
    /// <summary>Menu items under Tools/Living Ger/. Each one can be run again safely.</summary>
    public static class LivingGerTools
    {
        const string Root = LivingGerImport.Root;
        const string ModelsDir = LivingGerImport.ModelsDir;
        const string TexDir = LivingGerImport.TexturesDir;
        const string MatDir = LivingGerImport.MaterialsDir;
        const string PrefabDir = Root + "Prefabs/";
        const string GerModel = ModelsDir + "LivingGer_Ger.fbx";
        const string FurnModel = ModelsDir + "LivingGer_Furniture.fbx";
        const string GerPrefab = PrefabDir + "LivingGer_Ger.prefab";
        const string FurnPrefab = PrefabDir + "LivingGer_Furniture.prefab";
        const string PopupPrefab = PrefabDir + "FurniturePopup.prefab";
        public const string FurnitureLayerName = "Furniture";

        // =====================================================================
        // 1. Materials
        // =====================================================================

        [MenuItem("Tools/Living Ger/1. Setup Materials")]
        public static void SetupMaterials()
        {
            EnsureFolder(MatDir.TrimEnd('/'));
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var felt = Shader.Find("LivingGer/Felt");
            if (lit == null) { Debug.LogError("[LivingGer] URP/Lit shader not found."); return; }
            if (felt == null || ShaderUtil.ShaderHasError(felt))
            { Debug.LogError("[LivingGer] LivingGer/Felt shader missing or has errors: materials not changed."); return; }

            var detail = Tex("T_Felt_Detail");
            var gerAtlas = Tex("T_Ger_Atlas_Felt");
            var gerCanvas = Tex("T_Ger_Canvas_Felt");
            var furnAtlas = Tex("T_Furniture_Atlas_Felt");
            var props = Tex("T_Props_Atlas_Felt");

            // Needle-felt look: every material except the toono glass uses LivingGer/Felt, shader
            // defaults for everything but the wool colour / tint (CLAUDE_INSTRUCTIONS.md, Step 3).
            // The hover glow (_EmissionColor through a MaterialPropertyBlock) needs no keyword.
            Felt("LG_Furniture_Painted", felt, detail, furnAtlas, Color.white);
            Felt("LG_Props",           felt, detail, props, Color.white);
            Felt("LG_Felt",            felt, detail, props, Color.white);
            Felt("LG_Metal",           felt, detail, props, Color.white);
            Felt("LG_Ger_PaintedWood", felt, detail, gerAtlas, Color.white);
            Felt("LG_Ger_Uni",         felt, detail, gerAtlas, Color.white);
            Felt("LG_Ger_WoodDark",    felt, detail, gerAtlas, Color.white);
            Felt("LG_Ger_WoodDoor",    felt, detail, gerAtlas, Color.white);
            Felt("LG_Ger_WoodPanel",   felt, detail, gerAtlas, Color.white);
            Felt("LG_Ger_Skirt",       felt, detail, gerAtlas, Color.white);
            Felt("LG_Ger_Concrete",    felt, detail, gerAtlas, Color.white);
            Felt("LG_Ger_Stone",       felt, detail, gerAtlas, Color.white);
            Felt("LG_Ger_Rope",        felt, detail, gerAtlas, Color.white);
            Felt("LG_Ger_Canvas",      felt, detail, gerCanvas, Color.white);
            Felt("LG_Ger_Liner",       felt, detail, null, Hex("#CECDC8"));
            Felt("LG_Ger_Felt",        felt, detail, null, Hex("#C5C2BA"));
            Felt("LG_Ger_Strap",       felt, detail, null, Hex("#353838"));
            Felt("LG_Ger_Metal",       felt, detail, null, Hex("#999793"));   // wool too: no metallic
            var glass = Make("LG_Ger_Glass", lit, null, Hex("#C4CED7", 0.28f), 0f, 0.90f);
            MakeTransparentBothSides(glass);

            AssetDatabase.SaveAssets();

            // Explicit per-slot remaps on both models, then reimport.
            foreach (var path in new[] { GerModel, FurnModel })
            {
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null) { Debug.LogWarning("[LivingGer] Model not found: " + path); continue; }
                var slots = new HashSet<string>();
                foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>()) slots.Add(m.name);
                foreach (var kv in mi.GetExternalObjectMap()) if (kv.Key.type == typeof(Material)) slots.Add(kv.Key.name);
                foreach (var slot in slots)
                {
                    if (!LivingGerMaterials.SlotToMaterial.TryGetValue(slot, out var matName))
                    { Debug.LogWarning($"[LivingGer] {System.IO.Path.GetFileName(path)}: no LG_ material for slot '{slot}'."); continue; }
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + matName + ".mat");
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
                }
                mi.SaveAndReimport();
                Debug.Log($"[LivingGer] Remapped {slots.Count} material slots on {System.IO.Path.GetFileName(path)}: " + string.Join(", ", slots.OrderBy(s => s)));
            }
        }

        static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + n + ".png");

        static Color Hex(string hex, float a = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out var c); c.a = a; return c;
        }

        static Material Make(string name, Shader shader, Texture2D baseMap, Color color, float metallic, float smoothness,
                             Texture2D normal = null, float normalScale = 1f, bool emission = false)
        {
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader) { name = name }; AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetFloat("_WorkflowMode", 1f);      // Metallic
            m.SetFloat("_Surface", 0f);           // Opaque
            m.SetFloat("_Cull", 2f);
            m.SetTexture("_BaseMap", baseMap);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", normalScale);
            if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            m.SetColor("_EmissionColor", Color.black);
            if (emission) m.EnableKeyword("_EMISSION"); else m.DisableKeyword("_EMISSION");
            m.globalIlluminationFlags = emission ? MaterialGlobalIlluminationFlags.RealtimeEmissive
                                                 : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            m.SetOverrideTag("RenderType", "Opaque");
            m.renderQueue = -1;
            m.SetFloat("_SrcBlend", 1f); m.SetFloat("_DstBlend", 0f);
            m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", 0f);
            m.SetFloat("_ZWrite", 1f);
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// A LivingGer/Felt material: all properties reset to the shader defaults (so nothing carries
        /// over from an earlier URP/Lit setup), then Felt Detail + Wool Colour + Tint. Keeps the asset
        /// (and its GUID), so the FBX remaps and scene references stay intact.
        /// </summary>
        public static Material Felt(string name, Shader felt, Texture2D detail, Texture2D wool, Color tint, string dir = null)
        {
            string path = (dir ?? MatDir) + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(felt) { name = name }; AssetDatabase.CreateAsset(m, path); }
            var defaults = new Material(felt);
            m.shader = felt;
            m.CopyPropertiesFromMaterial(defaults);
            Object.DestroyImmediate(defaults);
            m.shaderKeywords = new string[0];
            m.SetTexture("_FeltDetail", detail);
            m.SetTexture("_BaseMap", wool);
            m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureOffset("_BaseMap", Vector2.zero);
            m.SetColor("_BaseColor", tint);
            m.SetColor("_EmissionColor", Color.black);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;   // hover glow only
            m.renderQueue = -1;
            m.enableInstancing = false;   // SRP Batcher handles it
            EditorUtility.SetDirty(m);
            return m;
        }

        static void MakeTransparentBothSides(Material m)
        {
            m.SetFloat("_Surface", 1f);   // Transparent
            m.SetFloat("_Blend", 0f);     // Alpha
            m.SetFloat("_Cull", 0f);      // Render Face: Both
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
        }

        // =====================================================================
        // 2. Prefabs
        // =====================================================================

        static readonly Dictionary<string, string> Titles = new Dictionary<string, string>
        {
            { "F_Stove", "Stove" }, { "F_FuelBox", "Fuel box (argal)" }, { "F_Altar", "Altar" },
            { "F_Avdar_L", "Chest (avdar)" }, { "F_Avdar_R", "Chest (avdar)" }, { "F_PhotoFrame", "Family photo" },
            { "F_Bed_W", "Bed" }, { "F_Bed_E", "Bed" }, { "F_Table", "Table" },
            { "F_Stool_1", "Stool" }, { "F_Stool_2", "Stool" }, { "F_Stool_3", "Stool" },
            { "F_Cupboard", "Cupboard" }, { "F_WaterBarrel", "Water barrel" }, { "F_Washstand", "Washstand" },
            { "F_Saddle", "Saddle" }, { "F_AiragSack", "Airag sack (khukhuur)" }, { "F_MorinKhuur", "Morin khuur" },
            { "F_Deel", "Deel" }, { "F_Rug_Center", "Felt rug" }, { "F_Rug_N", "Felt rug" }, { "F_TeaSet", "Tea set" },
        };

        [MenuItem("Tools/Living Ger/2. Build Prefabs")]
        public static void BuildPrefabs()
        {
            EnsureFolder(PrefabDir.TrimEnd('/'));
            int layer = EnsureLayer(FurnitureLayerName);
            if (layer < 0) return;

            // --- Furniture variant ---
            EnsureVariant(FurnModel, FurnPrefab);
            var furn = PrefabUtility.LoadPrefabContents(FurnPrefab);
            int pieces = 0;
            foreach (Transform piece in furn.transform)
            {
                if (!piece.name.StartsWith("F_")) continue;
                pieces++;
                var box = GetOrAdd<BoxCollider>(piece);
                var b = LocalMeshBounds(piece);
                box.center = b.center; box.size = b.size;
                piece.gameObject.layer = layer;

                var info = GetOrAdd<FurnitureInfo>(piece);
                if (string.IsNullOrEmpty(info.title) && Titles.TryGetValue(piece.name, out var title)) info.title = title;
                if (string.IsNullOrEmpty(info.body)) info.body = "TODO";
                info.AutoAssignAnchor();
                if (info.anchor == null) Debug.LogWarning("[LivingGer] No Info_ child under " + piece.name);
            }
            SetStatic(furn.transform, doorParts: null);
            PrefabUtility.SaveAsPrefabAsset(furn, FurnPrefab);
            PrefabUtility.UnloadPrefabContents(furn);

            // --- Ger variant ---
            EnsureVariant(GerModel, GerPrefab);
            var ger = PrefabUtility.LoadPrefabContents(GerPrefab);
            AddMeshCollider(ger.transform, "GER_Floor");
            AddMeshCollider(ger.transform, "GER_Liner");
            var leaf = FindDeep(ger.transform, "GER_Door_Leaf");
            if (leaf != null)
            {
                var box = GetOrAdd<BoxCollider>(leaf);
                var b = LocalMeshBounds(leaf, includeChildren: false);
                box.center = b.center; box.size = b.size;

                // Pointer + trigger opens/closes it. Kinematic body so the swinging collider is a proper mover.
                foreach (var t in leaf.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                var door = GetOrAdd<GerDoor>(leaf);
                door.OpenAngle = OutwardSwing(ger.transform, leaf, b.center);
                var rb = GetOrAdd<Rigidbody>(leaf);
                rb.isKinematic = true; rb.useGravity = false;
            }
            else Debug.LogWarning("[LivingGer] GER_Door_Leaf not found.");
            SetStatic(ger.transform, doorParts: leaf);
            PrefabUtility.SaveAsPrefabAsset(ger, GerPrefab);
            PrefabUtility.UnloadPrefabContents(ger);

            BuildPopupPrefab();
            AssetDatabase.SaveAssets();
            Debug.Log($"[LivingGer] Prefabs built: {pieces} furniture pieces on layer '{FurnitureLayerName}' ({layer}).");
        }

        static void EnsureVariant(string modelPath, string prefabPath)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) return;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);   // instance of a model â†’ Prefab Variant
            Object.DestroyImmediate(inst);
        }

        /// <summary>+100 or −100: whichever swing moves the leaf toward +Z (out of the door).</summary>
        static float OutwardSwing(Transform gerRoot, Transform leaf, Vector3 leafLocalCenter)
        {
            Vector3 PosFor(float a)
            {
                var m = gerRoot.worldToLocalMatrix * Matrix4x4.TRS(leaf.position, leaf.rotation * Quaternion.Euler(0f, a, 0f), leaf.lossyScale);
                return m.MultiplyPoint3x4(leafLocalCenter);
            }
            return PosFor(100f).z >= PosFor(-100f).z ? 100f : -100f;
        }

        static void AddMeshCollider(Transform root, string name)
        {
            var t = FindDeep(root, name);
            if (t == null) { Debug.LogWarning("[LivingGer] " + name + " not found."); return; }
            var mc = GetOrAdd<MeshCollider>(t);
            var mf = t.GetComponent<MeshFilter>(); mc.sharedMesh = mf != null ? mf.sharedMesh : null;
            mc.convex = false;
        }

        // Batching Static + Occludee Static + Contribute GI (baked lighting, 4x lightmap scale).
        // The door leaf (and its knob) only get Occludee Static so it can still swing open (lit by
        // light probes), and the toono glass stays out of the bake so sun comes through the crown.
        static void SetStatic(Transform root, Transform doorParts)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                bool door = doorParts != null && (t == doorParts || t.IsChildOf(doorParts));
                bool baked = !door && t.name != "GER_Toono_Glass";
                var flags = door ? StaticEditorFlags.OccludeeStatic
                                 : StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;
                if (baked) flags |= StaticEditorFlags.ContributeGI;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
                var r = t.GetComponent<MeshRenderer>();
                if (baked && r != null)
                {
                    var so = new SerializedObject(r);
                    so.FindProperty("m_ScaleInLightmap").floatValue = 4f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        /// <summary>Bounds of a piece's meshes in its own local space (excluding Info_ empties).</summary>
        static Bounds LocalMeshBounds(Transform piece, bool includeChildren = true)
        {
            var filters = includeChildren ? piece.GetComponentsInChildren<MeshFilter>(true)
                                          : piece.GetComponents<MeshFilter>();
            bool any = false; var result = new Bounds();
            foreach (var mf in filters)
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var toLocal = piece.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = toLocal.MultiplyPoint3x4(corner);
                    if (!any) { result = new Bounds(p, Vector3.zero); any = true; } else result.Encapsulate(p);
                }
            }
            return result;
        }

        static void BuildPopupPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PopupPrefab) != null) return;  // keep user edits

            var root = new GameObject("FurniturePopup", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = new Vector2(450f, 280f);        // 0.45 Ã— 0.28 m at scale 0.001
            rt.localScale = Vector3.one * 0.001f;
            rt.pivot = new Vector2(0.5f, 0f);              // bottom edge sits on the anchor
            root.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;

            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(root.transform, false);
            Stretch((RectTransform)bg.transform, 0f);
            var img = bg.GetComponent<Image>();
            img.color = new Color(0.10f, 0.08f, 0.06f, 0.85f);
            img.raycastTarget = false;

            var title = MakeText(root.transform, "Title", 34f, FontStyles.Bold, new Vector2(0f, 0.72f), new Vector2(1f, 1f));
            var body = MakeText(root.transform, "Body", 22f, FontStyles.Normal, new Vector2(0f, 0f), new Vector2(1f, 0.72f));
            title.alignment = TextAlignmentOptions.Center;
            body.alignment = TextAlignmentOptions.TopLeft;
            title.text = "Title"; body.text = "Body";

            var popup = root.AddComponent<FurniturePopup>();
            var so = new SerializedObject(popup);
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("bodyText").objectReferenceValue = body;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PopupPrefab);
            Object.DestroyImmediate(root);
        }

        static TextMeshProUGUI MakeText(Transform parent, string name, float size, FontStyles style, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = new Vector2(24f, 16f); rt.offsetMax = new Vector2(-24f, -12f);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.fontSize = size; t.fontStyle = style; t.color = new Color(0.98f, 0.95f, 0.88f);
            t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        static void Stretch(RectTransform rt, float pad)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad); rt.offsetMax = new Vector2(-pad, -pad);
        }

        // =====================================================================
        // 3. Place in scene
        // =====================================================================

        /// <summary>Menu: rebuild Ger_Living where it already is; else place it at the selected object
        /// (its position and Y rotation = door direction), else at the Scene view pivot.</summary>
        [MenuItem("Tools/Living Ger/3. Place In Scene")]
        public static void PlaceInSceneMenu()
        {
            var existing = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "Ger_Living");
            if (existing != null) { PlaceInScene(existing.transform.position, existing.transform.eulerAngles.y); return; }
            var sel = Selection.activeTransform;
            if (sel != null) { PlaceInScene(sel.position, sel.eulerAngles.y); return; }
            var sv = SceneView.lastActiveSceneView;
            PlaceInScene(sv != null ? sv.pivot : Vector3.zero, 0f);
        }

        /// <summary>Creates (or rebuilds) Ger_Living at a world position with its door (+Z) facing yaw.</summary>
        public static GameObject PlaceInScene(Vector3 position, float yawDegrees)
        {
            var gerAsset = AssetDatabase.LoadAssetAtPath<GameObject>(GerPrefab);
            var furnAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FurnPrefab);
            if (gerAsset == null || furnAsset == null) { Debug.LogError("[LivingGer] Run 2. Build Prefabs first."); return null; }

            var scene = EditorSceneManager.GetActiveScene();
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Ger_Living");
            if (root == null) { root = new GameObject("Ger_Living"); Undo.RegisterCreatedObjectUndo(root, "Place Living Ger"); }
            else for (int i = root.transform.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(root.transform.GetChild(i).gameObject);

            Undo.RecordObject(root.transform, "Place Living Ger");
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
            root.transform.localScale = Vector3.one;

            var gerInst = (GameObject)PrefabUtility.InstantiatePrefab(gerAsset, root.transform);
            gerInst.name = "LivingGer_Ger";
            var furnInst = (GameObject)PrefabUtility.InstantiatePrefab(furnAsset, root.transform);
            furnInst.name = "Furniture";
            foreach (var t in new[] { gerInst.transform, furnInst.transform })
            { t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one; }

            // Light probes inside the ger (only take effect once lighting is generated).
            var probes = new GameObject("LivingGer_LightProbes", typeof(LightProbeGroup));
            probes.transform.SetParent(root.transform, false);
            var pts = new List<Vector3>();
            foreach (float h in new[] { 0.14f + 0.5f, 0.14f + 1.5f })
            {
                pts.Add(new Vector3(0f, h, 0f));
                foreach (var ring in new[] { (r: 1.2f, n: 6), (r: 2.5f, n: 12) })
                    for (int i = 0; i < ring.n; i++)
                    {
                        float a = i * Mathf.PI * 2f / ring.n;
                        pts.Add(new Vector3(Mathf.Sin(a) * ring.r, h, Mathf.Cos(a) * ring.r));
                    }
            }
            probes.GetComponent<LightProbeGroup>().probePositions = pts.ToArray();

            EnsurePointer();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[LivingGer] Ger_Living placed at {position} facing {yawDegrees}Â°.");
            return root;
        }

        static void EnsurePointer()
        {
            var pointer = Object.FindAnyObjectByType<FurniturePointer>(FindObjectsInactive.Include);
            if (pointer == null)
            {
                var go = new GameObject("FurniturePointer");
                Undo.RegisterCreatedObjectUndo(go, "Add FurniturePointer");
                pointer = go.AddComponent<FurniturePointer>();
            }

            // Same anchors as the existing OVRUIPointer, else the rig's controller anchors.
            Transform right = null, left = null, head = null;
            var ui = Object.FindAnyObjectByType<OVRUIPointer>(FindObjectsInactive.Include);
            if (ui != null)
            {
                var uso = new SerializedObject(ui);
                right = uso.FindProperty("rightAnchor").objectReferenceValue as Transform;
                left = uso.FindProperty("leftAnchor").objectReferenceValue as Transform;
            }
            var rig = Object.FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
            if (rig != null)
            {
                if (right == null) right = rig.rightControllerAnchor;
                if (left == null) left = rig.leftControllerAnchor;
                head = rig.centerEyeAnchor;
            }

            var so = new SerializedObject(pointer);
            so.FindProperty("rightAnchor").objectReferenceValue = right;
            so.FindProperty("leftAnchor").objectReferenceValue = left;
            so.FindProperty("head").objectReferenceValue = head;
            so.FindProperty("furnitureLayer").intValue = LayerMask.GetMask(FurnitureLayerName);
            so.FindProperty("popup").objectReferenceValue = AssetDatabase.LoadAssetAtPath<FurniturePopup>(PopupPrefab);
            so.ApplyModifiedProperties();
        }

        // =====================================================================
        // 4. Verify
        // =====================================================================

        static readonly (string name, Vector3 pos, float rotY)[] Expected =
        {
            ("F_Stove", new Vector3(0f, 0.140f, 0f), 0f), ("F_FuelBox", new Vector3(0f, 0.140f, 0.630f), 180f),
            ("F_Altar", new Vector3(0f, 0.140f, -2.669f), 0f), ("F_Avdar_L", new Vector3(0.868f, 0.140f, -2.450f), 340.5f),
            ("F_Avdar_R", new Vector3(-0.868f, 0.140f, -2.450f), 19.5f), ("F_PhotoFrame", new Vector3(0.904f, 0.840f, -2.554f), 340.5f),
            ("F_MorinKhuur", new Vector3(1.624f, 0.140f, -2.236f), 324f), ("F_Deel", new Vector3(2.088f, 0.140f, -1.752f), 310f),
            ("F_Bed_W", new Vector3(2.298f, 0.140f, 0f), 270f), ("F_Saddle", new Vector3(1.899f, 0.140f, 1.771f), 227f),
            ("F_AiragSack", new Vector3(0.982f, 0.140f, 2.430f), 202f), ("F_Bed_E", new Vector3(-2.298f, 0.140f, 0f), 90f),
            ("F_Cupboard", new Vector3(-2.155f, 0.140f, 1.509f), 125f), ("F_WaterBarrel", new Vector3(-1.568f, 0.140f, 2.158f), 144f),
            ("F_Washstand", new Vector3(-0.937f, 0.140f, 2.507f), 159.5f), ("F_Rug_N", new Vector3(0f, 0.140f, -1.525f), 0f),
            ("F_Rug_Center", new Vector3(0f, 0.140f, 1.550f), 0f), ("F_Table", new Vector3(0f, 0.150f, -1.450f), 0f),
            ("F_Stool_1", new Vector3(0.720f, 0.150f, -1.400f), 270f), ("F_Stool_2", new Vector3(-0.720f, 0.150f, -1.400f), 90f),
            ("F_Stool_3", new Vector3(0f, 0.150f, -1.930f), 180f), ("F_TeaSet", new Vector3(0f, 0.500f, -1.450f), 0f),
        };

        static readonly string[][] TouchingPairs =
        {
            new[] { "F_PhotoFrame", "F_Avdar_L" }, new[] { "F_TeaSet", "F_Table" }, new[] { "F_Table", "F_Rug_N" },
            new[] { "F_Stool_1", "F_Rug_N" }, new[] { "F_Stool_2", "F_Rug_N" }, new[] { "F_Stool_3", "F_Rug_N" },
        };

        [MenuItem("Tools/Living Ger/4. Verify")]
        public static string Verify()
        {
            var sb = new StringBuilder("[LivingGer] VERIFY REPORT\n");
            int fails = 0;
            void Line(bool ok, string msg) { if (!ok) fails++; sb.AppendLine((ok ? "  PASS  " : "  FAIL  ") + msg); }
            void Note(string msg) => sb.AppendLine("  INFO  " + msg);

            var root = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "Ger_Living");
            if (root == null) { Debug.LogError("[LivingGer] Ger_Living not found in the active scene."); return "no Ger_Living"; }
            var furn = root.transform.Find("Furniture");
            var ger = root.transform.Find("LivingGer_Ger");
            if (furn == null || ger == null) { Debug.LogError("[LivingGer] Furniture or LivingGer_Ger missing under Ger_Living."); return "missing children"; }
            Physics.SyncTransforms();
            int furnLayer = LayerMask.NameToLayer(FurnitureLayerName);

            Note($"Ger_Living pos={root.transform.position:F3} rotY={root.transform.eulerAngles.y:F1} lossyScale={root.transform.lossyScale:F3}");
            Line(Approx(furn.lossyScale, Vector3.one, 1e-4f), $"Furniture world scale {furn.lossyScale:F4}");

            // 1. Furniture pieces
            sb.AppendLine("1. Furniture pieces");
            var pieces = furn.Cast<Transform>().Where(t => t.name.StartsWith("F_")).ToList();
            Line(pieces.Count == 22, $"{pieces.Count} F_* children (expected 22)");
            foreach (var p in pieces)
            {
                var problems = new List<string>();
                int infos = p.Cast<Transform>().Count(c => c.name.StartsWith("Info_F_"));
                if (infos != 1) problems.Add($"{infos} Info_F_ children");
                var mr = p.GetComponent<MeshRenderer>();
                if (mr == null) problems.Add("no MeshRenderer");
                else if (mr.sharedMaterials.Any(m => m == null || !m.name.StartsWith("LG_"))) problems.Add("non-LG material: " + string.Join(",", mr.sharedMaterials.Select(m => m ? m.name : "null")));
                if (p.GetComponent<BoxCollider>() == null) problems.Add("no BoxCollider");
                if (p.gameObject.layer != furnLayer) problems.Add("layer " + LayerMask.LayerToName(p.gameObject.layer));
                var fi = p.GetComponent<FurnitureInfo>();
                if (fi == null) problems.Add("no FurnitureInfo"); else if (fi.anchor == null) problems.Add("FurnitureInfo has no anchor");
                Line(problems.Count == 0, p.name + (problems.Count == 0 ? "" : ": " + string.Join("; ", problems)));
            }

            // 2. Ger
            sb.AppendLine("2. Ger");
            int direct = ger.Cast<Transform>().Count(t => t.name.StartsWith("GER_") && t.GetComponent<MeshFilter>() != null);
            var gerRenderers = ger.GetComponentsInChildren<Renderer>(true);
            int allGer = gerRenderers.Count(r => r.name.StartsWith("GER_"));
            Line(direct == 30 || direct == 31, $"{direct} GER_* meshes directly under LivingGer_Ger (expected 30, or 31 once Set Up Ger Cover has split the canvas); {allGer} GER_* renderers in total incl. children");
            var badGer = gerRenderers.Where(r => r.sharedMaterials.Any(m => m == null || !m.name.StartsWith("LG_Ger_"))).Select(r => r.name).ToList();
            Line(badGer.Count == 0, "every ger renderer uses only LG_Ger_* materials" + (badGer.Count > 0 ? ": bad on " + string.Join(", ", badGer) : ""));

            // 2b. Felt shader on every LG_* material except the toono glass
            var feltShader = Shader.Find("LivingGer/Felt");
            Line(feltShader != null && !ShaderUtil.ShaderHasError(feltShader), "LivingGer/Felt shader present, no compile errors");
            var notFelt = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Material LG_", new[] { MatDir.TrimEnd('/') }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null || mat.name == "LG_Ger_Glass") continue;
                var det = mat.HasProperty("_FeltDetail") ? mat.GetTexture("_FeltDetail") : null;
                if (mat.shader != feltShader || det == null || det.name != "T_Felt_Detail") notFelt.Add(mat.name);
            }
            Line(notFelt.Count == 0, "every LG_* material (not glass) uses LivingGer/Felt with T_Felt_Detail" + (notFelt.Count > 0 ? ": bad " + string.Join(", ", notFelt) : ""));

            // 3. Transforms
            sb.AppendLine("3. Local transforms under Furniture");
            foreach (var e in Expected)
            {
                var p = furn.Find(e.name);
                if (p == null) { Line(false, e.name + " missing"); continue; }
                var eul = p.localEulerAngles;
                float dPos = Vector3.Distance(p.localPosition, e.pos);
                float dRot = Mathf.Abs(Mathf.DeltaAngle(eul.y, e.rotY));
                bool tilt = Mathf.Abs(Mathf.DeltaAngle(eul.x, 0f)) > 0.5f || Mathf.Abs(Mathf.DeltaAngle(eul.z, 0f)) > 0.5f;
                bool ok = dPos <= 0.01f && dRot <= 0.5f && !tilt && Approx(p.localScale, Vector3.one, 1e-4f);
                Line(ok, $"{e.name,-14} pos {p.localPosition:F3} (Î”{dPos:F3} m)  rot {eul:F1} (Î”Y {dRot:F1}Â°)  scale {p.localScale:F3}");
            }

            // 4. Alignment
            sb.AppendLine("4. Alignment");
            var stove = furn.Find("F_Stove"); var floor = FindDeep(ger, "GER_Floor");
            if (stove != null && floor != null)
            {
                float gap = stove.GetComponent<Renderer>().bounds.min.y - floor.GetComponent<Renderer>().bounds.max.y;
                Line(Mathf.Abs(gap) <= 0.01f, $"F_Stove bottom vs GER_Floor top: {gap * 100f:F1} cm");
            }
            var bw = FindDeep(ger, "GER_Bagana_W"); var be = FindDeep(ger, "GER_Bagana_E");
            if (bw != null && be != null && stove != null)
            {
                var mid = (bw.GetComponent<Renderer>().bounds.center + be.GetComponent<Renderer>().bounds.center) * 0.5f;
                var d = new Vector2(mid.x - stove.position.x, mid.z - stove.position.z).magnitude;
                Line(d <= 0.02f, $"bagana midpoint vs F_Stove (XZ): {d * 100f:F1} cm");
            }
            else Line(false, "GER_Bagana_W / GER_Bagana_E not found");
            var doorFrame = FindDeep(ger, "GER_Door_Frame");
            if (doorFrame != null)
            {
                float z = furn.InverseTransformPoint(doorFrame.GetComponent<Renderer>().bounds.center).z;
                Line(z > 0f, $"GER_Door_Frame on +Z side of Furniture (local z {z:F2})");
            }

            // 5. Piece vs piece
            sb.AppendLine("5. Piece collider overlaps (> 2 mm)");
            var cols = pieces.Select(p => p.GetComponent<BoxCollider>()).Where(c => c != null).ToList();
            int overlaps = 0;
            for (int i = 0; i < cols.Count; i++)
                for (int j = i + 1; j < cols.Count; j++)
                {
                    if (!Physics.ComputePenetration(cols[i], cols[i].transform.position, cols[i].transform.rotation,
                                                    cols[j], cols[j].transform.position, cols[j].transform.rotation, out _, out float depth)) continue;
                    if (depth <= 0.002f) continue;
                    bool allowed = TouchingPairs.Any(pr => pr.Contains(cols[i].name) && pr.Contains(cols[j].name));
                    if (!allowed) overlaps++;
                    sb.AppendLine($"        {(allowed ? "ok (touch by design)" : "OVERLAP")}  {cols[i].name} / {cols[j].name}: {depth * 1000f:F1} mm");
                }
            Line(overlaps == 0, $"{overlaps} unexpected piece overlaps");

            // 6. Pieces vs ger colliders, and radius
            sb.AppendLine("6. Pieces vs ger colliders / radius");
            var gerCols = ger.GetComponentsInChildren<Collider>(true);
            int gerHits = 0;
            foreach (var c in cols)
                foreach (var g in gerCols)
                {
                    if (!Physics.ComputePenetration(c, c.transform.position, c.transform.rotation,
                                                    g, g.transform.position, g.transform.rotation, out _, out float depth)) continue;
                    bool isFloor = g.name == "GER_Floor";
                    if (depth <= 0.002f || (isFloor && depth <= 0.02f)) continue;
                    gerHits++;
                    sb.AppendLine($"        HIT  {c.name} / {g.name}: {depth * 1000f:F1} mm");
                }
            Line(gerHits == 0, $"{gerHits} piece/ger collider intersections (resting on the floor ignored)");
            var centre = furn.position; float worst = 0f; string worstName = "";
            foreach (var c in cols)
                foreach (var corner in BoxCorners(c))
                {
                    float r = new Vector2(corner.x - centre.x, corner.z - centre.z).magnitude;
                    if (r > worst) { worst = r; worstName = c.name; }
                }
            Line(worst <= 2.90f + 0.005f, $"max piece XZ distance from centre {worst:F3} m ({worstName}); limit 2.90 m (collider corners)");

            // 7. Triangles
            sb.AppendLine("7. Triangle totals");
            Note($"furniture {Tris(furn):N0} triangles (expected ~29k, felt version), ger {Tris(ger):N0} (expected ~66k)");

            // 8. Raycasts and pop-up
            sb.AppendLine("8. Raycast from ger centre at 1.6 m");
            var origin = furn.position + Vector3.up * 1.6f;
            var popupAsset = AssetDatabase.LoadAssetAtPath<FurniturePopup>(PopupPrefab);
            var popup = popupAsset != null ? Object.Instantiate(popupAsset) : null;
            int rayFails = 0;
            foreach (var c in cols)
            {
                var target = c.bounds.center;
                var dir = (target - origin).normalized;
                string res;
                if (Physics.Raycast(origin, dir, out var hit, 5f, 1 << furnLayer, QueryTriggerInteraction.Ignore))
                {
                    var info = hit.collider.GetComponentInParent<FurnitureInfo>();
                    bool same = hit.collider == c;
                    if (!same) rayFails++;
                    string pop = "";
                    if (same && popup != null && info != null)
                    {
                        popup.Show(info);
                        pop = Vector3.Distance(popup.transform.position, info.anchor.position) < 1e-4f ? ", pop-up at anchor" : ", pop-up NOT at anchor";
                    }
                    res = same ? "hit" + pop : "blocked by " + hit.collider.name;
                }
                else { res = "no hit"; rayFails++; }
                sb.AppendLine($"        {c.name,-14} {res}");
            }
            if (popup != null) Object.DestroyImmediate(popup.gameObject);
            Line(rayFails == 0, $"{cols.Count - rayFails}/{cols.Count} pieces hit directly from the centre");

            sb.AppendLine(fails == 0 ? "RESULT: all checks passed" : $"RESULT: {fails} check(s) failed");
            Debug.Log(sb.ToString());
            return sb.ToString();
        }

        [MenuItem("Tools/Living Ger/5. Capture Door View")]
        public static string CaptureDoorView()
        {
            var root = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "Ger_Living");
            if (root == null) return "no Ger_Living";
            string dir = System.IO.Path.GetFullPath("LivingGerVerify");
            System.IO.Directory.CreateDirectory(dir);
            string file = System.IO.Path.Combine(dir, "DoorView_to_Altar.png");

            var go = new GameObject("LivingGer_CaptureCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 75f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f;
            // Just inside the door at standing eye height, looking toward the altar (âˆ’Z).
            go.transform.position = root.transform.TransformPoint(new Vector3(0f, 0.14f + 1.55f, 2.55f));
            go.transform.rotation = root.transform.rotation * Quaternion.LookRotation(new Vector3(0f, -0.18f, -1f));
            var rt = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
            Debug.Log("[LivingGer] Door view saved: " + file);
            return file;
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        static IEnumerable<Vector3> BoxCorners(BoxCollider b)
        {
            var e = b.size * 0.5f;
            for (int i = 0; i < 8; i++)
                yield return b.transform.TransformPoint(b.center + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
        }

        static long Tris(Transform root)
        {
            long n = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null)
                    for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) n += mf.sharedMesh.GetIndexCount(s) / 3;
            return n;
        }

        static T GetOrAdd<T>(Component c) where T : Component { var x = c.GetComponent<T>(); return x != null ? x : c.gameObject.AddComponent<T>(); }

        static bool Approx(Vector3 a, Vector3 b, float tol) => (a - b).sqrMagnitude <= tol * tol;

        public static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        /// <summary>Adds the layer to the first empty user slot (8â€“31) if it doesn't exist yet.</summary>
        public static int EnsureLayer(string name)
        {
            int existing = LayerMask.NameToLayer(name);
            if (existing >= 0) return existing;
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 8; i < 32; i++)
            {
                var sp = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(sp.stringValue)) continue;
                sp.stringValue = name;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log($"[LivingGer] Added layer '{name}' in slot {i}.");
                return i;
            }
            Debug.LogError("[LivingGer] No empty user layer slot for " + name);
            return -1;
        }
    }
}
