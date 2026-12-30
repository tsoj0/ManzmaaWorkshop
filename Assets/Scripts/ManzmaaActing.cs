using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Brings Manzmaa to life on top of <see cref="ManzmaaCharacter"/> (same object): blinking, faces per mood,
/// a mouth that moves while she speaks, small idle movements, gestures, turning to the player, and walking.
/// <see cref="ManzmaaGuide"/> tells her where to go.
///
/// Everything is made in code from the model's bones and blend shapes, so it needs no animation clips.
/// The character script poses the bones first; this adds to that pose in the same frame.
/// </summary>
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(ManzmaaCharacter))]
public class ManzmaaActing : MonoBehaviour
{
    public static ManzmaaActing Instance { get; private set; }

    public enum Gesture { None, Talk, Wave, Nod, Clap, Cheer, Beckon, Point, Shear, Beat, Push, Pull, Pour, Gather, Stir }

    [Header("Bones")]
    [Tooltip("Put before each bone name (Mixamo rigs: mixamorig:).")]
    [SerializeField] private string bonePrefix = "mixamorig:";

    [Header("Speaking")]
    [Tooltip("Letters per second, also how fast the bubble's text appears.")]
    [SerializeField, Min(5f)] private float lettersPerSecond = 24f;
    [Tooltip("She turns her whole body to the player when they're further round than this (degrees).")]
    [SerializeField, Range(5f, 120f)] private float turnBodyAt = 35f;

    [Header("Walking")]
    [Tooltip("Her own walking area, which goes round the furniture (Tools/Manzmaa/Bake Manzmaa's Paths fills this in).")]
    [SerializeField] private int agentType;
    [SerializeField, Min(0.1f)] private float walkSpeed = 1.3f;
    [Tooltip("With a long way to go she hurries, up to this speed (m/s).")]
    [SerializeField, Min(0.1f)] private float hurrySpeed = 2f;
    [Tooltip("She waits for the player when they fall this far (m) behind.")]
    [SerializeField, Min(3f)] private float waitFrom = 6.5f;
    [Tooltip("How far (degrees) her legs swing to each side.")]
    [SerializeField, Range(10f, 45f)] private float legSwing = 28f;

    /// <summary>True while her mouth is moving.</summary>
    public bool IsSpeaking => Time.time < _speakUntil;
    public bool IsWalking => _path.Count > 0;
    /// <summary>What the player should do now: between her words she looks at it, and at the player again.</summary>
    public Transform Subject { get; set; }
    public float LettersPerSecond => lettersPerSecond;
    /// <summary>She turns to this and keeps looking at it while she isn't speaking (the ger being built). Null = the player.</summary>
    public Transform Watching { get; set; }
    /// <summary>True while a line is being said, and a moment after it.</summary>
    private bool Watches => Watching != null && !_speechLook;

    private ManzmaaCharacter _her;
    private Transform _player;
    private Transform _hips, _spine, _chest, _neck, _head;
    private readonly Transform[] _upperArm = new Transform[2], _foreArm = new Transform[2], _hand = new Transform[2];   // 0 left, 1 right
    private readonly Transform[] _thigh = new Transform[2], _shin = new Transform[2];

    private struct Shape { public SkinnedMeshRenderer skin; public int index; public float now; }
    private readonly Dictionary<string, Shape> _shapes = new Dictionary<string, Shape>();

    private float _speakUntil, _nextBlink, _blinkAt = -1f;
    private Gesture _gesture;            // the one playing (or fading out)
    private float _gestureFrom, _gestureUntil, _gestureWeight;
    private Gesture _queued; private float _queuedSeconds;
    private Transform _pointAt;
    private bool _speechLook;            // the head is on the player because she speaks
    private Transform _bowl;             // in her hands while she drinks
    private Vector3 _bowlHome;
    private Quaternion _bowlTurn;
    private bool _drinking;
    private float _drinkFrom, _bowlTaken; // 0 on the table .. 1 in her hands
    private readonly List<Vector3> _path = new List<Vector3>();
    private NavMeshPath _way;
    private float _speed;                // m/s now
    private float _walk, _stride;        // 0..1 how much she's walking; the walk cycle, by the distance walked
    private float _leg = 0.5f;           // hip to ground (m)
    private float _waitingSince = -1f, _waitAgainAt = float.MaxValue;
    private GerDoor[] _doors;
    private float _nextDoor, _nextGlance;
    private float _heldUp, _straightUntil;
    private bool _glancing;              // looking at the subject
    private float _seed;
    private int _groundMask;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        _her = GetComponent<ManzmaaCharacter>();
        _her.Teleported += OnTeleported;
        _seed = Random.value * 10f;
        _groundMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Furniture") & ~(1 << KitchenItem.GrabLayer);
        _way = new NavMeshPath();
    }

    private void OnDestroy()
    {
        if (_her != null) _her.Teleported -= OnTeleported;
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        _hips = Find("Hips"); _spine = Find("Spine"); _chest = Find("Spine2"); _neck = Find("Neck"); _head = Find("Head");
        for (int s = 0; s < 2; s++)
        {
            string side = s == 0 ? "Left" : "Right";
            _upperArm[s] = Find(side + "Arm"); _foreArm[s] = Find(side + "ForeArm"); _hand[s] = Find(side + "Hand");
            _thigh[s] = Find(side + "UpLeg"); _shin[s] = Find(side + "Leg");
        }
        foreach (SkinnedMeshRenderer skin in _her.Skins)
        {
            if (skin.sharedMesh == null || skin.sharedMesh.blendShapeCount < 5) continue;   // the face; the brows follow it
            for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
            {
                string shape = skin.sharedMesh.GetBlendShapeName(i);
                int dot = shape.LastIndexOf('.');
                _shapes[dot >= 0 ? shape.Substring(dot + 1) : shape] = new Shape { skin = skin, index = i };
            }
        }
        _nextBlink = Time.time + 2f;
        if (_thigh[0] != null) _leg = Mathf.Max(0.15f, _thigh[0].position.y - transform.position.y);
        _doors = FindObjectsByType<GerDoor>();
    }

    private Transform Find(string bone) => _her.Bone(bonePrefix + bone);

    // ---- What other scripts use -------------------------------------------------

    /// <summary>Speak a line: the mouth moves for as long as it takes, she looks at the player, and shows
    /// <paramref name="gesture"/> with it. <paramref name="pointAt"/> is for the Point gesture.</summary>
    public void Speak(string line, Gesture gesture = Gesture.Talk, Transform pointAt = null)
    {
        float seconds = Mathf.Clamp((line ?? "").Length / lettersPerSecond, 1f, 8f);
        _speakUntil = Time.time + seconds;
        _speechLook = true;
        _her.LookAtPlayer();
        _pointAt = pointAt;
        if (gesture == Gesture.Talk || gesture == Gesture.None) Play(Gesture.Talk, seconds);
        else
        {
            // Show it first, then go on talking with her hands.
            Play(gesture, Mathf.Max(2.6f, seconds * 0.6f));
            Queue(Gesture.Talk, seconds * 0.4f);
        }
    }

    public void StopSpeaking()
    {
        _speakUntil = Mathf.Min(_speakUntil, Time.time);
        if (_gesture == Gesture.Talk) _gestureUntil = Mathf.Min(_gestureUntil, Time.time);
        if (_queued == Gesture.Talk) _queued = Gesture.None;
    }

    public void Play(Gesture gesture, float seconds)
    {
        _queued = Gesture.None;
        if (_gestureWeight > 0.05f && _gesture != gesture) { _gestureUntil = Time.time; Queue(gesture, seconds); return; }
        Begin(gesture, seconds);
    }

    /// <summary>Takes this bowl in both hands and drinks from it, sip by sip, until <see cref="StopDrinking"/>.</summary>
    public void StartDrinking(Transform bowl)
    {
        _bowl = bowl;
        _bowlHome = bowl.position;
        _bowlTurn = bowl.rotation;
        _drinking = true;
        _drinkFrom = Time.time;
    }

    /// <summary>Puts the bowl back where it stood.</summary>
    public void StopDrinking() => _drinking = false;

    private void Queue(Gesture gesture, float seconds) { _queued = gesture; _queuedSeconds = seconds; }

    private void Begin(Gesture gesture, float seconds)
    {
        _gesture = gesture;
        _gestureFrom = Time.time;
        _gestureUntil = Time.time + seconds;
    }

    private void OnTeleported()
    {
        StandStill();
        _walk = _speed = 0f;
        if (IsSpeaking) _her.LookAtPlayer();
    }

    // ---- Turning and walking -----------------------------------------------------

    private void Update()
    {
        if (_player == null && Camera.main != null) _player = Camera.main.transform;

        if (_speechLook && !IsSpeaking && Time.time > _speakUntil + 1.5f)
        {
            _speechLook = false;
            _her.LookAsMoodSays();
        }
        if (_player == null) return;

        Glance();
        bool turning = false;
        if (_path.Count > 0 && !WaitForPlayer()) Walk();
        else { _speed = 0f; turning = FacePlayer(); }
        _walk = Mathf.MoveTowards(_walk, _speed > 0.05f ? 1f : (turning ? 0.45f : 0f), Time.deltaTime * 4f);
        if (turning) _stride += Time.deltaTime * 7f;
    }

    /// <summary>While she isn't speaking she looks at what there is to do, then at the player again.</summary>
    private void Glance()
    {
        if (_speechLook || _bowl != null) return;
        if (Watching != null) { _nextGlance = Time.time; _glancing = false; _her.LookAt(Watching.position); return; }
        if (Subject == null)
        {
            if (_nextGlance > 0f) { _nextGlance = 0f; _glancing = false; _her.LookAsMoodSays(); }
            return;
        }
        if (Time.time >= _nextGlance)
        {
            _glancing = !_glancing;
            _nextGlance = Time.time + (_glancing ? Random.Range(1.5f, 2.5f) : Random.Range(3f, 6f));
            if (!_glancing) _her.LookAtPlayer();
        }
        if (_glancing) _her.LookAt(Subject.position);
    }

    private NavMeshQueryFilter Floor => new NavMeshQueryFilter { agentTypeID = agentType, areaMask = NavMesh.AllAreas };

    /// <summary>The nearest place to <paramref name="at"/> where she can stand.</summary>
    public bool OnFloor(Vector3 at, float within, out Vector3 floor)
    {
        bool found = NavMesh.SamplePosition(at, out NavMeshHit hit, within, Floor);
        floor = found ? hit.position : at;
        return found;
    }

    /// <summary>Walk to a place, round the furniture. False if there's no way there.</summary>
    public bool WalkTo(Vector3 place)
    {
        if (!OnFloor(transform.position, 2f, out Vector3 from) || !OnFloor(place, 1f, out Vector3 to)) return false;
        if (!NavMesh.CalculatePath(from, to, Floor, _way) || _way.status != NavMeshPathStatus.PathComplete) return false;
        _path.Clear();
        Vector3[] corners = _way.corners;
        for (int c = 1; c < corners.Length; c++) _path.Add(corners[c]);
        return true;
    }

    /// <summary>How far (m) it is on foot from one place to another, round what's in the way. Infinity if there's no way.</summary>
    public float WayLength(Vector3 from, Vector3 to)
    {
        if (!OnFloor(from, 2f, out from) || !OnFloor(to, 2f, out to)) return float.PositiveInfinity;
        if (!NavMesh.CalculatePath(from, to, Floor, _way) || _way.status != NavMeshPathStatus.PathComplete) return float.PositiveInfinity;
        float length = 0f;
        Vector3[] corners = _way.corners;
        for (int c = 1; c < corners.Length; c++) length += Flat(corners[c] - corners[c - 1]).magnitude;
        return length;
    }

    /// <summary>True if nothing stands on the floor between the two places (a fence, a cupboard).</summary>
    public bool IsOpen(Vector3 from, Vector3 to) => !NavMesh.Raycast(from, to, out NavMeshHit _, Floor);

    public void StandStill()
    {
        _path.Clear();
        _waitingSince = -1f;
        _waitAgainAt = float.MaxValue;
    }

    /// <summary>What's left of the way (m).</summary>
    private float Left()
    {
        float left = 0f;
        Vector3 from = transform.position;
        foreach (Vector3 corner in _path) { left += Flat(corner - from).magnitude; from = corner; }
        return left;
    }

    /// <summary>On a long way she stops and beckons when the player has fallen behind, for a few seconds at most.</summary>
    private bool WaitForPlayer()
    {
        float behind = Flat(_player.position - transform.position).magnitude;
        if (_waitingSince >= 0f)
        {
            if (behind > 4.5f && Time.time - _waitingSince < 7f) return true;
            _waitingSince = -1f;
            _waitAgainAt = Left() - 7f;
            return false;
        }
        if (behind < waitFrom) return false;
        float left = Left();
        Vector3 end = _path[_path.Count - 1];
        if (left < 4f || left > _waitAgainAt || Flat(_player.position - end).magnitude < Flat(transform.position - end).magnitude) return false;
        _waitingSince = Time.time;
        Play(Gesture.Beckon, 3f);
        return true;
    }

    private void Walk()
    {
        Vector3 to = Flat(_path[0] - transform.position);
        while (to.magnitude < 0.1f)
        {
            _path.RemoveAt(0);
            if (_path.Count == 0) { StandStill(); return; }
            to = Flat(_path[0] - transform.position);
        }
        float left = Left();
        Vector3 way = to.normalized;
        OpenDoor(way);

        // Round the player, not through them.
        Vector3 player = Flat(_player.position - transform.position);
        float near = Time.time < _straightUntil ? 0f : Mathf.InverseLerp(1.3f, 0.6f, player.magnitude);
        if (near > 0f && left > player.magnitude * 0.7f && Vector3.Dot(way, player.normalized) > 0f)
            way = Quaternion.AngleAxis(-Mathf.Sign(Vector3.SignedAngle(way, player, Vector3.up) + 0.01f) * 80f * near, Vector3.up) * way;

        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), 260f * Time.deltaTime);
        float facing = Mathf.Clamp01(Vector3.Dot(transform.forward, way));
        float want = Mathf.Lerp(walkSpeed, hurrySpeed, Mathf.InverseLerp(4f, 8f, left));
        want = Mathf.Min(want, 0.45f + left * 1.6f) * facing * facing;
        _speed = Mathf.MoveTowards(_speed, want, 4f * Time.deltaTime);

        Vector3 from = transform.position, at = from + way * Mathf.Min(to.magnitude, _speed * Time.deltaTime);
        if (OnFloor(at, 0.6f, out Vector3 floor)) { at.x = floor.x; at.z = floor.z; }
        at.y = Mathf.Lerp(from.y, Ground(at), 1f - Mathf.Exp(-12f * Time.deltaTime));
        transform.position = at;

        // Held up between the player and the furniture: straight on, close by the player.
        bool heldUp = Flat(at - from).magnitude < 0.3f * walkSpeed * Time.deltaTime && Vector3.Angle(transform.forward, way) < 45f;
        _heldUp = heldUp ? _heldUp + Time.deltaTime : 0f;
        if (_heldUp > 0.6f) { _heldUp = 0f; if (Time.time < _straightUntil) StandStill(); else _straightUntil = Time.time + 2.5f; }

        // One step for every step's length, so her feet don't slide.
        _stride += Flat(at - from).magnitude / (2f * _leg * Mathf.Sin(Swing * Mathf.Deg2Rad)) * Mathf.PI;
    }

    /// <summary>Longer steps when she's faster (degrees).</summary>
    private float Swing => legSwing * Mathf.Lerp(0.6f, 1.15f, Mathf.InverseLerp(0.3f, hurrySpeed, _speed));

    /// <summary>Opens a closed door that's on her way.</summary>
    private void OpenDoor(Vector3 way)
    {
        if (Time.time < _nextDoor) return;
        _nextDoor = Time.time + 0.2f;
        var ahead = new Ray(transform.position + Vector3.up * 0.9f, way);
        foreach (GerDoor door in _doors)
            if (door != null && !door.IsOpen && door.TryGetComponent(out Collider leaf) && !leaf.isTrigger && leaf.bounds.IntersectRay(ahead, out float away) && away < 1.6f)
                door.SetOpen(true);
    }

    /// <summary>Turns the body when the player is too far round for just the head. True while turning.</summary>
    private bool _turning;
    private bool FacePlayer()
    {
        if (_her.CurrentSpot == ManzmaaCharacter.Spot.Arrival && !_speechLook && Watching == null) return _turning = false;   // she looks at the bare walls
        if (_her.CurrentSpot == ManzmaaCharacter.Spot.Table) return _turning = false;                     // sitting: only her head turns
        Vector3 to = Flat((Watches ? Watching.position : _player.position) - transform.position);
        if (to.sqrMagnitude < 0.05f) return _turning = false;
        float angle = Vector3.Angle(Flat(transform.forward), to);
        if (!_turning && angle > turnBodyAt) _turning = true;
        if (_turning && angle < 4f) _turning = false;
        if (_turning) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 130f * Time.deltaTime);
        return _turning;
    }

    private float Ground(Vector3 at)
    {
        Vector3 from = new Vector3(at.x, transform.position.y + 1.2f, at.z);
        float best = float.NegativeInfinity;
        // The highest floor under her that isn't herself or a hand-held thing.
        foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 4f, _groundMask, QueryTriggerInteraction.Ignore))
            if (hit.rigidbody == null && !hit.transform.IsChildOf(transform) && hit.normal.y > 0.6f && hit.point.y > best) best = hit.point.y;
        return best > float.NegativeInfinity ? best : transform.position.y;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // ---- The body, after ManzmaaCharacter has posed it ------------------------------

    private void LateUpdate()
    {
        if (_her.Model == null) return;
        float t = Time.time;

        // Gesture in, out, next.
        bool on = t < _gestureUntil && _gesture != Gesture.None;
        _gestureWeight = Mathf.MoveTowards(_gestureWeight, on ? 1f : 0f, Time.deltaTime * 3.5f);
        if (!on && _gestureWeight <= 0.02f && _queued != Gesture.None) { Begin(_queued, _queuedSeconds); _queued = Gesture.None; }

        float happy = _her.MoodWeight(ManzmaaCharacter.Mood.Happy), worried = _her.MoodWeight(ManzmaaCharacter.Mood.Worried);
        float s = t + _seed;

        // Idle: weight from one foot to the other, small nods, more bounce when she's happy.
        float sway = Mathf.Sin(s * 0.9f) * Mathf.Lerp(1.4f, 2.6f, happy);
        float bob = 0f, roll = sway * 0.6f;

        // At the table she sits on the stool: legs forward and down, and no rocking on her feet.
        bool seated = _her.CurrentSpot == ManzmaaCharacter.Spot.Table;
        if (seated)
        {
            sway *= 0.4f;
            roll = 0f;
            for (int a = 0; a < 2; a++)
            {
                Turn(_thigh[a], -sitThigh, 0f, 0f);
                Turn(_shin[a], sitShin, 0f, 0f);
            }
        }
        Turn(_spine, 0f, Mathf.Sin(s * 0.53f) * 3f, -sway * 0.5f);
        Turn(_head, Mathf.Sin(s * 0.7f) * 1.5f + worried * 3f, Mathf.Sin(s * 0.37f) * 3f, Mathf.Sin(s * 0.61f) * (2f + 2f * happy));
        for (int a = 0; a < 2; a++) Turn(_upperArm[a], Mathf.Sin(s * 1.1f + a * 1.7f) * 2.5f, 0f, (a == 0 ? 1f : -1f) * Mathf.Sin(s * 0.8f + a) * 1.5f);

        // Walking: a cheerful waddle. The foot on the ground goes back evenly, the other one is lifted forward.
        if (_walk > 0.001f)
        {
            float swing = Mathf.Sin(_stride), reach = Swing * _walk;
            for (int a = 0; a < 2; a++)
            {
                float phase = _stride + a * Mathf.PI, k = Mathf.Asin(0.96f * Mathf.Sin(phase)) / 1.287f;
                Turn(_thigh[a], -k * reach, 0f, 0f);
                Turn(_shin[a], Mathf.Max(0f, Mathf.Cos(phase)) * 38f * _walk, 0f, 0f);
                Turn(_upperArm[a], k * 24f * _walk, 0f, 0f);
            }
            Turn(_spine, 3f * _walk, swing * 5f * _walk, 0f);
            roll += swing * 3.5f * _walk;
            bob += Mathf.Abs(Mathf.Cos(_stride)) * 0.025f * _walk;
        }

        if (_gestureWeight > 0.001f) bob += Gestures(t - _gestureFrom, Mathf.SmoothStep(0f, 1f, _gestureWeight));

        // Speaking: little beats of the head.
        if (IsSpeaking) Turn(_head, Mathf.Sin(t * 5.3f) * 2.5f, Mathf.Sin(t * 2.1f) * 3f, Mathf.Sin(t * 3.1f) * 2f);

        Drink(t);
        if (seated) bob *= 0.25f;

        _her.Model.localPosition = Vector3.up * bob;
        _her.Model.localRotation = Quaternion.Euler(0f, 0f, roll);
        Face(t, happy, worried);
    }

    [Header("Sitting at the table")]
    [Tooltip("How far (degrees) her thighs come forward, and her shins bend down from there.")]
    [SerializeField] private float sitThigh = 78f, sitShin = 72f;

    [Header("Drinking")]
    [Tooltip("The middle of her lips in the head bone's own space.")]
    [SerializeField] private Vector3 lips = new Vector3(0f, 0.062f, 0.468f);
    [Tooltip("The bowl's rim: height above its bottom and half its width (m).")]
    [SerializeField] private Vector2 bowlRim = new Vector2(0.069f, 0.073f);
    [Tooltip("How far (degrees) her head bows to the bowl, and the bowl tips to her.")]
    [SerializeField] private float bow = 20f, tip = 24f;

    private float _sip;      // 0 bowl held at her chest .. 1 rim on her lips

    private void Drink(float t)
    {
        _sip = 0f;
        if (_bowl == null) return;
        _bowlTaken = Mathf.MoveTowards(_bowlTaken, _drinking ? 1f : 0f, Time.deltaTime * 1.1f);
        float take = Mathf.SmoothStep(0f, 1f, _bowlTaken);
        if (!_drinking && _bowlTaken <= 0f)
        {
            _bowl.SetPositionAndRotation(_bowlHome, _bowlTurn);
            _bowl = null;
            _her.LookAsMoodSays();
            return;
        }

        // Up to the lips, a sip, and down again. The head comes down to the bowl as it comes up.
        float c = Mathf.Repeat(t - _drinkFrom - 1f, 5f);
        _sip = t - _drinkFrom < 1f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Min(c / 0.9f, (3.6f - c) / 0.9f)) * take;
        if (_sip > 0.05f) _her.LookAt(_head.position + transform.forward * 2f); else _her.LookAtPlayer();
        Turn(_spine, 4f * _sip, 0f, 0f);
        Turn(_head, bow * _sip + 6f * take * (1f - _sip), 0f, 0f);

        // The near side of the rim is what touches her lips.
        Quaternion facing = transform.rotation, tipped = facing * Quaternion.Euler(-tip * _sip, 0f, 0f);
        Vector3 mouth = _head.TransformPoint(lips);
        Vector3 sipping = mouth - tipped * new Vector3(0f, bowlRim.x, -bowlRim.y);
        Vector3 resting = mouth + facing * new Vector3(0f, -0.3f, 0.14f);
        Vector3 at = Vector3.Lerp(_bowlHome, Vector3.Lerp(resting, sipping, _sip), take);
        at.y += 0.12f * Mathf.Sin(take * Mathf.PI);      // over the table's edge
        _bowl.SetPositionAndRotation(at, Quaternion.Slerp(Quaternion.identity, tipped * Quaternion.Inverse(facing), take) * _bowlTurn);
        // A hand at each side of the bowl, a little under it.
        for (int a = 0; a < 2; a++) Reach(a, at + facing * new Vector3((a == 0 ? -1f : 1f) * handsApart.x, handsApart.y, handsApart.z), take);
    }

    [Tooltip("Her wrists from the middle of the bowl's bottom (m): out, up, forward.")]
    [SerializeField] private Vector3 handsApart = new Vector3(0.17f, 0f, -0.05f);

    /// <summary>Bends an arm so the hand gets to a point in the world, or as near as it can.</summary>
    private void Reach(int side, Vector3 to, float weight)
    {
        Transform upper = _upperArm[side], fore = _foreArm[side], hand = _hand[side];
        if (upper == null || fore == null || hand == null) return;
        float a = Vector3.Distance(upper.position, fore.position), b = Vector3.Distance(fore.position, hand.position);
        Vector3 way = to - upper.position;
        float d = Mathf.Clamp(way.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.002f);
        way.Normalize();
        Vector3 out_ = Vector3.ProjectOnPlane(-transform.up + transform.right * (side == 0 ? -0.9f : 0.9f), way).normalized;   // the elbow: down and out
        float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        Vector3 elbow = way * (a * cos) + out_ * (a * Mathf.Sqrt(1f - cos * cos));
        Vector3 end = upper.position + way * d;
        AimWorld(upper, fore, elbow, weight);
        AimWorld(fore, hand, Vector3.Lerp(hand.position, end, weight) - fore.position, weight);
    }

    /// <summary>Turns a bone by degrees as seen from her: X bends forward, Y turns to her right, Z tilts to her left.</summary>
    private void Turn(Transform bone, float x, float y, float z)
    {
        if (bone == null) return;
        bone.rotation = transform.rotation * Quaternion.Euler(x, y, z) * Quaternion.Inverse(transform.rotation) * bone.rotation;
    }

    /// <summary>Points a limb the way of <paramref name="want"/> (her space, X always outward from her side).</summary>
    private void Aim(Transform bone, Transform end, int side, Vector3 want, float weight)
    {
        if (bone == null || end == null) return;
        if (side == 0) want.x = -want.x;
        AimWorld(bone, end, transform.TransformDirection(want), weight);
    }

    private static void AimWorld(Transform bone, Transform end, Vector3 want, float weight)
    {
        if (bone == null || end == null) return;
        Quaternion to = Quaternion.FromToRotation(end.position - bone.position, want);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, to, weight) * bone.rotation;
    }

    private void Arm(int side, Vector3 upper, Vector3 fore, float w)
    {
        Aim(_upperArm[side], _foreArm[side], side, upper, w);
        Aim(_foreArm[side], _hand[side], side, fore, w);
    }

    /// <summary>The gesture at <paramref name="t"/> seconds, by weight. Returns how much she hops.</summary>
    private float Gestures(float t, float w)
    {
        switch (_gesture)
        {
            case Gesture.Talk:
            {
                float a = Mathf.Sin(t * 3.1f), b = Mathf.Sin(t * 2.3f + 1.4f);
                Arm(1, new Vector3(0.65f, -0.75f, 0.35f), new Vector3(0.1f + 0.25f * b, 0.25f + 0.35f * a, 1f), w);
                Arm(0, new Vector3(0.65f, -0.8f, 0.3f), new Vector3(0.1f + 0.2f * a, 0.1f + 0.3f * b, 1f), w * 0.8f);
                break;
            }
            case Gesture.Wave:
                Arm(1, new Vector3(0.9f, 0.25f, 0.35f), new Vector3(0.15f + 0.6f * Mathf.Sin(t * 9f), 1f, 0.25f), w);
                Turn(_spine, 0f, 0f, 4f * w);
                break;
            case Gesture.Nod:
                Turn(_head, (1f - Mathf.Cos(t * 7f)) * 9f * w, 0f, 0f);
                break;
            case Gesture.Clap:
            {
                float open = 0.12f + 0.3f * Mathf.Abs(Mathf.Sin(t * 8f));
                for (int a = 0; a < 2; a++) Arm(a, new Vector3(0.65f, -0.45f, 0.65f), new Vector3(-0.75f + open, 0.35f, 0.8f), w);
                return Mathf.Abs(Mathf.Sin(t * 4f)) * 0.03f * w;
            }
            case Gesture.Cheer:
            {
                float up = 0.9f + 0.2f * Mathf.Sin(t * 8f);
                for (int a = 0; a < 2; a++) Arm(a, new Vector3(0.8f, 0.55f * up, 0.15f), new Vector3(0.35f, 1f, 0.1f), w);
                return Mathf.Abs(Mathf.Sin(t * 6f)) * 0.08f * w;
            }
            case Gesture.Beckon:
                Arm(1, new Vector3(0.6f, -0.3f, 0.8f), new Vector3(0f, 0.6f + 0.6f * Mathf.Sin(t * 6f), 0.8f), w);
                break;
            case Gesture.Point:
                PointWithArm(t, w);
                break;
            case Gesture.Shear:     // the clippers glide along the wool
                Arm(1, new Vector3(0.5f, -0.6f, 0.7f), new Vector3(-0.25f + 0.55f * Mathf.Sin(t * 3.5f), -0.15f, 1f), w);
                Arm(0, new Vector3(0.5f, -0.7f, 0.6f), new Vector3(-0.2f, 0f, 1f), w);
                Turn(_spine, 8f * w, 0f, 0f);
                break;
            case Gesture.Beat:      // one stick, then the other
                for (int a = 0; a < 2; a++)
                {
                    float hit = Mathf.Sin(t * 7f + a * Mathf.PI);
                    Arm(a, new Vector3(0.6f, 0.1f + 0.45f * hit, 0.7f), new Vector3(0f, 0.2f + 0.9f * hit, 1f), w);
                }
                Turn(_spine, (4f + 5f * Mathf.Abs(Mathf.Sin(t * 7f))) * w, 0f, 0f);
                break;
            case Gesture.Push:
            case Gesture.Pull:
            {
                float k = Mathf.Repeat(t * 0.7f, 1f);
                k = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 1.4f));
                if (_gesture == Gesture.Pull) k = 1f - k;
                for (int a = 0; a < 2; a++) Arm(a, Vector3.Lerp(new Vector3(0.6f, -0.8f, -0.2f), new Vector3(0.4f, -0.25f, 0.9f), k), new Vector3(-0.1f, 0.05f, 1f), w);
                Turn(_spine, Mathf.Lerp(-6f, 10f, k) * w, 0f, 0f);
                break;
            }
            case Gesture.Pour:
            {
                float tip = 0.5f + 0.5f * Mathf.Sin(t * 2.4f);
                Arm(1, new Vector3(0.7f, 0.05f, 0.7f), new Vector3(-0.3f, Mathf.Lerp(0.7f, -0.35f, tip), 0.9f), w);
                Turn(_spine, 0f, 0f, 5f * tip * w);
                break;
            }
            case Gesture.Gather:    // bend, pick up, drop in the basket
            {
                float down = 0.5f + 0.5f * Mathf.Sin(t * 2.6f);
                Turn(_spine, 26f * down * w, 0f, 0f);
                Arm(1, Vector3.Lerp(new Vector3(0.6f, -0.3f, 0.7f), new Vector3(0.3f, -0.9f, 0.6f), down), Vector3.Lerp(new Vector3(-0.4f, 0.5f, 0.8f), new Vector3(0f, -0.8f, 0.7f), down), w);
                break;
            }
            case Gesture.Stir:
                Arm(1, new Vector3(0.5f, -0.4f, 0.8f), new Vector3(-0.2f + 0.35f * Mathf.Cos(t * 4f), -0.15f, 0.8f + 0.25f * Mathf.Sin(t * 4f)), w);
                break;
        }
        return 0f;
    }

    private void PointWithArm(float t, float w)
    {
        if (_pointAt == null) { Arm(1, new Vector3(0.4f, -0.1f, 1f), new Vector3(0.2f, 0.05f, 1f), w); return; }
        Vector3 local = transform.InverseTransformPoint(_pointAt.position);
        int side = local.x < 0f ? 0 : 1;
        if (_upperArm[side] == null) return;
        // The nearest way she can reach: never through her own back.
        Vector3 dir = transform.InverseTransformDirection((_pointAt.position - _upperArm[side].position).normalized);
        if (dir.z < 0.05f) dir = new Vector3(Mathf.Sign(dir.x), dir.y, 0.05f);
        dir.y = Mathf.Clamp(dir.y, -0.6f, 0.6f) + 0.05f * Mathf.Sin(t * 5f);
        Vector3 world = transform.TransformDirection(dir.normalized);
        AimWorld(_upperArm[side], _foreArm[side], world, w);
        AimWorld(_foreArm[side], _hand[side], world, w);
    }

    // ---- The face ----------------------------------------------------------------

    private void Face(float t, float happy, float worried)
    {
        if (_shapes.Count == 0) return;
        float hopeful = _her.MoodWeight(ManzmaaCharacter.Mood.Hopeful);
        bool speaking = IsSpeaking && _sip < 0.3f;     // not with the bowl at her lips
        bool cheering = _gestureWeight > 0.5f && (_gesture == Gesture.Cheer || _gesture == Gesture.Clap || _gesture == Gesture.Wave);
        float joy = Mathf.Clamp01(happy + (cheering ? 0.5f : 0f));

        // Blink every few seconds, now and then twice.
        if (_blinkAt < 0f && t >= _nextBlink) { _blinkAt = t; }
        float blink = 0f;
        if (_blinkAt >= 0f)
        {
            float b = (t - _blinkAt) / 0.18f;
            blink = b < 1f ? Mathf.Sin(b * Mathf.PI) : 0f;
            if (b >= 1f) { _blinkAt = -1f; _nextBlink = t + (Random.value < 0.2f ? 0.15f : Random.Range(2.2f, 5f)); }
        }
        float eyes = Mathf.Lerp(joy * (0.45f + 0.15f * Mathf.Sin(t * 0.6f)), 0.85f, _sip);     // she enjoys it
        Set("eyesSmile", eyes, 8f);
        Set("eyeBlink", blink * (1f - eyes * 0.7f), 60f);

        // Brows: up for a new thought, sad when she's worried.
        float lift = Mathf.Clamp01(Mathf.PerlinNoise(t * 0.5f, _seed) * 1.6f - 0.7f);
        Set("browSad", worried * 0.85f, 5f);
        Set("browUp", Mathf.Clamp01(hopeful * 0.25f + happy * 0.2f + lift * 0.4f + (speaking ? 0.25f * Mathf.Abs(Mathf.Sin(t * 1.7f)) : 0f)) * (1f - worried * 0.6f), 6f);

        float quiet = (speaking ? 0.45f : 1f) * (1f - 0.8f * _sip);    // leave the mouth room to speak
        Set("mouthSmile", (hopeful * 0.4f + joy * 0.85f) * quiet, 6f);
        Set("mouthSad", worried * 0.7f * quiet, 6f);

        // The mouth: from one sound to the next, with short pauses between words.
        float word = Mathf.PerlinNoise(t * 3.1f, _seed + 3f) > 0.3f ? 1f : 0f;
        int sound = speaking ? (int)(Mathf.PerlinNoise(t * 7f, _seed + 9f) * 9.99f) % 5 : -1;
        for (int i = 0; i < Sounds.Length; i++) Set(Sounds[i], i == sound ? 0.75f * word : i == 4 ? 0.45f * _sip : 0f, 16f);     // 4: lips round the rim
        Set("mouthOpen", speaking ? word * (0.12f + 0.2f * Mathf.Abs(Mathf.Sin(t * 11f))) : (cheering ? 0.35f * _gestureWeight : 0f), 16f);
    }

    private static readonly string[] Sounds = { "viseme_aa", "viseme_E", "viseme_ih", "viseme_oh", "viseme_ou" };

    /// <summary>Moves a blend shape towards 0..1 at a speed (higher = quicker).</summary>
    private void Set(string shape, float to, float speed)
    {
        if (!_shapes.TryGetValue(shape, out Shape s) || s.skin == null) return;
        float next = Mathf.Lerp(s.now, Mathf.Clamp01(to), 1f - Mathf.Exp(-speed * Time.deltaTime));
        if (Mathf.Abs(next - s.now) < 0.0005f) return;
        s.now = next;
        s.skin.SetBlendShapeWeight(s.index, next * 100f);
        _shapes[shape] = s;
    }

    [ContextMenu("Test: Wave (Play mode)")] private void TestWave() { if (Application.isPlaying) Play(Gesture.Wave, 3f); }
    [ContextMenu("Test: Cheer (Play mode)")] private void TestCheer() { if (Application.isPlaying) Play(Gesture.Cheer, 3f); }
    [ContextMenu("Test: Clap (Play mode)")] private void TestClap() { if (Application.isPlaying) Play(Gesture.Clap, 3f); }
    [ContextMenu("Test: Beat (Play mode)")] private void TestBeat() { if (Application.isPlaying) Play(Gesture.Beat, 3f); }
}
