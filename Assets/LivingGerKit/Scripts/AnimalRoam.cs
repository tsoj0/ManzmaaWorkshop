using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Lets one animal live its own little day: stand, look around, graze, and stroll inside its home circle.
/// Young animals also hop, kick, bow and run. The clips stay in place: this script moves the animal, and plays the
/// walk and run clips exactly as fast as the animal really goes, so the hooves stay where they step.
/// </summary>
[RequireComponent(typeof(Animator))]
[DisallowMultipleComponent]
public class AnimalRoam : MonoBehaviour
{
    [Tooltip("Animator state names start with this, for example Foal for Foal_Walk.")]
    public string clipPrefix;
    [Tooltip("Centre of the area it stays in (x and z, in the parent's space).")]
    public Vector2 home;
    public float homeRadius = 4f;
    [Tooltip("Off: it stays where it is (a tied horse).")]
    public bool roams = true;
    [Tooltip("Hops, kicks, bows and runs between walks.")]
    public bool playful;
    [Range(0f, 1f)] public float playfulness = 0.5f;
    [Tooltip("How fast it goes, in metres per second.")]
    public float walkSpeed = 0.5f;
    public float runSpeed = 2f;
    [Tooltip("How fast the clip's hooves sweep the ground when the clip plays at normal speed (metres per second).")]
    public float walkClipSpeed = 1f;
    public float runClipSpeed = 4f;
    public float bodyRadius = 0.5f;
    [Tooltip("The quickest it turns, in degrees per second.")]
    public float turnSpeed = 50f;
    [Tooltip("Clip it starts with, without the prefix.")]
    public string firstClip = "Idle";

    [Tooltip("The model looks along its -Z (all of the kit's animals do).")]
    public bool facesBack = true;
    [Tooltip("NavMesh area it never enters: the ger and the places where people work.")]
    public string closedArea = "SheepBlocked";

    Animator animator;
    int walkable = NavMesh.AllAreas;
    NavMeshPath path;
    readonly List<Vector2> way = new List<Vector2>();       // corners still to come, the last one is the target
    AnimalField field;
    bool moving, running;
    Vector2 target;
    float until, blocked;
    float speed, turning;                                   // what it really does now: m/s and degrees/s
    int lastPlay = -1;
    readonly Dictionary<string, float> lengths = new Dictionary<string, float>();
    static readonly string[] Play = { "Hop", "Kick", "PlayBow", "Run" };
    static readonly int Pace = Animator.StringToHash("Pace");   // speed of the Walk and Run states

    /// <summary>How fast it's going now, in metres per second.</summary>
    public float Speed => moving ? speed : 0f;
    public Vector2 Position => new Vector2(transform.localPosition.x, transform.localPosition.z);
    Vector2 Facing { get { var f = transform.localRotation * (facesBack ? Vector3.back : Vector3.forward); return new Vector2(f.x, f.z).normalized; } }

    void Awake()
    {
        animator = GetComponent<Animator>();
        animator.applyRootMotion = false;
        field = GetComponentInParent<AnimalField>();
        path = new NavMeshPath();
        int closed = NavMesh.GetAreaFromName(closedArea);
        if (closed >= 0) walkable &= ~(1 << closed);
        if (animator.runtimeAnimatorController != null)
            foreach (var c in animator.runtimeAnimatorController.animationClips) lengths[c.name] = c.length;
    }

    void OnEnable()
    {
        if (field != null) field.Join(this);
        moving = false;
        until = Time.time + 1f;
    }

    void Start()
    {
        string first = Has(firstClip) ? firstClip : "Idle";
        if (Has(first)) animator.Play(Id(first), 0, Random.value);             // no two animals in step
        until = Time.time + Random.Range(1f, 6f) + (first == "LieDown_Idle" ? 15f : 0f);
    }

    void OnDisable() { if (field != null) field.Leave(this); }

    int Id(string clip) => Animator.StringToHash("Base Layer." + clipPrefix + "_" + clip);
    bool Has(string clip) => !string.IsNullOrEmpty(clip) && animator.HasState(0, Id(clip));

    void Update()
    {
        if (!roams) return;
        if (moving) Move();
        else if (Time.time >= until) Next();
    }

    void Next()
    {
        if (playful && Random.value < playfulness)
        {
            int i = Random.Range(0, Play.Length);
            if (i == lastPlay) i = (i + 1) % Play.Length;
            lastPlay = i;
            if (Play[i] == "Run") { if (Has("Run") && Go(true)) return; }
            else if (Has(Play[i])) { Do(Play[i], Play[i] == "Hop" ? Random.Range(1, 4) : 1, 0.15f); return; }
        }
        float r = Random.value;
        if (r < 0.45f && Go(false)) return;
        if (r < 0.68f && Has("Graze")) Do("Graze", Random.Range(1, 3), 0.5f);
        else if (r < 0.82f && Has("LookAround")) Do("LookAround", 1, 0.4f);
        else if (r < 0.94f && Has("LieDown_Idle")) Do("LieDown_Idle", Random.Range(3, 7), 1.6f);
        else Do("Idle", 1, 0.4f);
    }

    /// <summary>Plays a clip a whole number of times, so it always ends in its starting pose.</summary>
    void Do(string clip, int times, float fade)
    {
        moving = false;
        speed = turning = 0f;
        animator.CrossFadeInFixedTime(Id(clip), fade, 0, 0f);
        until = Time.time + Length(clip) * times - 0.1f;
    }

    float Length(string clip)
    {
        return lengths.TryGetValue(clipPrefix + "_" + clip, out float seconds) ? seconds : 3f;
    }

    bool Go(bool run)
    {
        if (!Has(run ? "Run" : "Walk")) return false;
        Vector2 here = Position;
        for (int i = 0; i < 24; i++)
        {
            Vector2 p = home + Random.insideUnitCircle * homeRadius;
            if (Vector2.Distance(p, here) < (run ? 2f : 1.2f) * Mathf.Min(1f, homeRadius / 3f)) continue;
            if (!FindWay(here, p)) continue;
            target = way[0]; moving = true; running = run; blocked = 0f;
            until = Time.time + 25f;
            Legs(0f);
            animator.CrossFadeInFixedTime(Id(run ? "Run" : "Walk"), run ? 0.2f : 0.35f, 0, 0f);
            return true;
        }
        return false;
    }

    void Move()
    {
        Vector2 here = Position, to = target - here;
        float top = running ? runSpeed : walkSpeed, dt = Time.deltaTime;
        if (way.Count > 1 && to.magnitude < 0.3f)                                 // round the corner, on to the next one
        {
            way.RemoveAt(0);
            target = way[0];
            to = target - here;
        }
        bool last = way.Count <= 1;
        if (last && to.magnitude < 0.12f + speed * 0.1f || Time.time > until) { Do("Idle", 1, 0.35f); return; }

        // It walks round a bend instead of turning on the spot: the sharper the turn, the slower it goes.
        Vector2 facing = Facing;
        float off = Vector2.SignedAngle(facing, to);
        float want = top * Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(15f, 75f, Mathf.Abs(off)));
        if (last) want = Mathf.Min(want, Mathf.Max(top * 0.35f, to.magnitude * 1.5f));   // and slows down before it stops
        speed = Mathf.MoveTowards(speed, want, (want > speed ? 1.3f : 2.5f) * top * dt);
        // turning right is positive in Unity, negative in SignedAngle
        turning = Mathf.MoveTowards(turning, Mathf.Clamp(-off * 2.5f, -turnSpeed, turnSpeed), turnSpeed * 3f * dt);
        transform.localRotation = Quaternion.Euler(0f, Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg + turning * dt + (facesBack ? 180f : 0f), 0f);

        Vector2 next = here + Facing * (speed * dt);
        bool stop = !OnMesh(next) && OnMesh(here);
        stop |= (next - home).magnitude > homeRadius && (next - home).sqrMagnitude > (here - home).sqrMagnitude;
        if (field != null) stop |= field.BumpsInto(this, here, next) || (!field.ClearOfCamp(next, bodyRadius * 0.9f) && field.ClearOfCamp(here, bodyRadius * 0.9f));
        if (stop)
        {
            speed = 0f;
            Legs(0f);                                                             // only steps round, on the spot
            if (Mathf.Abs(off) < 25f) blocked += dt;
            if (blocked > 0.2f) Do(Has("LookAround") ? "LookAround" : "Idle", 1, 0.35f);
            return;
        }
        blocked = 0f;
        Legs(speed);
        transform.localPosition = new Vector3(next.x, transform.localPosition.y, next.y);
        var ground = Under(transform.position);
        if (ground != null)
        {
            var w = transform.position;
            w.y = ground.SampleHeight(w) + ground.transform.position.y;
            transform.position = w;
        }
    }

    /// <summary>Plays the walk or run clip as fast as the hooves really have to go. Turning takes steps too.</summary>
    void Legs(float going)
    {
        float steps = going + Mathf.Abs(turning) * Mathf.Deg2Rad * bodyRadius * 0.5f;
        float pace = steps / Mathf.Max(0.05f, running ? runClipSpeed : walkClipSpeed);
        animator.SetFloat(Pace, running ? Mathf.Clamp(pace, 0.25f, 1.2f) : Mathf.Min(pace, 1.2f));
    }

    /// <summary>Plans a walk over the NavMesh that stays near home and clear of the camp and the other animals.</summary>
    bool FindWay(Vector2 here, Vector2 there)
    {
        way.Clear();
        if (!NavMesh.SamplePosition(World(here), out NavMeshHit a, 3f, walkable) || !NavMesh.SamplePosition(World(there), out NavMeshHit b, 1f, walkable)) return false;
        if (!NavMesh.CalculatePath(a.position, b.position, walkable, path) || path.status != NavMeshPathStatus.PathComplete) return false;
        Vector2 from = here;
        var corners = path.corners;
        for (int i = 1; i < corners.Length; i++)
        {
            Vector2 c = Local(corners[i]);
            if ((c - home).magnitude > homeRadius + 0.5f) return false;
            if (field != null && (!field.ClearPath(from, c, bodyRadius) || field.SomeoneInTheWay(this, from, c))) return false;
            way.Add(c);
            from = c;
        }
        return way.Count > 0;
    }

    /// <summary>True if this point is on the part of the NavMesh this animal may use.</summary>
    bool OnMesh(Vector2 p)
    {
        Vector3 w = World(p);
        if (!NavMesh.SamplePosition(w, out NavMeshHit hit, 1f, walkable)) return false;
        w.y = hit.position.y;
        return (hit.position - w).sqrMagnitude < 0.01f;
    }

    Vector3 World(Vector2 p)
    {
        var at = new Vector3(p.x, transform.localPosition.y, p.y);
        return transform.parent != null ? transform.parent.TransformPoint(at) : at;
    }

    Vector2 Local(Vector3 w)
    {
        if (transform.parent != null) w = transform.parent.InverseTransformPoint(w);
        return new Vector2(w.x, w.z);
    }

    Terrain under;

    /// <summary>The piece of ground this point is over: the steppe is made of many terrains.</summary>
    Terrain Under(Vector3 at)
    {
        if (Over(under, at)) return under;
        foreach (var t in Terrain.activeTerrains) if (Over(t, at)) return under = t;
        return null;
    }

    static bool Over(Terrain t, Vector3 at)
    {
        if (t == null) return false;
        Vector3 p = at - t.transform.position, size = t.terrainData.size;
        return p.x >= 0f && p.z >= 0f && p.x <= size.x && p.z <= size.z;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.95f, 0.6f, 0.1f);
        Gizmos.matrix = transform.parent != null ? transform.parent.localToWorldMatrix : Matrix4x4.identity;
        Vector3 c = new Vector3(home.x, 0.05f, home.y), a = c + Vector3.right * homeRadius;
        for (int i = 1; i <= 32; i++)
        {
            float t = i * Mathf.PI / 16f;
            Vector3 b = c + new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)) * homeRadius;
            Gizmos.DrawLine(a, b); a = b;
        }
    }
}
