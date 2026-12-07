using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Apply Felt Look: moves Scene1 toward the storybook reference art (needle-felted
    /// world, pastel mint meadow, butter-yellow hills, warm soft sun, hazy distance, fluffy white clouds).
    ///   1. Felt ground (FeltGround: mint + butter-yellow layers).
    ///   2. Warm, brighter sun; pastel trilight ambient; pastel sky; soft haze fog.
    ///   3. Post: slight exposure lift, lower contrast, warm filter, softer/wider bloom.
    ///   4. Felt fibre detail maps on the felt / wool / wood materials (keeps their own colours).
    ///   5. Clouds and wool piles: fuzzy white WoolFiber shader.
    /// Then re-bake lighting. Safe to run again. The originals are copied to Backups/FeltLook_before/ once.
    /// </summary>
    public static class FeltLook
    {
        const string BackupDir = "Backups/FeltLook_before";

        // Materials that get the felt fibre detail. Value = detail tiling (per UV unit).
        static readonly (string path, float tiling, float strength)[] FeltDetail =
        {
            // The gers, furniture and station board use the LivingGer/Felt shader (from the LivingGer and
            // StationBoard packages), so they are not touched here.
            ("Assets/Materials/Material.004.mat", 4f, 1f),                 // sheep
            ("Assets/Models/Quilt_Green.mat", 4f, 1f),
        };

        [MenuItem("Tools/Manzmaa/Apply Felt Look")]
        public static string Apply()
        {
            var log = new System.Text.StringBuilder("[FeltLook]\n");
            Backup(log);

            // 1. Ground
            log.AppendLine("  " + FeltGround.Make());

            // 2. Light, ambient, sky, fog
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                Undo.RecordObject(sun, "Felt Look");
                sun.color = new Color(1f, 0.92f, 0.80f);       // warm storybook sun
                sun.intensity = 1.25f;
                sun.shadowStrength = 0.55f;                     // soft, light shadows
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.80f, 0.90f, 1.00f);
            RenderSettings.ambientEquatorColor = new Color(0.95f, 0.90f, 0.80f);
            RenderSettings.ambientGroundColor = new Color(0.62f, 0.82f, 0.72f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.78f, 0.88f);  // soft sky blue (the near-white haze was too white)
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 260f;
            var sky = RenderSettings.skybox;
            if (sky != null && sky.shader.name == "Skybox/Procedural")
            {
                Undo.RecordObject(sky, "Felt Look");
                // Light, airy blue that whitens toward the horizon (not a deep blue)
                sky.SetColor("_SkyTint", new Color(0.50f, 0.78f, 1f));
                sky.SetColor("_GroundColor", new Color(0.86f, 0.93f, 0.95f));
                sky.SetFloat("_AtmosphereThickness", 0.7f);   // thicker turns the horizon lime-yellow
                sky.SetFloat("_Exposure", 1.55f);
                sky.SetFloat("_SunSize", 0.06f);
                EditorUtility.SetDirty(sky);
            }
            log.AppendLine("  sun warm 1.25, trilight ambient, light blue haze fog 45-260 m, pastel sky");

            // 3. Post-processing on the global volume (one extra uber-pass setting, no extra pass)
            var vol = Object.FindAnyObjectByType<Volume>();
            if (vol != null && vol.sharedProfile != null)
            {
                var p = vol.sharedProfile;
                Undo.RecordObject(p, "Felt Look");
                if (!p.TryGet(out ColorAdjustments ca)) ca = p.Add<ColorAdjustments>(true);
                ca.active = true;
                ca.postExposure.Override(0.15f);
                ca.contrast.Override(-12f);
                ca.saturation.Override(-4f);
                ca.colorFilter.Override(new Color(1f, 0.97f, 0.92f));
                if (p.TryGet(out Bloom bloom))
                {
                    bloom.active = true;
                    bloom.threshold.Override(0.78f);
                    bloom.intensity.Override(0.35f);
                    bloom.scatter.Override(0.75f);
                    bloom.tint.Override(new Color(1f, 0.95f, 0.85f));
                }
                EditorUtility.SetDirty(p);
                log.AppendLine("  post: exposure +0.15, contrast -12, warm filter, soft bloom");
            }

            // 4. Materials: every object now uses the gers' LivingGer/Felt shader (Tools/Manzmaa/Felt Everything),
            //    so this tool no longer changes materials (it used to put the sheep, clouds and wool piles on
            //    the WoolFiber shader and add URP/Lit detail maps).
            log.AppendLine("  materials: see Tools/Manzmaa/Felt Everything");

            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            log.AppendLine("  now re-bake lighting (Generate Lighting)");
            Debug.Log(log.ToString());
            return log.ToString();
        }

        static void Tint(string path, Color c)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) return;
            Undo.RecordObject(m, "Felt Look");
            m.SetColor("_BaseColor", c);
            EditorUtility.SetDirty(m);
        }

        static Material Wool(string path, Shader shader, Color c, float fuzz, float noiseScale,
                             bool curls = false, float sheen = 0f, float curlScale = 45f, float posterize = 24f)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) return null;
            Undo.RecordObject(m, "Felt Look");
            var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            m.shader = shader;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_PosterizeSteps", posterize);  // high = smooth, no visible banding
            m.SetFloat("_NoiseScale", noiseScale);
            m.SetFloat("_NoiseStrength", 0.15f);
            m.SetColor("_FuzzColor", new Color(1f, 0.99f, 0.97f));     // near-neutral: the warm sun already tints it
            m.SetFloat("_FresnelPower", 2.2f);
            m.SetFloat("_FuzzStrength", fuzz);        // glowing fuzzy rim
            m.SetFloat("_Wrap", 0.4f);                // wool scatters light: soft, no hard terminator
            m.SetColor("_SheenColor", new Color(1f, 1f, 0.98f));
            m.SetFloat("_SheenStrength", sheen);      // sunlit fuzzy edges / backlit halo
            m.SetFloat("_Curls", curls ? 1f : 0f);
            if (curls) m.EnableKeyword("_CURLS"); else m.DisableKeyword("_CURLS");
            m.SetFloat("_CurlScale", curlScale);
            m.SetFloat("_CurlBump", 1.3f);
            m.SetFloat("_CurlShade", 0.45f);
            m.SetFloat("_CurlFade", 8f);
            bool useMap = tex != null && tex != Texture2D.whiteTexture && path.EndsWith("Material.004.mat");
            if (useMap) { m.SetTexture("_BaseMap", tex); m.SetFloat("_UseMap", 1f); m.EnableKeyword("_USEMAP"); }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void FluffySheep(Shader wool, System.Text.StringBuilder log)
        {
            // The 180 shearable wool patches on each of the 5 shearable sheep (cut off by the hair cutter).
            Wool("Assets/Manzmaa/Materials/FeltMaterial_Wool.mat", wool, new Color(0.76f, 0.75f, 0.72f), 0.18f, 25f,   // ~0.65 albedo: bright sun + sky would clip whiter wool to flat white
                 curls: true, sheen: 0.55f, curlScale: 45f, posterize: 64f);   // 64 = no per-channel banding (it shifted the hue to peach)
            // Sheep bodies (all 13): wool + face/legs in one texture; curls and sheen are masked off the dark face/legs.
            Wool("Assets/Materials/Material.004.mat", wool, new Color(0.82f, 0.81f, 0.78f), 0.16f, 25f,
                 curls: true, sheen: 0.5f, curlScale: 55f, posterize: 64f);
            log.AppendLine("  sheep: cream curly wool, soft wrap light, sunlit fuzzy sheen");
        }

        static void Backup(System.Text.StringBuilder log)
        {
            if (Directory.Exists(BackupDir)) return;   // keep the very first originals
            Directory.CreateDirectory(BackupDir);
            var files = new System.Collections.Generic.List<string>();
            foreach (var f in FeltDetail) files.Add(f.path);
            files.Add("Assets/LivingGer/Materials/LG_Ger_Strap.mat");
            files.Add("Assets/Materials/Wool.mat");
            files.Add("Assets/Scenes/Materials/716139/716139_L.mat");
            if (RenderSettings.skybox != null) files.Add(AssetDatabase.GetAssetPath(RenderSettings.skybox));
            var vol = Object.FindAnyObjectByType<Volume>();
            if (vol != null && vol.sharedProfile != null) files.Add(AssetDatabase.GetAssetPath(vol.sharedProfile));
            files.Add(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);
            foreach (var f in files)
                if (File.Exists(f)) File.Copy(f, Path.Combine(BackupDir, f.Replace('/', '_')), true);
            log.AppendLine($"  backed up {files.Count} files to {BackupDir}");
        }
    }
}
