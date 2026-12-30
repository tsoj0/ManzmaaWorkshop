using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Manzmaa > Build Ger Ending: puts the ending (GerEnding) in the open scene with its small
/// effects: rain everywhere round the player (the ger stays dry, RainField), the stove fire with its
/// glow and smoke, steam over the pot and the tea.
/// Also adds Manzmaa's Door spot. Run it again to rebuild: it replaces the "GerEnding" object only.
/// Tools > Manzmaa > Rebuild Ger Rain replaces only the rain, keeping everything else on GerEnding.
/// All effects are particles with low counts (at most 800 for the rain, 40 for the rest) and no lights.
/// </summary>
static class GerEndingBuilder
{
    const string ArtFolder = "Assets/Manzmaa/Art/Weather";
    const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";

    [MenuItem("Tools/Manzmaa/Build Ger Ending")]
    static void Build()
    {
        var ger = GameObject.Find("Ger_Living");
        var cover = Object.FindAnyObjectByType<GerCoverState>(FindObjectsInactive.Include);
        if (ger == null || cover == null) { Debug.LogError("Build Ger Ending: Ger_Living or its GerCoverState isn't in the open scene."); return; }

        Texture2D dot = SoftDot();
        Material rainMat = ParticleMaterial("M_Rain", dot, new Color(0.78f, 0.84f, 0.92f, 0.5f), additive: false);
        Material fireMat = ParticleMaterial("M_Fire", dot, new Color(1f, 0.55f, 0.18f, 1f), additive: true);
        Material smokeMat = ParticleMaterial("M_Smoke", dot, new Color(0.55f, 0.55f, 0.56f, 0.5f), additive: false);
        Material steamMat = ParticleMaterial("M_Steam", dot, new Color(1f, 1f, 1f, 0.5f), additive: false);

        var old = Object.FindObjectsByType<GerEnding>(FindObjectsInactive.Include);
        foreach (var o in old) Object.DestroyImmediate(o.gameObject);

        Vector3 centre = ger.transform.position;
        var root = new GameObject("GerEnding");
        var ending = root.AddComponent<GerEnding>();

        Transform coverView = Place(root.transform, "CoverView", new Vector3(-1.2f, 0f, 4.2f), 80f);
        var start = GameObject.Find("PlayerStart_LivingGer");
        Vector3 insidePos = start != null ? start.transform.position : centre + new Vector3(-1.8f, 0f, 0.4f);
        Transform insideView = Place(root.transform, "InsideView", insidePos, 88f);

        var rain = MakeRain(root.transform, ger.transform, rainMat);

        // Inside: stove fire at the fire door (facing the player inside), its glow, chimney smoke, steam.
        var fireRoot = new GameObject("StoveFire").transform; fireRoot.SetParent(root.transform, false);
        var flames = Flames(fireRoot, new Vector3(6.45f, 0.64f, 5.6f), fireMat);   // the stove front is at x 6.47, its fuel box in front up to 0.74 m
        var glow = Glow(fireRoot, new Vector3(6.43f, 0.66f, 5.6f), fireMat);
        var smoke = Smoke(fireRoot, new Vector3(7f, 4.1f, 5.6f), smokeMat);
        var steamRoot = new GameObject("Steam").transform; steamRoot.SetParent(root.transform, false);
        var potSteam = Steam(steamRoot, "PotSteam", new Vector3(7f, 1.12f, 5.6f), 6, steamMat);
        var teaSteam = Steam(steamRoot, "TeaSteam", new Vector3(9.05f, 1.0f, 5.05f), 4, steamMat);

        var sound = new GameObject("RainSound");
        sound.transform.SetParent(root.transform, false);
        var audio = sound.AddComponent<AudioSource>();
        audio.playOnAwake = false; audio.loop = true; audio.spatialBlend = 0f; audio.volume = 0f;
        sound.AddComponent<AudioLowPassFilter>().cutoffFrequency = 7000f;

        var so = new SerializedObject(ending);
        so.FindProperty("cover").objectReferenceValue = cover;
        so.FindProperty("coverView").objectReferenceValue = coverView;
        so.FindProperty("insideView").objectReferenceValue = insideView;
        so.FindProperty("gerCentre").objectReferenceValue = ger.transform;
        so.FindProperty("rainAudio").objectReferenceValue = audio;
        Fill(so.FindProperty("rain"), rain);
        so.FindProperty("gerRadius").floatValue = WallRadius;
        Fill(so.FindProperty("fire"), flames, glow, smoke);
        Fill(so.FindProperty("steam"), potSteam, teaSteam);
        so.ApplyModifiedPropertiesWithoutUndo();

        var manzmaaRoot = Object.FindAnyObjectByType<ManzmaaCharacter>(FindObjectsInactive.Include);
        if (manzmaaRoot != null) root.transform.SetSiblingIndex(manzmaaRoot.transform.GetSiblingIndex() + 1);
        AddDoorSpot();

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("Build Ger Ending: done. Save the scene.");
    }

    // ---- Rain ----------------------------------------------------------------------------

    // Measured on the covered ger (Ger_Living): the felt wall is about 5.2 m from its centre, the
    // roof edge about 5.4 m at 2.6 m high, the roof top about 4.1 m.
    const float WallRadius = 5.2f;

    /// <summary>Rain everywhere: one wide disc of rain that follows the player, with the ger kept dry.</summary>
    static ParticleSystem MakeRain(Transform root, Transform gerCentre, Material mat)
    {
        var rainRoot = new GameObject("Rain").transform; rainRoot.SetParent(root, false);
        // 15 m round the player, about one drop per square metre per second, as the old ring had.
        var rain = Rain(rainRoot, "RainEverywhere", gerCentre.position + Vector3.up * 9f, 15f, 1f, 800, 700f, 0.9f, mat);
        var field = rain.gameObject.AddComponent<RainField>();
        var so = new SerializedObject(field);
        so.FindProperty("gerCentre").objectReferenceValue = gerCentre;
        so.ApplyModifiedPropertiesWithoutUndo();
        return rain;
    }

    [MenuItem("Tools/Manzmaa/Rebuild Ger Rain")]
    static void RebuildRain()
    {
        var ending = Object.FindAnyObjectByType<GerEnding>(FindObjectsInactive.Include);
        var ger = GameObject.Find("Ger_Living");
        if (ending == null || ger == null) { Debug.LogError("Rebuild Ger Rain: no GerEnding or Ger_Living in the open scene. Run Build Ger Ending first."); return; }
        Transform old = ending.transform.Find("Rain");
        int index = old != null ? old.GetSiblingIndex() : 0;
        if (old != null) Object.DestroyImmediate(old.gameObject);

        Material rainMat = AssetDatabase.LoadAssetAtPath<Material>(ArtFolder + "/M_Rain.mat");
        if (rainMat == null) rainMat = ParticleMaterial("M_Rain", SoftDot(), new Color(0.78f, 0.84f, 0.92f, 0.5f), additive: false);
        var rain = MakeRain(ending.transform, ger.transform, rainMat);
        rain.transform.parent.SetSiblingIndex(index);

        var so = new SerializedObject(ending);
        Fill(so.FindProperty("rain"), rain);
        so.FindProperty("gerRadius").floatValue = WallRadius;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(ending.gameObject.scene);
        Debug.Log("Rebuild Ger Rain: done. Save the scene.");
    }

    // ---- Places -------------------------------------------------------------------------

    static Transform Place(Transform parent, string name, Vector3 at, float yaw)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(Ground(at), Quaternion.Euler(0f, yaw, 0f));
        return t;
    }

    static Vector3 Ground(Vector3 at)
    {
        if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
            at.y = hit.point.y;
        return at;
    }

    /// <summary>Manzmaa's spot by the door, outside, facing where the player watches from.</summary>
    static void AddDoorSpot()
    {
        var manzmaa = Object.FindAnyObjectByType<ManzmaaCharacter>(FindObjectsInactive.Include);
        var spots = GameObject.Find("ManzmaaSpots");
        if (manzmaa == null || spots == null) { Debug.LogWarning("Build Ger Ending: no Manzmaa in the scene, so no Door spot."); return; }
        Transform door = spots.transform.Find("Door");
        if (door == null) { door = new GameObject("Door").transform; door.SetParent(spots.transform, false); }
        door.SetPositionAndRotation(Ground(new Vector3(1.4f, 0f, 5.7f)), Quaternion.Euler(0f, -120f, 0f));

        var so = new SerializedObject(manzmaa);
        var list = so.FindProperty("spots");
        int found = -1;
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).FindPropertyRelative("spot").enumValueIndex == (int)ManzmaaCharacter.Spot.Door) found = i;
        if (found < 0) { found = list.arraySize; list.InsertArrayElementAtIndex(found); }
        var e = list.GetArrayElementAtIndex(found);
        e.FindPropertyRelative("spot").enumValueIndex = (int)ManzmaaCharacter.Spot.Door;
        e.FindPropertyRelative("at").objectReferenceValue = door;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void Fill(SerializedProperty list, params ParticleSystem[] items)
    {
        list.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    // ---- Effects ------------------------------------------------------------------------

    static ParticleSystem New(Transform parent, string name, Vector3 at, Material mat, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.maxParticles = max;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var shape = ps.shape; shape.enabled = false;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        go.SetActive(false);
        return ps;
    }

    static ParticleSystem.MinMaxGradient Fade(Color c, float fadeIn, float fadeOut)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(c.a, fadeIn), new GradientAlphaKey(c.a, 1f - fadeOut), new GradientAlphaKey(0f, 1f) });
        return new ParticleSystem.MinMaxGradient(g);
    }

    static ParticleSystem Rain(Transform parent, string name, Vector3 at, float radius, float thickness, int max, float rate, float life, Material mat)
    {
        var ps = New(parent, name, at, mat, max);
        var main = ps.main;
        main.startLifetime = life; main.startSpeed = 0f; main.startSize = 0.035f; main.startColor = Color.white;
        var em = ps.emission; em.rateOverTime = rate;
        var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius; shape.radiusThickness = thickness; shape.rotation = new Vector3(90f, 0f, 0f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.6f, -0.2f); vel.y = new ParticleSystem.MinMaxCurve(-10.5f, -9.5f); vel.z = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
        var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(new Color(1f, 1f, 1f, 1f), 0.1f, 0.25f);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.045f; r.lengthScale = 1f;
        return ps;
    }

    static ParticleSystem Flames(Transform parent, Vector3 at, Material mat)
    {
        var ps = New(parent, "Flames", at, mat, 45);
        FlameLook(ps);
        return ps;
    }

    /// <summary>Tongues of fire over the argal in the stove, as wide as its fire door.</summary>
    internal static void FlameLook(ParticleSystem ps)
    {
        var main = ps.main;
        main.maxParticles = 45;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f); main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.3f, 0.9f), new Color(1f, 0.4f, 0.12f, 0.9f));
        var em = ps.emission; em.rateOverTime = 70f;
        var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(0.26f, 0.05f, 0.42f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f); vel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.5f); vel.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.12f; r.lengthScale = 1.35f;
        var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));
        var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.15f, 0.5f);
    }

    static ParticleSystem Glow(Transform parent, Vector3 at, Material mat)
    {
        var ps = New(parent, "Glow", at, mat, 3);
        var main = ps.main;
        main.startLifetime = 1.2f; main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.6f);
        main.startColor = new Color(1f, 0.5f, 0.15f, 0.3f);
        var em = ps.emission; em.rateOverTime = 2.5f;
        var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.35f, 0.35f);
        return ps;
    }

    static ParticleSystem Smoke(Transform parent, Vector3 at, Material mat)
    {
        var ps = New(parent, "ChimneySmoke", at, mat, 12);
        var main = ps.main;
        main.startLifetime = 4f; main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
        main.startSize = 0.35f; main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission; em.rateOverTime = 3f;
        var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 8f; shape.radius = 0.05f; shape.rotation = new Vector3(-90f, 0f, 0f);
        var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(3f, AnimationCurve.Linear(0f, 0.35f, 1f, 1f));
        var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.15f, 0.6f);
        return ps;
    }

    static ParticleSystem Steam(Transform parent, string name, Vector3 at, int max, Material mat)
    {
        var ps = New(parent, name, at, mat, max);
        var main = ps.main;
        main.startLifetime = 2.4f; main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.18f);
        main.startSize = 0.16f; main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(1f, 1f, 1f, 0.35f);
        var em = ps.emission; em.rateOverTime = max / 2.4f;
        var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 6f; shape.radius = 0.04f; shape.rotation = new Vector3(-90f, 0f, 0f);
        var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(3f, AnimationCurve.Linear(0f, 0.35f, 1f, 1f));
        var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.2f, 0.6f);
        return ps;
    }

    // ---- Assets -------------------------------------------------------------------------

    static Texture2D SoftDot()
    {
        string path = ArtFolder + "/T_SoftDot.png";
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(ArtFolder);
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = true; imp.maxTextureSize = 64;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material ParticleMaterial(string name, Texture2D tex, Color color, bool additive)
    {
        string path = ArtFolder + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find(ParticleShader));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", color);
        // Transparent, alpha-blended or additive, no depth writes.
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", additive ? 2f : 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        mat.SetFloat("_ZWrite", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }
}
