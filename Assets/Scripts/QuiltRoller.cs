using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Rolls the quilt (Quilt.fbx) and rolls the wool up inside it.
/// Put this on the root of the imported Quilt prefab and assign the "Roll" clip.
///
/// When rolling starts, every wool piece on the quilt is skinned to the quilt's bones,
/// so the flat wool bends along with the quilt instead of sticking out of the roll.
/// The Roll clip leaves room between turns for the flattened wool layer.
/// </summary>
public class QuiltRoller : MonoBehaviour
{
    [Header("Animation")]
    [Tooltip("The 'Roll' clip imported from Quilt.fbx (may show as 'Quilt_Rig|Roll').")]
    public AnimationClip rollClip;
    [Tooltip("Seconds for a full roll or unroll.")]
    public float rollDuration = 3f;
    public AnimationCurve easing = AnimationCurve.Linear(0, 0, 1, 1);

    [Header("Wool")]
    [Tooltip("Optional. If set, the wool placed on this grid is rolled up. Otherwise wool is found by layer.")]
    public WoolGrid grid;
    [Tooltip("Layer(s) your wool objects are on. Used when no grid is assigned.")]
    public LayerMask woolLayers = ~0;
    [Tooltip("How far above the quilt surface to look for wool (meters).")]
    public float woolSearchHeight = 0.5f;

    [Header("Events")]
    public UnityEvent onRolled;
    public UnityEvent onUnrolled;

    public float Progress { get; private set; }   // 0 = flat, 1 = rolled
    public bool IsBusy => routine != null;

    /// <summary>World position of the rolling edge (the tip bone). It travels across the quilt
    /// as Progress goes 0 -> 1 and ends on top of the finished roll.</summary>
    public Vector3 RollFront => bones.Count > 0 ? bones[bones.Count - 1].position : transform.position;

    readonly List<Transform> bones = new List<Transform>();
    Transform[] boneArray;
    readonly Dictionary<WetWool, WoolState> attached = new Dictionary<WetWool, WoolState>();
    SkinnedMeshRenderer quiltRenderer;
    Bounds flatBounds;
    Coroutine routine;

    struct WoolState
    {
        public Mesh originalMesh;
        public Mesh skinnedMesh;
        public Transform[] originalBones;
        public Transform originalRootBone;
        public Rigidbody body;
        public bool wasKinematic;
    }

    void Awake()
    {
        // Bones are named Seg_00 .. Seg_63, nested root-to-tip.
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("Seg_")) bones.Add(t);
        bones.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        boneArray = bones.ToArray();

        quiltRenderer = GetComponentInChildren<SkinnedMeshRenderer>();
        if (grid == null) grid = GetComponent<WoolGrid>();
        SetProgress(0f);
        flatBounds = quiltRenderer.bounds;
    }

    /// <summary>Instantly pose the quilt. 0 = flat, 1 = fully rolled.</summary>
    public void SetProgress(float t)
    {
        Progress = Mathf.Clamp01(t);
        if (rollClip != null)
            rollClip.SampleAnimation(gameObject, Progress * rollClip.length);
    }

    public void Roll()
    {
        AttachWoolOnQuilt();
        AnimateTo(1f, onRolled);
    }

    public void Unroll() => AnimateTo(0f, onUnrolled);

    /// <summary>Unroll, then give the wool back its own mesh and physics.</summary>
    public void UnrollAndRelease()
    {
        AnimateTo(0f, onUnrolled);
        StartCoroutine(ReleaseWhenDone());
    }

    IEnumerator ReleaseWhenDone()
    {
        while (IsBusy) yield return null;
        ReleaseAllWool();
    }

    void AnimateTo(float target, UnityEvent done)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Animate(target, done));
    }

    IEnumerator Animate(float target, UnityEvent done)
    {
        float start = Progress;
        float duration = Mathf.Abs(target - start) * rollDuration;
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            SetProgress(Mathf.Lerp(start, target, easing.Evaluate(time / duration)));
            yield return null;
        }
        SetProgress(target);
        routine = null;
        done?.Invoke();
    }

    /// <summary>Attach all wool lying on the quilt. Only works while the quilt is flat.</summary>
    public void AttachWoolOnQuilt()
    {
        if (Progress > 0.001f) return;   // wool must be bound against the flat pose

        if (grid != null)
        {
            foreach (var wool in grid.PlacedWool) AttachWool(wool);
            return;
        }

        var center = flatBounds.center + Vector3.up * (woolSearchHeight * 0.5f);
        var half = new Vector3(flatBounds.extents.x, flatBounds.extents.y + woolSearchHeight * 0.5f, flatBounds.extents.z);
        foreach (var col in Physics.OverlapBox(center, half, Quaternion.identity, woolLayers))
        {
            var wool = col.GetComponentInParent<WetWool>();
            if (wool != null) AttachWool(wool);
        }
    }

    /// <summary>
    /// Skin a wool piece to the quilt bones so it bends with the roll. Call while the quilt is flat.
    /// Needs Read/Write enabled on Wool.fbx's import settings.
    /// </summary>
    public void AttachWool(WetWool wool)
    {
        if (wool == null || attached.ContainsKey(wool) || bones.Count < 2) return;
        var r = wool.Renderer;
        var src = r.sharedMesh;
        if (!src.isReadable) { Debug.LogError("Enable Read/Write on Wool.fbx so wool can roll with the quilt.", wool); return; }

        // Current vertex positions = base mesh + active blend shapes (the wool's wetness).
        var verts = src.vertices;
        var delta = new Vector3[verts.Length];
        for (int s = 0; s < src.blendShapeCount; s++)
        {
            float w = r.GetBlendShapeWeight(s) / 100f;
            if (w <= 0f) continue;
            src.GetBlendShapeFrameVertices(s, src.GetBlendShapeFrameCount(s) - 1, delta, null, null);
            for (int i = 0; i < verts.Length; i++) verts[i] += delta[i] * w;
        }

        // The flat quilt's bones lie in a straight line; blend each vertex between the two
        // bones around it, the same weighting the quilt mesh itself uses.
        Vector3 start = bones[0].position;
        Vector3 axis = bones[1].position - start;
        float segLen = axis.magnitude;
        axis /= segLen;
        int last = bones.Count - 1;

        var weights = new BoneWeight[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 p = r.transform.TransformPoint(verts[i]);
            float u = Vector3.Dot(p - start, axis) / segLen - 0.5f;
            if (u <= 0f) weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1f };
            else if (u >= last) weights[i] = new BoneWeight { boneIndex0 = last, weight0 = 1f };
            else
            {
                int i0 = Mathf.FloorToInt(u);
                float f = u - i0;
                weights[i] = new BoneWeight { boneIndex0 = i0, weight0 = 1f - f, boneIndex1 = i0 + 1, weight1 = f };
            }
        }

        var bindposes = new Matrix4x4[bones.Count];
        for (int b = 0; b < bones.Count; b++)
            bindposes[b] = bones[b].worldToLocalMatrix * r.transform.localToWorldMatrix;

        var state = new WoolState
        {
            originalMesh = src,
            originalBones = r.bones,
            originalRootBone = r.rootBone,
            body = wool.GetComponent<Rigidbody>(),
        };
        if (state.body != null)
        {
            state.wasKinematic = state.body.isKinematic;
            state.body.isKinematic = true;   // physics would fight the roll
        }

        var blend = new float[src.blendShapeCount];
        for (int s = 0; s < blend.Length; s++) blend[s] = r.GetBlendShapeWeight(s);

        var skinned = Instantiate(src);
        skinned.boneWeights = weights;
        skinned.bindposes = bindposes;
        state.skinnedMesh = skinned;

        r.sharedMesh = skinned;
        r.bones = boneArray;
        r.rootBone = bones[0];
        r.updateWhenOffscreen = true;   // bounds follow the roll
        for (int s = 0; s < blend.Length; s++) r.SetBlendShapeWeight(s, blend[s]);

        attached[wool] = state;
    }

    /// <summary>Give every wool piece back its own mesh. Call when the quilt is flat again.</summary>
    public void ReleaseAllWool()
    {
        foreach (var pair in attached)
        {
            var wool = pair.Key;
            if (wool == null) continue;
            var r = wool.Renderer;
            var blend = new float[r.sharedMesh.blendShapeCount];
            for (int s = 0; s < blend.Length; s++) blend[s] = r.GetBlendShapeWeight(s);

            r.sharedMesh = pair.Value.originalMesh;
            r.bones = pair.Value.originalBones;
            r.rootBone = pair.Value.originalRootBone;
            for (int s = 0; s < blend.Length; s++) r.SetBlendShapeWeight(s, blend[s]);

            if (pair.Value.body != null) pair.Value.body.isKinematic = pair.Value.wasKinematic;
            Destroy(pair.Value.skinnedMesh);
        }
        attached.Clear();
    }

    void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying || grid != null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(flatBounds.center + Vector3.up * (woolSearchHeight * 0.5f),
            flatBounds.size + Vector3.up * woolSearchHeight);
    }
}
