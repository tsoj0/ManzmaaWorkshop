using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Manzmaa
{
    /// <summary>
    /// Sets up the warm, soft "felt world" lighting: a single warm directional sun,
    /// flat warm ambient fill, and soft URP shadows. Run from the component's context
    /// menu (gear icon -> "Apply Felt Lighting") without entering Play mode.
    /// </summary>
    public class FeltWorldLighting : MonoBehaviour
    {
        [Header("Sun (warm directional light)")]
        public Vector3 sunRotation = new Vector3(45f, 30f, 0f);
        public Color sunColor = new Color(1f, 0.831f, 0.627f, 1f); // #FFD4A0
        public float sunIntensity = 1.2f;

        [Header("Ambient (flat warm fill)")]
        public Color ambientColor = new Color(1f, 0.961f, 0.878f, 1f); // #FFF5E0
        [Range(0f, 2f)] public float ambientIntensity = 0.4f;

        [Header("URP Shadows (applied in the Editor)")]
        public bool softShadows = true;
        public float shadowDistance = 15f;

        [ContextMenu("Apply Felt Lighting")]
        public void ApplyFeltLighting()
        {
            ConfigureSun();
            ConfigureAmbient();
            ConfigureUrpShadows();
            Debug.Log("[FeltWorldLighting] Felt-world lighting applied.");
        }

        private void ConfigureSun()
        {
            Light sun = null;

            // Prefer a directional Light already on this GameObject.
            var local = GetComponent<Light>();
            if (local != null && local.type == LightType.Directional)
                sun = local;

            var lights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var l in lights)
            {
                // Adopt the first directional light as the sun if we don't have one yet.
                if (sun == null && l.type == LightType.Directional)
                {
                    sun = l;
                    continue;
                }
                // Everything else goes dark - one light only.
                if (l != sun)
                    l.enabled = false;
            }

            if (sun == null)
            {
                var go = new GameObject("Felt Sun");
                sun = go.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            sun.enabled = true;
            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(sunRotation);
        }

        private void ConfigureAmbient()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            // Flat ambient ignores ambientIntensity at runtime, so fold the intensity into the color.
            RenderSettings.ambientLight = ambientColor * ambientIntensity;
            RenderSettings.ambientIntensity = ambientIntensity;
        }

        private void ConfigureUrpShadows()
        {
        #if UNITY_EDITOR
            // URP shadow distance / soft-shadow flags live on the pipeline asset and have no
            // public runtime setter, so they're edited via SerializedObject in the Editor only.
            // These are baked into the build, so there's nothing to do at runtime on Quest.
            var rp = GraphicsSettings.currentRenderPipeline ?? QualitySettings.renderPipeline;
            if (rp == null)
            {
                Debug.LogWarning("[FeltWorldLighting] No active URP asset found; skipped shadow settings.");
                return;
            }

            var so = new SerializedObject(rp);
            SetFloat(so, "m_ShadowDistance", shadowDistance);
            SetBool(so, "m_SoftShadowsSupported", softShadows);
            SetBool(so, "m_MainLightShadowsSupported", true);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(rp);
            Debug.Log($"[FeltWorldLighting] URP shadows set on '{rp.name}' (distance {shadowDistance}, soft {softShadows}).");
        #endif
        }

    #if UNITY_EDITOR
        private static void SetFloat(SerializedObject so, string prop, float value)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.floatValue = value;
        }

        private static void SetBool(SerializedObject so, string prop, bool value)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.boolValue = value;
        }
    #endif
    }
}
