using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Build Horse Ride (safe to re-run): sets up HorseRide, the dragging step of the felting.
    /// Makes the horse's run clip (the kit has none) from the foal's, adds it to the horse's animator, and puts
    /// the ride with its route and dust under the felting area. A route that exists already is kept.
    /// Run it again after Tools/Living Ger/Add Animals, which makes the animator and the horse anew.
    /// </summary>
    public static class HorseRideBuilder
    {
        const string Models = "Assets/LivingGerKit/Models/Animals/";
        const string Controller = "Assets/LivingGerKit/Animators/AC_Horse.controller";
        const string RunClip = "Assets/Manzmaa/Art/HorseRide/Horse_Run.anim";
        const float Bounce = 1.4f;      // the horse is that much bigger than the foal

        // From in front of the felting table round the open ground in the south, where the player looks, and back.
        // It keeps clear of the corral, the argal, the rocks, the clothesline and the satellite dish.
        static readonly Vector2[] Way =
        {
            new Vector2(-6.3f, 2.4f), new Vector2(-1.8f, 2f), new Vector2(1.6f, -0.8f), new Vector2(4.6f, -7.2f), new Vector2(5.65f, -13.28f),
            new Vector2(4.05f, -17.8f), new Vector2(-0.58f, -19.09f), new Vector2(-4.29f, -16.03f), new Vector2(-3.91f, -11.24f), new Vector2(-1.2f, -8f),
            new Vector2(-0.4f, -4.2f), new Vector2(-0.4f, -1f)
        };

        [MenuItem("Tools/Manzmaa/Build Horse Ride")]
        static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Leave Play mode first."); return; }
            var felting = Object.FindAnyObjectByType<FeltingSequence>(FindObjectsInactive.Include);
            var horse = Object.FindObjectsByType<Animator>(FindObjectsInactive.Include).FirstOrDefault(a =>
                a.name == "Horse" && AssetDatabase.GetAssetPath(a.runtimeAnimatorController) == Controller);
            if (felting == null || horse == null) { Debug.LogError("Build Horse Ride: no FeltingSequence, or no saddled Horse in the scene."); return; }

            AddRun(horse);

            HorseRide ride = felting.GetComponentInChildren<HorseRide>(true);
            if (ride == null)
            {
                ride = new GameObject("HorseRide").AddComponent<HorseRide>();
                ride.transform.SetParent(felting.transform, false);
            }
            Transform route = ride.transform.Find("Route");
            if (route == null)
            {
                route = new GameObject("Route").transform;
                route.SetParent(ride.transform, false);
                for (int i = 0; i < Way.Length; i++)
                {
                    Transform p = new GameObject("Point_" + (i + 1)).transform;
                    p.SetParent(route, false);
                    p.position = new Vector3(Way[i].x, 0f, Way[i].y);
                }
            }

            var so = new SerializedObject(ride);
            so.FindProperty("horse").objectReferenceValue = horse;
            so.FindProperty("route").objectReferenceValue = route;
            so.FindProperty("ropeMaterial").objectReferenceValue = RopeMaterial();
            so.FindProperty("poleMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Manzmaa/Materials/FeltMaterial_Wood.mat");
            so.FindProperty("dust").objectReferenceValue = Dust(ride.transform);
            so.ApplyModifiedPropertiesWithoutUndo();

            so = new SerializedObject(felting);
            so.FindProperty("ride").objectReferenceValue = ride;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(felting.gameObject.scene);
            Debug.Log("Build Horse Ride: done. Save the scene.", ride);
        }

        // ---- The run ---------------------------------------------------------------------

        static AnimationClip Clip(string model, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(Models + model + ".fbx").OfType<AnimationClip>().First(c => c.name == name);

        /// <summary>The horse's bones have the same names as the foal's, so the foal's turns fit. Bone lengths stay the
        /// horse's own; only the body's bounce is taken over, bigger.</summary>
        static void AddRun(Animator horse)
        {
            AnimationClip foal = Clip("SK_Foal", "Foal_Run"), idle = Clip("SK_Horse", "Horse_Idle");
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(RunClip);
            if (clip == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(RunClip));
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, RunClip);
            }
            clip.ClearCurves();
            clip.frameRate = 60f;
            var loop = AnimationUtility.GetAnimationClipSettings(clip);
            loop.loopTime = true;
            loop.stopTime = foal.length;
            AnimationUtility.SetAnimationClipSettings(clip, loop);

            const string body = "Armature_Horse/Root/Bip01_00";
            var kept = new Dictionary<string, AnimationCurve>();
            foreach (var b in AnimationUtility.GetCurveBindings(idle))
                if (b.path == body && b.propertyName.StartsWith("m_LocalPosition")) kept[b.propertyName] = AnimationUtility.GetEditorCurve(idle, b);
            var bounce = new Dictionary<string, AnimationCurve>();
            foreach (var b in AnimationUtility.GetCurveBindings(foal))
            {
                string path = b.path.Replace("Armature_Foal", "Armature_Horse");
                if (horse.transform.Find(path) == null) continue;
                var curve = AnimationUtility.GetEditorCurve(foal, b);
                if (b.propertyName.StartsWith("m_LocalRotation") && path.Contains("/"))
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), b.propertyName), curve);
                else if (path == body && b.propertyName.StartsWith("m_LocalPosition")) bounce[b.propertyName] = curve;
            }

            void SetBody(Vector3 shift)
            {
                foreach (string axis in new[] { "x", "y", "z" })
                {
                    string p = "m_LocalPosition." + axis;
                    float rest = kept[p].Evaluate(0f) + shift["xyz".IndexOf(axis[0])], mean = 0f;
                    for (int i = 0; i < 20; i++) mean += bounce[p].Evaluate(foal.length * i / 20f) / 20f;
                    var keys = bounce[p].keys;
                    for (int i = 0; i < keys.Length; i++)
                    {
                        keys[i].value = rest + (keys[i].value - mean) * Bounce;
                        keys[i].inTangent *= Bounce; keys[i].outTangent *= Bounce;
                    }
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(body, typeof(Transform), p), new AnimationCurve(keys));
                }
            }
            SetBody(Vector3.zero);

            // Lift or lower it, so that the lowest hoof just touches the ground.
            var copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Models + "SK_Horse.fbx"));
            copy.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var skin = copy.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name == "SK_Horse");
                var mesh = new Mesh();
                float low = float.MaxValue;
                for (int i = 0; i < 12; i++)
                {
                    clip.SampleAnimation(copy, foal.length * i / 12f);
                    skin.BakeMesh(mesh, true);
                    Matrix4x4 m = skin.transform.localToWorldMatrix;
                    foreach (Vector3 v in mesh.vertices) low = Mathf.Min(low, m.MultiplyPoint3x4(v).y);
                }
                Object.DestroyImmediate(mesh);
                SetBody(copy.transform.Find(body).parent.InverseTransformVector(Vector3.down * low));
                Debug.Log($"Horse_Run: the hooves were {low:F3} m off the ground.");
            }
            finally { Object.DestroyImmediate(copy); }
            clip.EnsureQuaternionContinuity();
            EditorUtility.SetDirty(clip);

            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            var machine = ac.layers[0].stateMachine;
            AnimatorState state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Horse_Run");
            if (state == null) state = machine.AddState("Horse_Run");
            state.motion = clip;
            state.speedParameter = "Pace";
            state.speedParameterActive = true;
            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
        }

        // ---- Looks -----------------------------------------------------------------------

        static Material RopeMaterial()
        {
            const string path = "Assets/Manzmaa/Art/HorseRide/M_RideRope.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Manzmaa/Materials/FeltMaterial_Wood.mat"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = new Color(0.86f, 0.74f, 0.52f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A little dust behind the roll.</summary>
        static ParticleSystem Dust(Transform parent)
        {
            Transform old = parent.Find("Dust");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("Dust");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.87f, 0.8f, 0.64f, 0.22f);
            main.gravityModifier = -0.02f;
            var em = ps.emission; em.rateOverTime = 0f; em.rateOverDistance = 5f;      // none while it stands still
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(1.7f, 0.1f, 0.2f);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 1f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            var col = ps.colorOverLifetime; col.enabled = true; col.color = new ParticleSystem.MinMaxGradient(g);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var smoke = Object.FindObjectsByType<ParticleSystemRenderer>(FindObjectsInactive.Include).FirstOrDefault(x => x.name == "ChimneySmoke");
            if (smoke != null)
            {
                const string path = "Assets/Manzmaa/Art/HorseRide/M_RideDust.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(smoke.sharedMaterial); AssetDatabase.CreateAsset(mat, path); }
                mat.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(mat);
                r.sharedMaterial = mat;
            }
            else Debug.LogWarning("Build Horse Ride: no ChimneySmoke to take the dust's material from.");
            return ps;
        }
    }
}
