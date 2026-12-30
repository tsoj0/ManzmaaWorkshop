using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Manzmaa in the scene. Puts <see cref="modelPrefab"/> at one of the <see cref="spots"/> and shows one of
/// three moods: <c>ManzmaaCharacter.Instance.SetMood(ManzmaaCharacter.Mood.Happy)</c>. Every scene load
/// (so also Restart and Previous) begins with <see cref="startMood"/> at <see cref="startSpot"/>.
///
/// To use another model, put it in Model Prefab. It's scaled to Height and stands with its feet on the
/// ground, wherever its pivot is. Then fill in each mood with what the model has, in this order:
///   1. Pose Model  - a separate model for this mood, for models without a skeleton
///   2. Animation   - a looping clip for the model's skeleton
///   3. Pose        - turns of single bones, as used for the stand-in
/// Face is a blend shape of the model and goes with 2 and 3. Anything left empty is skipped.
/// </summary>
public class ManzmaaCharacter : MonoBehaviour
{
    public static ManzmaaCharacter Instance { get; private set; }

    public enum Mood { Worried, Hopeful, Happy }
    public enum Spot { Arrival, Sheep, Beating, Felting, Inside, Door, Table }

    [Serializable]
    public class BoneTurn
    {
        public string bone;
        [Tooltip("Degrees, seen from the character: X bends forward, Y turns to its right, Z tilts to its left.")]
        public Vector3 turn;
    }

    [Serializable]
    public class MoodLook
    {
        public Mood mood;
        [Tooltip("A separate model for this mood, shown instead of Model Prefab. For models without a skeleton.")]
        public GameObject poseModel;
        [Tooltip("A looping animation for the model's skeleton. Used instead of Pose.")]
        public AnimationClip animation;
        [Tooltip("Name of the blend shape for the face.")]
        public string face;
        [Tooltip("Bones to turn from the model's own pose, parents before their children.")]
        public List<BoneTurn> pose = new List<BoneTurn>();
        [Tooltip("How much the head turns to the player. 0 = not at all.")]
        [Range(0f, 1f)] public float looksAtPlayer;

        [NonSerialized] public float Progress, Weight;
        [NonSerialized] public Quaternion[] Rotations;   // per bone, only with a pose
        [NonSerialized] public GameObject Body;          // only with a pose model
        [NonSerialized] public int Input = -1;           // only with an animation
    }

    [Serializable]
    public class Place
    {
        public Spot spot;
        [Tooltip("Where the feet stand. Manzmaa faces its blue arrow.")]
        public Transform at;
    }

    [Header("Recording")]
    [Tooltip("For recordings: she, her bubble and the text strip with her lines aren't seen. The story runs just the same. Also Tools/Manzmaa/Hide Manzmaa.")]
    [SerializeField] private bool hidden;

    [Header("Model")]
    [Tooltip("Manzmaa's model. Replace it to use another one.")]
    [SerializeField] private GameObject modelPrefab;
    [Tooltip("Meters, from the feet to the top of the head.")]
    [SerializeField, Min(0.1f)] private float height = 1.6f;
    [Tooltip("Turn the model by this much if it doesn't face the spot's blue arrow.")]
    [SerializeField] private float modelYaw;

    [Header("Moods")]
    [SerializeField] private Mood startMood = Mood.Worried;
    [Tooltip("Seconds to change from one mood to the next.")]
    [SerializeField, Min(0.01f)] private float moodSeconds = 1.2f;
    [SerializeField] private List<MoodLook> moods = new List<MoodLook>();

    [Header("Movement")]
    [SerializeField] private string headBone = "head";
    [Tooltip("The furthest the head turns to the player, in degrees.")]
    [SerializeField, Range(0f, 80f)] private float maxHeadTurn = 50f;
    [Tooltip("How much the body rises with each breath, as a share of the height. 0 = off.")]
    [SerializeField, Range(0f, 0.03f)] private float breath = 0.008f;
    [SerializeField, Min(0.5f)] private float breathSeconds = 4f;

    [Header("Spots")]
    [SerializeField] private Spot startSpot = Spot.Arrival;
    [SerializeField] private List<Place> spots = new List<Place>();

    private Transform _model;        // scaled and grounded; breathes
    private Transform _player;
    private Transform _head;
    private Transform[] _bones = new Transform[0];
    private Quaternion[] _rest = new Quaternion[0];
    private SkinnedMeshRenderer[] _skins = new SkinnedMeshRenderer[0];
    private Vector2 _headTurn;       // yaw, pitch
    private Vector3? _lookPoint;     // set by LookAt
    private bool _lookAtPlayer;      // set by LookAtPlayer
    private PlayableGraph _graph;
    private AnimationMixerPlayable _mixer;

    /// <summary>True while she and her words are out of sight, for a recording.</summary>
    public static bool IsHidden => Instance != null && Instance.hidden;

    public Mood CurrentMood { get; private set; }
    public Spot CurrentSpot { get; private set; }
    /// <summary>Where a voice should come from.</summary>
    public Vector3 HeadPosition => _head != null ? _head.position : transform.position + Vector3.up * (height * 0.8f);

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;

        if (TryGetComponent(out CapsuleCollider solid))
        {
            solid.height = height;
            solid.center = Vector3.up * (height * 0.5f);
        }
        GoTo(startSpot);
        BuildModel();
        SetMood(startMood, true);
        ShowOrHide();
    }

    private void OnValidate() { if (Application.isPlaying && _model != null) ShowOrHide(); }

    private void ShowOrHide()
    {
        foreach (Renderer r in _model.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = hidden;
        if (TryGetComponent(out CapsuleCollider body)) body.enabled = !hidden;      // nobody bumps into someone unseen
    }

    private void OnDestroy()
    {
        if (_graph.IsValid()) _graph.Destroy();
        if (Instance == this) Instance = null;
    }

    // ---- What other scripts use -------------------------------------------------

    /// <summary>The model's root under this object: scaled, feet on the ground. ManzmaaActing moves it.</summary>
    public Transform Model => _model;
    public float Height => height;
    /// <summary>Raised whenever she's put at another spot at once (GoTo), so a walk can stop.</summary>
    public event Action Teleported;

    /// <summary>How much of a mood is showing now, 0..1.</summary>
    public float MoodWeight(Mood mood) { MoodLook look = Look(mood); return look != null ? look.Weight : 0f; }

    /// <summary>A bone of the model by name, or null.</summary>
    public Transform Bone(string bone) => _bones.FirstOrDefault(b => string.Equals(b.name, bone, StringComparison.OrdinalIgnoreCase));

    public IReadOnlyList<SkinnedMeshRenderer> Skins => _skins;

    /// <summary>Change the mood, over Mood Seconds or (e.g. behind a fade) at once.</summary>
    public void SetMood(Mood mood, bool instantly = false)
    {
        CurrentMood = mood;
        if (Look(mood) == null) Debug.LogWarning($"ManzmaaCharacter: {mood} isn't in the Moods list.", this);
        if (!instantly) return;
        foreach (MoodLook look in moods) look.Progress = look.mood == mood ? 1f : 0f;
        ShowMood();
    }

    /// <summary>Stand at another spot, at once. Meant for when the screen is black.</summary>
    public void GoTo(Spot spot)
    {
        Transform at = SpotAt(spot);
        if (at == null) { Debug.LogWarning($"ManzmaaCharacter: no place set for the {spot} spot.", this); return; }
        CurrentSpot = spot;
        transform.SetPositionAndRotation(at.position, Quaternion.Euler(0f, at.eulerAngles.y, 0f));
        _headTurn = Vector2.zero;
        LookAsMoodSays();
        Teleported?.Invoke();
    }

    /// <summary>On to another spot's part of the story, on foot: ManzmaaGuide walks her there.</summary>
    public void SetOutFor(Spot spot) => CurrentSpot = spot;

    /// <summary>Stand just here, at once. Meant for when the screen is black.</summary>
    public void StandAt(Vector3 feet, Vector3 facing)
    {
        facing.y = 0f;
        transform.SetPositionAndRotation(feet, facing.sqrMagnitude > 0.001f ? Quaternion.LookRotation(facing) : transform.rotation);
        _headTurn = Vector2.zero;
        Teleported?.Invoke();
    }

    private Transform SpotAt(Spot spot)
    {
        foreach (Place p in spots) if (p.spot == spot) return p.at;
        return null;
    }

    /// <summary>Turn the head to a point in the world (as far as Max Head Turn allows), until told otherwise.</summary>
    public void LookAt(Vector3 point) { _lookPoint = point; _lookAtPlayer = false; }

    /// <summary>Turn the head to the player, whatever the mood, until told otherwise.</summary>
    public void LookAtPlayer() { _lookPoint = null; _lookAtPlayer = true; }

    /// <summary>Back to normal: the mood's Looks At Player decides.</summary>
    public void LookAsMoodSays() { _lookPoint = null; _lookAtPlayer = false; }

    // ---- Model --------------------------------------------------------------------

    private MoodLook Look(Mood mood) => moods.FirstOrDefault(m => m.mood == mood);

    private void BuildModel()
    {
        _model = new GameObject("Model").transform;
        _model.SetParent(transform, false);
        _model.localRotation = Quaternion.Euler(0f, modelYaw, 0f);

        if (modelPrefab == null) Debug.LogWarning("ManzmaaCharacter: no Model Prefab.", this);
        GameObject body = modelPrefab != null ? Add(modelPrefab) : null;
        if (body != null)
        {
            _skins = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            _bones = body.GetComponentsInChildren<Transform>(true);
            _rest = _bones.Select(b => b.localRotation).ToArray();
            _head = _bones.FirstOrDefault(b => string.Equals(b.name, headBone, StringComparison.OrdinalIgnoreCase));
            foreach (MoodLook look in moods) ReadPose(look);
            StartAnimations(body);
        }

        foreach (MoodLook look in moods)
        {
            if (look.poseModel == null) continue;
            look.Body = Add(look.poseModel);
            look.Body.SetActive(false);
        }
    }

    /// <summary>Adds a model at the right size, with its feet on the ground and its middle on the spot.</summary>
    private GameObject Add(GameObject prefab)
    {
        GameObject body = Instantiate(prefab, _model);
        body.transform.SetLocalPositionAndRotation(Vector3.zero, prefab.transform.localRotation);
        foreach (Collider c in body.GetComponentsInChildren<Collider>(true)) c.enabled = false;   // this object has its own
        if (!Measure(body, out Bounds size) || size.size.y < 0.0001f) return body;

        float scale = height / size.size.y;
        body.transform.localScale *= scale;
        body.transform.localPosition = Quaternion.Inverse(_model.localRotation) * (new Vector3(-size.center.x, -size.min.y, -size.center.z) * scale);
        return body;
    }

    /// <summary>The real size in this object's space. (A skinned renderer's own bounds have extra room.)</summary>
    private bool Measure(GameObject body, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        var baked = new Mesh();
        foreach (Renderer r in body.GetComponentsInChildren<Renderer>())
        {
            Bounds b;
            Matrix4x4 toHere = transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
            if (r is SkinnedMeshRenderer skin)
            {
                if (skin.sharedMesh == null) continue;
                skin.BakeMesh(baked, true);
                baked.RecalculateBounds();
                b = baked.bounds;
            }
            else if (r is MeshRenderer) b = r.localBounds;
            else continue;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = toHere.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)));
                if (!any) { bounds = new Bounds(corner, Vector3.zero); any = true; }
                else bounds.Encapsulate(corner);
            }
        }
        Destroy(baked);
        return any;
    }

    /// <summary>Turns the bones once, notes how they end up, and puts them back.</summary>
    private void ReadPose(MoodLook look)
    {
        if (look.animation != null || look.pose.Count == 0) return;
        var missing = new List<string>();
        foreach (BoneTurn t in look.pose)
        {
            Transform bone = _bones.FirstOrDefault(b => string.Equals(b.name, t.bone, StringComparison.OrdinalIgnoreCase));
            if (bone == null) { missing.Add(t.bone); continue; }
            Quaternion turn = transform.rotation * Quaternion.Euler(t.turn) * Quaternion.Inverse(transform.rotation);
            bone.rotation = turn * bone.rotation;
        }
        if (missing.Count > 0)
            Debug.LogWarning($"ManzmaaCharacter: {modelPrefab.name} has no bones named {string.Join(", ", missing)}, so the {look.mood} pose skips them.", this);
        look.Rotations = _bones.Select(b => b.localRotation).ToArray();
        for (int i = 0; i < _bones.Length; i++) _bones[i].localRotation = _rest[i];
    }

    private void StartAnimations(GameObject body)
    {
        MoodLook[] animated = moods.Where(m => m.animation != null).ToArray();
        if (animated.Length == 0) return;
        var animator = body.GetComponentInChildren<Animator>();
        if (animator == null) animator = body.AddComponent<Animator>();
        animator.applyRootMotion = false;

        _graph = PlayableGraph.Create("Manzmaa");
        _mixer = AnimationMixerPlayable.Create(_graph, animated.Length);
        for (int i = 0; i < animated.Length; i++)
        {
            animated[i].Input = i;
            AnimationClip clip = animated[i].animation;
            if (!clip.isLooping) Debug.LogWarning($"ManzmaaCharacter: {clip.name} has no Loop Time, so it stops at its end.", this);
            _graph.Connect(AnimationClipPlayable.Create(_graph, clip), 0, _mixer, i);
        }
        AnimationPlayableOutput.Create(_graph, "Manzmaa", animator).SetSourcePlayable(_mixer);
        _graph.Play();
    }

    // ---- Every frame -----------------------------------------------------------------

    private void Update()
    {
        bool changed = false;
        foreach (MoodLook look in moods)
        {
            float to = look.mood == CurrentMood ? 1f : 0f;
            if (look.Progress == to) continue;
            look.Progress = Mathf.MoveTowards(look.Progress, to, Time.deltaTime / moodSeconds);
            changed = true;
        }
        if (changed) ShowMood();
    }

    /// <summary>Blends the moods by their progress: animations and faces. The bones follow in LateUpdate.</summary>
    private void ShowMood()
    {
        float sum = 0f;
        foreach (MoodLook look in moods) sum += look.Weight = Mathf.SmoothStep(0f, 1f, look.Progress);
        if (sum <= 0f) return;

        bool poseModelShown = false;
        foreach (MoodLook look in moods)
        {
            look.Weight /= sum;
            if (look.Input >= 0) _mixer.SetInputWeight(look.Input, look.Weight);
            if (look.Body == null) continue;
            bool show = look.mood == CurrentMood;        // pose models can't blend, so they change at once
            if (look.Body.activeSelf != show) look.Body.SetActive(show);
            poseModelShown |= show;
        }
        foreach (SkinnedMeshRenderer skin in _skins)
            foreach (MoodLook look in moods)
            {
                int shape = string.IsNullOrEmpty(look.face) || skin.sharedMesh == null ? -1 : skin.sharedMesh.GetBlendShapeIndex(look.face);
                if (shape >= 0) skin.SetBlendShapeWeight(shape, look.Weight * 100f);
            }
        if (_bones.Length > 0 && _bones[0].gameObject.activeSelf == poseModelShown) _bones[0].gameObject.SetActive(!poseModelShown);
    }

    // After the animations have moved the bones.
    private void LateUpdate()
    {
        PoseBones();
        TurnHead();

        float b = breath * 0.5f * (1f - Mathf.Cos(Time.time * 2f * Mathf.PI / breathSeconds));
        _model.localScale = new Vector3(1f + b * 0.4f, 1f + b, 1f + b * 0.4f);
    }

    private void PoseBones()
    {
        float still = 0f;       // the share of the moods that don't have an animation
        foreach (MoodLook look in moods) if (look.Input < 0) still += look.Weight;
        if (still <= 0f) return;
        for (int i = 0; i < _bones.Length; i++)
        {
            Quaternion pose = _rest[i];
            float soFar = 0f;
            foreach (MoodLook look in moods)
            {
                if (look.Weight <= 0f || look.Input >= 0) continue;
                soFar += look.Weight;
                pose = Quaternion.Slerp(pose, look.Rotations != null ? look.Rotations[i] : _rest[i], look.Weight / soFar);
            }
            _bones[i].localRotation = still >= 0.999f ? pose : Quaternion.Slerp(_bones[i].localRotation, pose, still);
        }
    }

    private void TurnHead()
    {
        if (_head == null) return;
        float amount = 0f;
        foreach (MoodLook look in moods) amount += look.Weight * look.looksAtPlayer;
        if (_lookPoint.HasValue || _lookAtPlayer) amount = 1f;

        Vector2 want = Vector2.zero;
        if (amount > 0f && (_lookPoint.HasValue || FindPlayer()))
        {
            Vector3 target = _lookPoint ?? _player.position;
            Vector3 to = transform.InverseTransformDirection(target - HeadPosition);
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            // Nobody turns their head right round: someone far behind isn't looked at.
            if (Mathf.Abs(yaw) < 120f) want = new Vector2(Mathf.Clamp(yaw, -maxHeadTurn, maxHeadTurn), Mathf.Clamp(pitch, -20f, 20f)) * amount;
        }
        _headTurn = Vector2.Lerp(_headTurn, want, 1f - Mathf.Exp(-4f * Time.deltaTime));
        if (_headTurn.sqrMagnitude < 0.01f) return;
        _head.rotation = Quaternion.AngleAxis(_headTurn.x, transform.up)
                       * Quaternion.AngleAxis(_headTurn.y, transform.right) * _head.rotation;
    }

    private bool FindPlayer()
    {
        if (_player == null && Camera.main != null) _player = Camera.main.transform;
        return _player != null;
    }

    // ---- Testing and the Scene view -------------------------------------------------

    [ContextMenu("Test: Worried (Play mode)")] private void TestWorried() { if (Application.isPlaying) SetMood(Mood.Worried); }
    [ContextMenu("Test: Hopeful (Play mode)")] private void TestHopeful() { if (Application.isPlaying) SetMood(Mood.Hopeful); }
    [ContextMenu("Test: Happy (Play mode)")] private void TestHappy() { if (Application.isPlaying) SetMood(Mood.Happy); }

    [ContextMenu("Test: Next Spot (Play mode)")]
    private void TestNextSpot()
    {
        if (Application.isPlaying) GoTo((Spot)(((int)CurrentSpot + 1) % Enum.GetValues(typeof(Spot)).Length));
    }

#if UNITY_EDITOR
    // The model is only there in Play mode, so the Scene view shows where it will stand.
    private void OnDrawGizmos()
    {
        if (Application.isPlaying) return;
        foreach (Place place in spots)
        {
            if (place.at == null) continue;
            Gizmos.matrix = Matrix4x4.TRS(place.at.position, Quaternion.Euler(0f, place.at.eulerAngles.y, 0f), Vector3.one);
            Gizmos.color = place.spot == startSpot ? new Color(1f, 0.5f, 0.1f) : new Color(0.2f, 0.6f, 0.9f);
            Gizmos.DrawWireCube(Vector3.up * (height * 0.5f), new Vector3(0.6f, height, 0.5f));
            Gizmos.DrawLine(Vector3.up * 0.05f, new Vector3(0f, 0.05f, 0.7f));
            UnityEditor.Handles.Label(place.at.position + Vector3.up * (height + 0.1f), "Manzmaa: " + place.spot);
        }
    }
#endif
}
