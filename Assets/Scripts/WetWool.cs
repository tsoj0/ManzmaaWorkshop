using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// One wool tuft (Wool.fbx). Wool.fbx has 10 blend shapes, Wet_010 .. Wet_100, one per 10% of
/// wetness, going from the fluffy tuft to a flat felt square that touches its neighbours.
/// Any wetness in between (e.g. 35%) blends the two nearest stages.
/// Put this on the root of the imported Wool prefab.
/// </summary>
public class WetWool : MonoBehaviour
{
    [Tooltip("Water needed to soak the wool completely.")]
    public float waterToSoak = 1f;
    [Tooltip("Water added by each water particle that hits this wool.")]
    public float waterPerParticle = 0.02f;
    [Tooltip("How fast the wool visibly changes toward its wetness (wetness per second).")]
    public float flattenSpeed = 1.5f;
    public Color dryColor = new Color(0.86f, 0.80f, 0.68f);
    public Color wetColor = new Color(0.62f, 0.57f, 0.48f);

    [Tooltip("Fires each time the shown wetness reaches another 10% (10, 20 .. 100).")]
    public UnityEvent<int> onStageReached;
    public UnityEvent onSoaked;

    public const int StageCount = 10;

    /// <summary>Target wetness, 0 = dry, 1 = soaked. The mesh eases toward it.</summary>
    public float Wetness { get; private set; }
    /// <summary>What the mesh currently shows, 0..1.</summary>
    public float ShownWetness { get; private set; }
    /// <summary>Current stage in percent, rounded down to 10s: 0, 10, 20 .. 100.</summary>
    public int StagePercent => Mathf.FloorToInt(ShownWetness * StageCount + 0.0001f) * 10;
    public bool IsSoaked => ShownWetness >= 1f;
    public SkinnedMeshRenderer Renderer => rend;

    // Height of the wool (m) at 0%, 10% .. 100% wet, measured from Wool.fbx. Used for the collider.
    static readonly float[] StageHeights =
        { 0.107f, 0.087f, 0.070f, 0.054f, 0.041f, 0.031f, 0.023f, 0.018f, 0.015f, 0.015f, 0.015f };

    /// <summary>How much wider the tuft looks while it's dry (1 = as modelled). It settles to its own
    /// size as it gets wet, so soaked neighbours still just touch.</summary>
    public float DryPuff { get => dryPuff; set { dryPuff = value; Apply(ShownWetness); } }
    float dryPuff = 1f;
    Vector3 modelScale;

    SkinnedMeshRenderer rend;
    BoxCollider box;
    Vector3 dryBoxSize, dryBoxCenter;
    readonly int[] stageShapes = new int[StageCount + 1];   // [1..10] -> blend shape index
    int lastStage;
    bool soakedFired;

    void Awake()
    {
        rend = GetComponentInChildren<SkinnedMeshRenderer>();
        modelScale = rend.transform.localScale;
        for (int s = 1; s <= StageCount; s++)
        {
            stageShapes[s] = rend.sharedMesh.GetBlendShapeIndex($"Wet_{s * 10:000}");
            if (stageShapes[s] < 0) Debug.LogWarning($"Wool mesh has no blend shape Wet_{s * 10:000}.", this);
        }
        box = GetComponent<BoxCollider>();
        if (box != null) { dryBoxSize = box.size; dryBoxCenter = box.center; }
        Apply(0f);
    }

    /// <summary>Add water, e.g. from a pouring raycast or trigger. waterToSoak = fully soaked.</summary>
    public void AddWater(float amount) => Wetness = Mathf.Clamp01(Wetness + amount / waterToSoak);

    /// <summary>Set the target wetness (0..1). Use 0.1f for 10%, 0.2f for 20% and so on.</summary>
    public void SetWetness(float wetness) => Wetness = Mathf.Clamp01(wetness);

    /// <summary>Set the target wetness in percent, e.g. 10, 20, 35.</summary>
    public void SetWetPercent(float percent) => SetWetness(percent / 100f);

    /// <summary>Jump straight to a wetness with no easing.</summary>
    public void SetWetnessImmediate(float wetness)
    {
        Wetness = Mathf.Clamp01(wetness);
        Apply(Wetness);
    }

    public void Soak() => SetWetness(1f);

    // Works with a water Particle System that has Collision enabled and "Send Collision Messages" on.
    void OnParticleCollision(GameObject other) => AddWater(waterPerParticle);

    void Update()
    {
        if (!Mathf.Approximately(ShownWetness, Wetness))
            Apply(Mathf.MoveTowards(ShownWetness, Wetness, flattenSpeed * Time.deltaTime));
    }

    void Apply(float t)
    {
        ShownWetness = t;

        // Blend between the two stages around t: e.g. 35% = half of Wet_030 + half of Wet_040.
        float s = t * StageCount;
        int lo = Mathf.Min(Mathf.FloorToInt(s), StageCount);
        float f = s - lo;
        for (int i = 1; i <= StageCount; i++)
        {
            if (stageShapes[i] < 0) continue;
            float w = i == lo ? 1f - f : i == lo + 1 ? f : 0f;
            rend.SetBlendShapeWeight(stageShapes[i], w * 100f);
        }

        rend.transform.localScale = modelScale * Mathf.Lerp(dryPuff, 1f, t);
        rend.material.color = Color.Lerp(dryColor, wetColor, t);

        // Shrink the collider with the mesh so the wool doesn't float above the quilt.
        if (box != null)
        {
            float hi = StageHeights[Mathf.Min(lo + 1, StageCount)];
            float h = Mathf.Lerp(StageHeights[lo], hi, f) / StageHeights[0] * dryBoxSize.y;
            box.size = new Vector3(dryBoxSize.x, h, dryBoxSize.z);
            box.center = new Vector3(dryBoxCenter.x, dryBoxCenter.y - (dryBoxSize.y - h) * 0.5f, dryBoxCenter.z);
        }

        int stage = StagePercent;
        if (stage > lastStage)
        {
            for (int p = lastStage + 10; p <= stage; p += 10) onStageReached?.Invoke(p);
            lastStage = stage;
        }
        if (!soakedFired && IsSoaked)
        {
            soakedFired = true;
            onSoaked?.Invoke();
        }
    }
}
