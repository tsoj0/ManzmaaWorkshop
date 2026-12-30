using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The dragging step of the felting: the saddled horse runs a round over the steppe with the wrapped roll tied
/// behind it. The player stays at the table and watches (flying along behind the horse made people dizzy).
///
/// FeltingSequence calls, both under black: <see cref="Harness"/> to tie the roll to the horse, and
/// <see cref="PutBack"/> to undo that. In between <see cref="IsDone"/> tells when the horse has come back.
///
/// The way is the children of "route", in order; move them in the Scene view to change it. The roll starts at
/// the first point, the horse a few metres on, and it stops at the last point.
/// </summary>
public class HorseRide : MonoBehaviour
{
    [SerializeField] private Animator horse;
    [Tooltip("The points of the way. It starts at the first and ends at the last.")]
    [SerializeField] private Transform route;

    [Header("Running")]
    [SerializeField, Min(0.5f)] private float speed = 4.8f;
    [Tooltip("Seconds until it runs at full speed.")]
    [SerializeField, Min(0.1f)] private float startSeconds = 3f;
    [Tooltip("Below this speed (m/s) it walks.")]
    [SerializeField] private float runFrom = 2f;
    [Tooltip("How fast the clips' hooves sweep the ground at normal clip speed (m/s).")]
    [SerializeField] private float walkClipSpeed = 1.88f;
    [SerializeField] private float runClipSpeed = 12.3f;
    [Tooltip("How hard it brakes before the end (m/s per second).")]
    [SerializeField, Min(0.1f)] private float braking = 1.6f;
    [Tooltip("Seconds it stands there before the view fades.")]
    [SerializeField, Min(0f)] private float standSeconds = 1.2f;

    [Header("The roll")]
    [Tooltip("From the horse's middle back to the roll (meters, along the way).")]
    [SerializeField] private float rollBehind = 3.6f;
    [Tooltip("Where the ropes are tied, in the horse's own space. The other rope is on the other side.")]
    [SerializeField] private Vector3 tiedAt = new Vector3(0.36f, 0.95f, 0.15f);
    [SerializeField] private Material ropeMaterial;
    [SerializeField] private Material poleMaterial;
    [SerializeField] private ParticleSystem dust;

    /// <summary>The horse has run its way (or Next was pressed).</summary>
    public bool IsDone { get; private set; }
    public bool IsRiding { get; private set; }
    public Transform Horse => horse != null ? horse.transform : null;

    private static readonly int Pace = Animator.StringToHash("Pace");
    private static readonly int Walk = Animator.StringToHash("Base Layer.Horse_Walk"), Run = Animator.StringToHash("Base Layer.Horse_Run"),
                                Idle = Animator.StringToHash("Base Layer.Horse_Idle"), Tied = Animator.StringToHash("Base Layer.Horse_TiedIdle");

    private readonly List<Vector3> _way = new List<Vector3>();     // a point every Spacing metres
    private const float Spacing = 0.25f;
    private float _at, _speed, _clock;
    private bool _running, _going, _standing;
    private Pose _horseHome;
    private Transform _rollBody, _roll;                            // the quilt, and its axle that this script moves
    private Transform _rollParent;
    private float _radius, _length, _spin;
    private Transform _tieLeft, _tieRight;
    private LineRenderer _ropeLeft, _ropeRight;

    /// <summary>Tie the roll to the horse. Call it under black.</summary>
    /// <param name="body">What is dragged. It turns about <paramref name="centre"/>.</param>
    /// <param name="across">Along the roll's length.</param>
    public void Harness(Transform body, Vector3 centre, Vector3 across, float radius, float length)
    {
        if (IsRiding) PutBack();
        IsDone = false;
        IsRiding = true;
        _going = _running = _standing = false;
        _speed = _spin = _clock = 0f;
        _radius = radius;
        _length = length;
        MeasureWay();
        _at = rollBehind + 0.5f;

        _horseHome = new Pose(horse.transform.position, horse.transform.rotation);
        horse.Play(Idle, 0, 0f);

        // An axle through the roll: the quilt hangs on it while it rolls along.
        _roll = new GameObject("RollAxle").transform;
        _roll.SetPositionAndRotation(centre, Quaternion.LookRotation(Vector3.Cross(across, Vector3.up), Vector3.up));
        _rollBody = body;
        _rollParent = body.parent;
        body.SetParent(_roll, true);
        Pole();
        _tieLeft = Tie(-1f);
        _tieRight = Tie(1f);
        _ropeLeft = Rope("RopeLeft");
        _ropeRight = Rope("RopeRight");

        SheepWanderer.PutAllAtRiver();       // none in the horse's way
        Place();
    }

    /// <summary>The view is there: off it goes.</summary>
    public void Go()
    {
        if (!IsRiding) return;
        _going = true;
        horse.SetFloat(Pace, 0f);
        horse.CrossFadeInFixedTime(Walk, 0.4f, 0, 0f);
        if (dust != null) dust.Play(true);
    }

    /// <summary>End the ride now (the HUD's Next button).</summary>
    public void Skip() => IsDone = true;

    /// <summary>The horse back to its post and the roll loose. Call it under black.</summary>
    public void PutBack()
    {
        if (!IsRiding) return;
        IsRiding = _going = false;
        IsDone = true;
        if (_rollBody != null) _rollBody.SetParent(_rollParent, true);
        foreach (Component c in new Component[] { _roll, _tieLeft, _tieRight, _ropeLeft, _ropeRight }) if (c != null) Destroy(c.gameObject);
        if (dust != null) dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (horse != null)
        {
            horse.transform.SetPositionAndRotation(_horseHome.position, _horseHome.rotation);
            horse.Play(Tied, 0, 0f);
        }
    }

    private void OnDisable() => PutBack();

    private void Update()
    {
        if (!IsRiding || !_going) return;
        float dt = Time.deltaTime, end = (_way.Count - 1) * Spacing;
        if (_standing)
        {
            _clock += dt;
            if (_clock >= standSeconds) IsDone = true;
            return;
        }
        _clock += dt;
        _speed = Mathf.Min(speed * Mathf.SmoothStep(0f, 1f, _clock / startSeconds), Mathf.Sqrt(2f * braking * Mathf.Max(0f, end - _at)) + 0.15f);
        float step = Mathf.Min(_speed * dt, end - _at);
        _at += step;

        bool run = _running ? _speed > runFrom * 0.8f : _speed >= runFrom;
        if (run != _running)
        {
            _running = run;
            horse.CrossFadeInFixedTime(run ? Run : Walk, 0.35f, 0, 0f);
        }
        horse.SetFloat(Pace, step / Mathf.Max(dt, 1e-4f) / (_running ? runClipSpeed : walkClipSpeed));
        _spin += step / Mathf.Max(0.05f, _radius) * Mathf.Rad2Deg;
        Place();
        if (_at < end - 0.02f) return;
        _standing = true;
        _clock = _speed = 0f;
        horse.CrossFadeInFixedTime(Idle, 0.4f, 0, 0f);
        if (dust != null) dust.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void LateUpdate()
    {
        if (!IsRiding) return;
        // The clips have posed the horse by now, so the ropes stay on the saddle.
        Vector3 half = _roll.right * (_length * 0.5f + 0.1f);
        Draw(_ropeLeft, _tieLeft.position, _roll.position - half);
        Draw(_ropeRight, _tieRight.position, _roll.position + half);
    }

    private void Place()
    {
        // The horse. The model looks along its -Z.
        Vector3 ahead = Along(_at + 0.6f) - Along(_at - 0.6f);
        horse.transform.SetPositionAndRotation(Along(_at), Quaternion.LookRotation(-Flat(ahead), Vector3.up));

        Vector3 pull = Along(_at - rollBehind + 0.4f) - Along(_at - rollBehind - 0.4f);
        // Both ends lie on the ground, also across a slope.
        Vector3 middle = Along(_at - rollBehind), half = Vector3.Cross(Vector3.up, Flat(pull)) * (_length * 0.5f);
        Vector3 left = OnGround(middle - half), right = OnGround(middle + half);
        middle.y = Mathf.Max(middle.y, (left.y + right.y) * 0.5f);
        _roll.SetPositionAndRotation(middle + Vector3.up * _radius,
            Quaternion.LookRotation(pull, Vector3.Cross(pull, right - left)) * Quaternion.Euler(_spin, 0f, 0f));
        if (dust != null) dust.transform.SetPositionAndRotation(Along(_at - rollBehind - 0.2f) + Vector3.up * 0.1f, Quaternion.LookRotation(Flat(-pull)));
    }

    // ---- The way -------------------------------------------------------------

    private void MeasureWay()
    {
        _way.Clear();
        int n = route.childCount;
        Vector3 last = Vector3.zero;
        float left = 0f;                                       // to the next point
        for (int i = 0; i + 1 < n; i++)
            for (int k = 0; k < 80; k++)
            {
                Vector3 p = Curve(i, k / 80f);
                if (_way.Count == 0) { _way.Add(p); last = p; left = Spacing; continue; }
                float d = Vector3.Distance(last, p);
                while (d >= left && d > 0f)
                {
                    last = Vector3.Lerp(last, p, left / d);
                    _way.Add(last);
                    d = Vector3.Distance(last, p);
                    left = Spacing;
                }
                left -= d;
                last = p;
            }
        for (int i = 0; i < _way.Count; i++) _way[i] = OnGround(_way[i]);
    }

    private Terrain _under;

    /// <summary>The steppe is made of many terrains.</summary>
    private Vector3 OnGround(Vector3 p)
    {
        if (!Over(_under, p))
        {
            _under = null;
            foreach (Terrain t in Terrain.activeTerrains) if (Over(t, p)) { _under = t; break; }
        }
        if (_under != null) p.y = _under.SampleHeight(p) + _under.transform.position.y;
        return p;
    }

    private static bool Over(Terrain t, Vector3 p)
    {
        if (t == null) return false;
        Vector3 o = p - t.transform.position, size = t.terrainData.size;
        return o.x >= 0f && o.z >= 0f && o.x <= size.x && o.z <= size.z;
    }

    /// <summary>A smooth line through the route's points (Catmull-Rom), flat.</summary>
    private Vector3 Curve(int i, float t)
    {
        int n = route.childCount;
        Vector3 b = route.GetChild(i).position, c = route.GetChild(i + 1).position;
        Vector3 a = i > 0 ? route.GetChild(i - 1).position : b * 2f - c, d = i + 2 < n ? route.GetChild(i + 2).position : c * 2f - b;
        Vector3 p = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
        p.y = 0f;
        return p;
    }

    private Vector3 Along(float metres)
    {
        float i = Mathf.Clamp(metres / Spacing, 0f, _way.Count - 1.001f);
        int k = (int)i;
        return Vector3.Lerp(_way[k], _way[k + 1], i - k);
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
    }

    // ---- Ropes ---------------------------------------------------------------

    /// <summary>The pole through the roll that the ropes are tied to, and two ropes round the hide.</summary>
    private void Pole()
    {
        Rod("Pole", 0f, 0.045f, _length + 0.36f, poleMaterial);
        for (int s = -1; s <= 1; s += 2) Rod("Band", s * _length * 0.3f, _radius * 2f + 0.025f, 0.05f, ropeMaterial);
    }

    private void Rod(string name, float at, float thickness, float length, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        go.transform.SetParent(_roll, false);
        go.transform.localPosition = Vector3.right * at;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        go.transform.localScale = new Vector3(thickness, length * 0.5f, thickness);       // the cylinder is 2 m tall
    }

    /// <summary>A point on the saddle that goes up and down with the horse's back.</summary>
    private Transform Tie(float side)
    {
        Transform back = horse.transform;
        foreach (Transform t in horse.GetComponentsInChildren<Transform>()) if (t.name == "Spine_01") back = t;
        var tie = new GameObject("RopeTie").transform;
        // The horse looks along its -Z, so its left is +X.
        tie.position = horse.transform.TransformPoint(new Vector3(-side * tiedAt.x, tiedAt.y, tiedAt.z));
        tie.SetParent(back, true);
        return tie;
    }

    private LineRenderer Rope(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 8;
        line.widthMultiplier = 0.035f;
        line.numCapVertices = 2;
        line.sharedMaterial = ropeMaterial;
        return line;
    }

    private void Draw(LineRenderer rope, Vector3 from, Vector3 to)
    {
        float sag = Mathf.Lerp(0.18f, 0.05f, _speed / Mathf.Max(0.1f, speed));                // it's tight once it pulls
        for (int i = 0; i < rope.positionCount; i++)
        {
            float t = i / (rope.positionCount - 1f);
            rope.SetPosition(i, Vector3.Lerp(from, to, t) + Vector3.down * (sag * 4f * t * (1f - t)));
        }
    }

    private void OnDrawGizmos()
    {
        if (route == null || route.childCount < 2) return;
        Gizmos.color = new Color(1f, 0.6f, 0.1f);
        for (int i = 0; i + 1 < route.childCount; i++)
            for (int k = 0; k < 12; k++) Gizmos.DrawLine(Curve(i, k / 12f) + Vector3.up, Curve(i, (k + 1) / 12f) + Vector3.up);
    }
}
