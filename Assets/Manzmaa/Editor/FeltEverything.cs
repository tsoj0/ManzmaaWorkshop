using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Felt Everything: the whole world uses the same needle-felt material as the gers
    /// (the LivingGer/Felt shader with T_Felt_Detail):
    ///   1. removes the meadow grass tufts and flowers (terrain details),
    ///   2. converts every scene material to LivingGer/Felt, keeping its colour / texture
    ///      (sheep wool and bodies, wool piles, clouds, fences, pole and flags, sticks, rods, quilt,
    ///      basket, water bottle, hair cutter). Cut-out leaves / flags keep their cut-outs.
    ///      Left alone: the XR camera rig (hands, controllers, pointers), the station video screen,
    ///      the toono glass, UI / text / particles and the sky.
    ///   3. the ground: the Unity Terrain can't use a normal mesh shader, so it is covered by a felt
    ///      ground mesh ("FeltGround", 16 tiles, built from the terrain heights, watertight at tile
    ///      edges) with LivingGer/Felt and a colour map of the mint / butter-yellow ground. The Terrain
    ///      stays for walking, colliders and the sheep NavMesh, but is no longer drawn.
    /// Re-bake the lighting afterwards. Safe to run again.
    /// </summary>
    public static class FeltEverything
    {
        const string FeltMatDir = "Assets/Manzmaa/Materials/Felt/";
        const string GroundDir = "Assets/Manzmaa/Art/FeltGround/";
        const int GroundGrid = 49;          // vertices per tile side (48 quads = ~1.04 m on a 50 m tile)
        const int ColourMapSize = 1024;

        static Shader FeltShader => Shader.Find("LivingGer/Felt");
        static Texture2D Detail => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LivingGer/Textures/T_Felt_Detail.png");

        [MenuItem("Tools/Manzmaa/Felt Everything")]
        public static string Run()
        {
            var log = new StringBuilder("[FeltEverything]\n");
            if (FeltShader == null || ShaderUtil.ShaderHasError(FeltShader) || Detail == null)
            { log.AppendLine("  LivingGer/Felt or T_Felt_Detail missing / broken: nothing changed."); Debug.LogError(log); return log.ToString(); }

            RemoveMeadow(log);
            ConvertMaterials(log);
            RepairMissingMaterials(log);
            ShornSheep(log);
            MatchBeatenWool(log);
            SkyLitClouds(log);
            KeepScaledFeltUnbatched(log);
            foreach (var path in new[] { "Assets/Manzmaa/Materials/FeltMaterial_Wool.mat", "Assets/Scenes/Materials/716139/716139_L.mat",
                                         "Assets/Materials/Material.004.mat", "Assets/Materials/Wool.mat" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                var c = m != null ? WoolColour(m.name) : null;
                if (m == null || !c.HasValue || !m.shader.name.StartsWith("LivingGer/Felt")) continue;
                m.SetColor("_BaseColor", c.Value);
                EditorUtility.SetDirty(m);
            }
            BuildGround(log);

            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            log.AppendLine("  now re-bake the lighting (Generate Lighting)");
            Debug.Log(log.ToString());
            return log.ToString();
        }

        // ------------------------------------------------------------------ 1. meadow

        static void RemoveMeadow(StringBuilder log)
        {
            int n = 0;
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include))
            {
                var td = t.terrainData;
                if (td.detailPrototypes.Length == 0) continue;
                Undo.RegisterCompleteObjectUndo(td, "Felt Everything");
                td.detailPrototypes = new DetailPrototype[0];
                EditorUtility.SetDirty(td);
                n++;
            }
            log.AppendLine($"  grass tufts + flowers removed from {n} terrain tiles");
        }

        // ------------------------------------------------------------------ 2. materials

        static bool Skip(Renderer r, Material m)
        {
            if (m == null) return true;
            var root = r.transform.root.name;
            if (root.StartsWith("[BuildingBlock]") || r.GetComponentInParent<OVRCameraRig>(true) != null) return true;   // XR rig
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer || r is SpriteRenderer) return true;
            if (r.GetComponent<TMPro.TMP_Text>() != null || r.GetComponentInParent<Canvas>(true) != null) return true;
            var sh = m.shader.name;
            if (sh.StartsWith("LivingGer/Felt")) return true;                 // already felt
            if (m.name == "SB_Screen" || m.name == "LG_Ger_Glass") return true; // video screen, toono glass
            if (sh.Contains("Unlit") || sh.StartsWith("UI/") || sh.StartsWith("GUI/") || sh.StartsWith("TextMeshPro")
                || sh.StartsWith("Skybox") || sh.Contains("Particle") || sh == "Manzmaa/DimSphere") return true;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return true;   // transparent
            return false;
        }

        static void ConvertMaterials(StringBuilder log)
        {
            if (!AssetDatabase.IsValidFolder(FeltMatDir.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/Manzmaa/Materials", "Felt");

            // Which materials, and the largest object scale they are drawn at (fibre size is in object space).
            var uses = new Dictionary<Material, float>();
            foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())
            {
                if (!r.gameObject.scene.IsValid()) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (Skip(r, m)) continue;
                    float s = r.transform.lossyScale.x;
                    if (!uses.TryGetValue(m, out var prev) || s > prev) uses[m] = s;
                }
            }

            var embeddedRemaps = new Dictionary<string, List<(string slot, Material mat)>>();
            foreach (var kv in uses)
            {
                var src = kv.Key;
                string path = AssetDatabase.GetAssetPath(src);
                bool embedded = !path.EndsWith(".mat");

                // what to keep from the old material
                Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : (src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null);
                Vector2 st = tex != null && src.HasProperty("_BaseMap") ? src.GetTextureScale("_BaseMap") : Vector2.one;
                Vector2 so = tex != null && src.HasProperty("_BaseMap") ? src.GetTextureOffset("_BaseMap") : Vector2.zero;
                if (src.shader.name.StartsWith("Manzmaa/") && src.HasProperty("_UseMap") && src.GetFloat("_UseMap") < 0.5f) tex = null;
                Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                bool clip = (src.HasProperty("_AlphaClip") && src.GetFloat("_AlphaClip") > 0.5f) || src.IsKeywordEnabled("_ALPHATEST_ON");
                float cutoff = src.HasProperty("_Cutoff") ? src.GetFloat("_Cutoff") : 0.5f;
                bool twoSided = src.HasProperty("_Cull") && src.GetFloat("_Cull") < 0.5f;
                Color? colourOverride = WoolColour(src.name);
                if (colourOverride.HasValue) col = colourOverride.Value;

                Material dst;
                if (embedded)
                {
                    // e.g. Hair_Cutter.fbx / Quilt.fbx: a felt material asset + an importer remap for the slot
                    dst = LivingGer.EditorTools.LivingGerTools.Felt("Felt_" + src.name, FeltShader, Detail, tex as Texture2D, col, FeltMatDir);
                    if (!embeddedRemaps.TryGetValue(path, out var list)) embeddedRemaps[path] = list = new List<(string, Material)>();
                    list.Add((src.name, dst));
                }
                else
                {
                    Undo.RecordObject(src, "Felt Everything");
                    dst = LivingGer.EditorTools.LivingGerTools.Felt(src.name, FeltShader, Detail, tex as Texture2D, col, Path.GetDirectoryName(path).Replace('\\', '/') + "/");
                }
                col.a = 1f;
                dst.SetColor("_BaseColor", new Color(col.r, col.g, col.b, 1f));
                if (tex != null) { dst.SetTextureScale("_BaseMap", st); dst.SetTextureOffset("_BaseMap", so); }
                dst.SetFloat("_Cull", twoSided ? 0f : 2f);
                dst.SetFloat("_AlphaClip", clip ? 1f : 0f);
                dst.SetFloat("_Cutoff", cutoff);
                if (clip)
                {
                    dst.EnableKeyword("_ALPHATEST_ON");
                    dst.SetOverrideTag("RenderType", "TransparentCutout");
                    dst.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                }
                // Fibres are sized per object unit: scale them down on hugely scaled objects (the clouds).
                float s = kv.Value;
                if (s > 5f)
                {
                    dst.SetFloat("_DetailTiles", 2f * s); dst.SetFloat("_MottleTiles", 0.35f * s);
                }
                EditorUtility.SetDirty(dst);
                log.AppendLine($"  {src.name,-28} -> {dst.name} (LivingGer/Felt){(tex ? " tex " + tex.name : "")}{(clip ? " cut-out" : "")}{(twoSided ? " two-sided" : "")}{(s > 5f ? $" fibre x{s:F0}" : "")}");
            }

            foreach (var kv in embeddedRemaps)
            {
                var mi = AssetImporter.GetAtPath(kv.Key) as ModelImporter;
                if (mi == null) { log.AppendLine("  WARNING no ModelImporter for " + kv.Key); continue; }
                foreach (var (slot, mat) in kv.Value) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
                mi.SaveAndReimport();
                log.AppendLine($"  remapped {kv.Value.Count} slot(s) on {Path.GetFileName(kv.Key)}");
            }
        }

        /// <summary>
        /// Scene objects that pointed straight at a material built into their FBX (e.g. the hair cutter)
        /// lose it when the importer remaps that slot to a felt material: give every renderer with an
        /// empty slot the materials of the matching renderer (same mesh) in its model asset.
        /// </summary>
        static void RepairMissingMaterials(StringBuilder log)
        {
            int fixedCount = 0;
            foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())
            {
                if (!r.gameObject.scene.IsValid() || !r.sharedMaterials.Any(m => m == null)) continue;
                var mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null) continue;
                string path = AssetDatabase.GetAssetPath(mesh);
                if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) continue;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var src = model?.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x =>
                    (x is SkinnedMeshRenderer s2 ? s2.sharedMesh : x.GetComponent<MeshFilter>()?.sharedMesh) == mesh);
                if (src == null) continue;
                Undo.RecordObject(r, "Felt Everything");
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] == null && i < src.sharedMaterials.Length) mats[i] = src.sharedMaterials[i];
                r.sharedMaterials = mats;
                fixedCount++;
            }
            log.AppendLine($"  {fixedCount} renderer(s) with an empty material slot given their model's felt material");
        }

        /// <summary>
        /// The clouds hang 20+ m up but would take their light from the ground-level light probes, which
        /// are full of green-yellow bounce from the meadow (lime clouds). Light them by the sky ambient only.
        /// </summary>
        static void SkyLitClouds(StringBuilder log)
        {
            var clouds = GameObject.Find("cloudsculpt2_anim");
            if (clouds == null) return;
            int n = 0;
            foreach (var r in clouds.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(r, "Felt Everything");
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // no huge cloud shadows
                n++;
            }
            log.AppendLine($"  {n} clouds lit by the sky only (no ground light probes)");
        }

        /// <summary>
        /// WoolBeating fades the beaten wool's colour (material.color = the felt Tint) toward fluffyColor.
        /// Pure white there overrides the felt wool colour and clips in the sun ("glows"): end the fade at
        /// the wool pile's own felt colour instead.
        /// </summary>
        static void MatchBeatenWool(StringBuilder log)
        {
            var pile = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scenes/Materials/716139/716139_L.mat");
            if (pile == null || !pile.HasProperty("_BaseColor")) return;
            var c = pile.GetColor("_BaseColor"); c.a = 1f;
            int n = 0;
            foreach (var w in Resources.FindObjectsOfTypeAll<WoolBeating>())
            {
                if (!w.gameObject.scene.IsValid()) continue;
                Undo.RecordObject(w, "Felt Everything");
                w.fluffyColor = c;
                EditorUtility.SetDirty(w);
                n++;
            }
            log.AppendLine($"  {n} WoolBeating fluffy colour = felt wool colour");
        }

        /// <summary>
        /// The 5 shearable sheep: once the wool is cut off, their body should look clean and white, so
        /// their bodies get their own brighter felt with less mottling (the background sheep keep Material.004).
        /// </summary>
        static void ShornSheep(StringBuilder log)
        {
            var body = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Material.004.mat");
            if (body == null || !body.shader.name.StartsWith("LivingGer/Felt")) return;
            var shorn = LivingGer.EditorTools.LivingGerTools.Felt("Felt_Sheep_Shorn", FeltShader, Detail,
                body.GetTexture("_BaseMap") as Texture2D, Hex("#EEF1F5"), FeltMatDir);   // a touch cool: the warm sun turns it clean white
            shorn.SetFloat("_MottleContrast", 0.04f);   // clean: hardly any blotches
            shorn.SetFloat("_FibreContrast", 0.12f);    // fine, light fibres
            shorn.SetFloat("_FuzzWhiten", 0.6f);        // white edge glow
            EditorUtility.SetDirty(shorn);
            int n = 0;
            // shearable = a sheep that carries WoolPatch_* pieces
            var sheep = Resources.FindObjectsOfTypeAll<MeshRenderer>()
                .Where(r => r.gameObject.scene.IsValid() && r.name.StartsWith("WoolPatch") && r.GetComponentInParent<UnityEngine.AI.NavMeshAgent>(true) != null)
                .Select(r => r.GetComponentInParent<UnityEngine.AI.NavMeshAgent>(true).transform).Distinct();
            foreach (var sh in sheep)
            {
                foreach (var smr in sh.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.sharedMaterial != body && smr.sharedMaterial != shorn) continue;
                    Undo.RecordObject(smr, "Felt Everything");
                    smr.sharedMaterial = shorn;
                    n++;
                }
            }
            log.AppendLine($"  {n} shearable sheep bodies -> Felt_Sheep_Shorn (clean white)");
        }

        /// <summary>
        /// Static batching bakes meshes into world space at runtime, so the felt fibres (sized per object
        /// unit) would come out ~100x too fine on objects imported at 100x scale (fences, wool piles):
        /// keep every felt object scaled more than 5x out of static batching.
        /// </summary>
        static void KeepScaledFeltUnbatched(StringBuilder log)
        {
            int n = 0;
            foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>())
            {
                if (!r.gameObject.scene.IsValid() || r.transform.lossyScale.x <= 5f) continue;
                if (!r.sharedMaterials.Any(m => m != null && m.shader.name.StartsWith("LivingGer/Felt"))) continue;
                var f = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                if ((f & StaticEditorFlags.BatchingStatic) == 0) continue;
                Undo.RecordObject(r.gameObject, "Felt Everything");
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, f & ~StaticEditorFlags.BatchingStatic);
                n++;
            }
            log.AppendLine($"  {n} scaled felt object(s) taken out of static batching");
        }

        /// <summary>Wool colours (the old values were tuned for the WoolFiber shader's own lighting).</summary>
        static Color? WoolColour(string name)
        {
            switch (name)
            {
                // Slightly cool greys around 0.73: the warm sun turns them into clean cream (neutral wool read
                // peach), and brighter clips to flat white under the outdoor sun.
                case "FeltMaterial_Wool": return Hex("#BABCBD");   // shearable wool patches
                case "716139_L": return Hex("#B2B4B7");            // beaten wool piles (face straight up into the sun)
                case "Material.004": return Hex("#BDBFC1");        // sheep bodies: the texture has the colours
                case "Wool": return Hex("#D9DADC");                // clouds: below white so their shape shows
            }
            return null;
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        // ------------------------------------------------------------------ 3. ground

        static void BuildGround(StringBuilder log)
        {
            var terrains = Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude)
                .OrderBy(t => t.transform.position.x).ThenBy(t => t.transform.position.z).ToArray();
            if (terrains.Length == 0) { log.AppendLine("  no terrain"); return; }
            if (!AssetDatabase.IsValidFolder(GroundDir.TrimEnd('/'))) AssetDatabase.CreateFolder("Assets/Manzmaa/Art", "FeltGround");

            // World extents of the whole terrain
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (var t in terrains)
            {
                var p = t.transform.position; var s = t.terrainData.size;
                minX = Mathf.Min(minX, p.x); minZ = Mathf.Min(minZ, p.z); maxX = Mathf.Max(maxX, p.x + s.x); maxZ = Mathf.Max(maxZ, p.z + s.z);
            }

            // One consistent height function, so neighbouring tiles share identical edge vertices.
            float H(float x, float z)
            {
                foreach (var t in terrains)
                {
                    var p = t.transform.position; var s = t.terrainData.size;
                    if (x >= p.x - 1e-3f && x <= p.x + s.x + 1e-3f && z >= p.z - 1e-3f && z <= p.z + s.z + 1e-3f)
                        return t.SampleHeight(new Vector3(x, 0f, z)) + p.y;
                }
                return 0f;
            }

            // Colour map from the terrain's felt layers (mint meadow, butter-yellow hills)
            var colourMap = BakeColourMap(terrains, minX, minZ, maxX, maxZ);
            var mat = LivingGer.EditorTools.LivingGerTools.Felt("Ground_Felt", FeltShader, Detail, colourMap, new Color(0.82f, 0.82f, 0.82f), GroundDir);
            // Outdoors the ground is seen almost entirely at grazing angles, where the edge glow ("fuzz")
            // is strongest: at the default 0.6 the whole meadow washes out to white. Keep a hint of it.
            mat.SetFloat("_FuzzStrength", 0.12f);
            // The bright mint ground bounced as much light up onto the sheep's bellies as the sky gives
            // their backs: let it bounce less (only affects the light bake, not how the ground looks).
            mat.SetFloat("_GIAlbedoScale", 0.4f);
            // VR comfort: a big ground with busy, high-contrast fibres and blotches "crawls" when the
            // head moves. Keep the felt calm on the ground (the shader also fades fibres with distance).
            mat.SetFloat("_FibreContrast", 0.12f);
            mat.SetFloat("_FibreNormal", 0.4f);
            mat.SetFloat("_MottleContrast", 0.07f);

            var root = GameObject.Find("FeltGround");
            if (root == null) { root = new GameObject("FeltGround"); Undo.RegisterCreatedObjectUndo(root, "Felt Everything"); }
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;

            long tris = 0;
            for (int i = 0; i < terrains.Length; i++)
            {
                var t = terrains[i];
                var p = t.transform.position; var size = t.terrainData.size;
                string name = $"Ground_{i:00}";
                var mesh = new Mesh { name = name };
                int n = GroundGrid;
                var v = new Vector3[n * n]; var nr = new Vector3[n * n]; var uv = new Vector2[n * n]; var uv2 = new Vector2[n * n];
                for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    float wx = p.x + size.x * x / (n - 1), wz = p.z + size.z * z / (n - 1);
                    int k = z * n + x;
                    v[k] = new Vector3(wx, H(wx, wz), wz);                       // world space (root at origin)
                    float e = 0.5f;
                    nr[k] = new Vector3(H(wx - e, wz) - H(wx + e, wz), 2f * e, H(wx, wz - e) - H(wx, wz + e)).normalized;
                    uv[k] = new Vector2((wx - minX) / (maxX - minX), (wz - minZ) / (maxZ - minZ));   // colour map
                    uv2[k] = new Vector2((float)x / (n - 1), (float)z / (n - 1));                    // lightmap
                }
                var tri = new int[(n - 1) * (n - 1) * 6]; int ti = 0;
                for (int z = 0; z < n - 1; z++)
                for (int x = 0; x < n - 1; x++)
                {
                    int a = z * n + x, b = a + 1, c = a + n, d = c + 1;
                    tri[ti++] = a; tri[ti++] = c; tri[ti++] = b;
                    tri[ti++] = b; tri[ti++] = c; tri[ti++] = d;
                }
                mesh.vertices = v; mesh.normals = nr; mesh.uv = uv; mesh.uv2 = uv2; mesh.triangles = tri;
                mesh.RecalculateBounds();
                tris += tri.Length / 3;

                string meshPath = GroundDir + name + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (existing != null) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
                else AssetDatabase.CreateAsset(mesh, meshPath);

                var tile = root.transform.Find(name);
                if (tile == null) { tile = new GameObject(name).transform; tile.SetParent(root.transform, false); }
                tile.localPosition = Vector3.zero; tile.localRotation = Quaternion.identity; tile.localScale = Vector3.one;
                var mf = tile.GetComponent<MeshFilter>(); if (mf == null) mf = tile.gameObject.AddComponent<MeshFilter>();
                var mr = tile.GetComponent<MeshRenderer>(); if (mr == null) mr = tile.gameObject.AddComponent<MeshRenderer>();
                mf.sharedMesh = mesh;
                mr.sharedMaterial = mat;
                mr.receiveGI = ReceiveGI.Lightmaps;
                GameObjectUtility.SetStaticEditorFlags(tile.gameObject,
                    StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

                // The terrain itself: still there for colliders / NavMesh / heights, but not drawn or baked.
                Undo.RecordObject(t, "Felt Everything");
                t.drawHeightmap = false;
                t.drawTreesAndFoliage = false;
                var f = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, f & ~StaticEditorFlags.ContributeGI);
            }
            log.AppendLine($"  felt ground: {terrains.Length} tiles, {tris:N0} triangles, material Ground_Felt (LivingGer/Felt); terrain hidden, colliders kept");
            OuthousePits.CutGround(log);   // the rebuilt ground must open up again over the outhouse pits
        }

        static Texture2D BakeColourMap(Terrain[] terrains, float minX, float minZ, float maxX, float maxZ)
        {
            int N = ColourMapSize;
            var px = new Color32[N * N];
            var mint = FeltGround.MeadowColour; var butter = FeltGround.HillColour;
            var cache = new Dictionary<Terrain, float[,,]>();
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float wx = minX + (x + 0.5f) / N * (maxX - minX), wz = minZ + (y + 0.5f) / N * (maxZ - minZ);
                float yellow = 0f;
                foreach (var t in terrains)
                {
                    var p = t.transform.position; var s = t.terrainData.size;
                    if (wx < p.x || wx > p.x + s.x || wz < p.z || wz > p.z + s.z) continue;
                    var td = t.terrainData;
                    if (td.alphamapLayers < 2) break;
                    if (!cache.TryGetValue(t, out var a)) cache[t] = a = td.GetAlphamaps(0, 0, td.alphamapWidth, td.alphamapHeight);
                    int ax = Mathf.Clamp((int)((wx - p.x) / s.x * td.alphamapWidth), 0, td.alphamapWidth - 1);
                    int az = Mathf.Clamp((int)((wz - p.z) / s.z * td.alphamapHeight), 0, td.alphamapHeight - 1);
                    yellow = a[az, ax, 1];
                    break;
                }
                px[y * N + x] = Color.Lerp(mint, butter, yellow);
            }
            FeltGroundPaint.Paint(px, N, minX, minZ, maxX, maxZ);   // dirt, straw, paths, pebbly shore
            var tex = new Texture2D(N, N, TextureFormat.RGB24, false);
            tex.SetPixels32(px); tex.Apply();
            string path = GroundDir + "T_Ground_Felt_Colour.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.sRGBTexture = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 2; ti.maxTextureSize = N;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            { name = "Android", overridden = true, maxTextureSize = N, format = TextureImporterFormat.ASTC_6x6 });
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
