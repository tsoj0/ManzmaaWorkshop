using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps Manzmaa beside what the player should do now: the sheep to shear, the wool to beat, the felting
/// table, the next argal, the stove, each thing for the tea. She walks there round the furniture
/// (ManzmaaActing), stands where the player can see her without being in the way, and comes along when the
/// thing moves. When it's far away she walks ahead and waits for the player.
///
/// The sheep and the wool clumps are found here. FeltingSequence.TaskNow and MilkTeaSequence.TaskNow tell
/// the rest. With nothing to do she stays where she is, and at the table she sits.
/// </summary>
[RequireComponent(typeof(ManzmaaActing))]
public class ManzmaaGuide : MonoBehaviour
{
    [Tooltip("How far (m) from the middle of the thing she likes to stand, and the furthest she'll stand.")]
    [SerializeField, Min(0.3f)] private float beside = 1f, furthest = 2.4f;
    [Tooltip("The nearest (m) she comes to the player.")]
    [SerializeField, Min(0.5f)] private float fromPlayer = 1.2f;
    [Tooltip("She comes along once the thing has moved this far (m).")]
    [SerializeField, Min(0.2f)] private float followAfter = 1f;
    [Tooltip("With the player further than this (m) from the thing, she shows the way.")]
    [SerializeField, Min(3f)] private float showWayFrom = 8f;

    /// <summary>What she's standing by now, or null.</summary>
    public Transform Task => _task;

    private ManzmaaCharacter _her;
    private ManzmaaActing _acting;
    private Transform _player;
    private Vector3 _eye;
    private OVRScreenFade _fade;
    private FeltingSequence _felting;
    private SheepWoolMeter[] _sheep;
    private WoolBeating[] _clumps;
    private Transform _task;
    private Vector3 _taskAt;        // where the thing was when she chose her place
    private bool _wasFar;           // the player was still on the way then
    private float _next, _uneasy;
    private int _placeIn = -1;      // frames until she's put beside the task, under black
    private int _born;              // the frame of the scene load
    private Transform _subject;     // what she glances at, mostly the task

    private struct Place { public Vector3 at; public float score; }
    private readonly List<Place> _places = new List<Place>();
    private readonly Collider[] _near = new Collider[8];

    private void Awake()
    {
        _born = Time.frameCount;
        _her = GetComponent<ManzmaaCharacter>();
        _acting = GetComponent<ManzmaaActing>();
        _her.Teleported += OnTeleported;
    }

    private void OnDestroy() { if (_her != null) _her.Teleported -= OnTeleported; }

    // She was put at a spot, mostly under black. The player is moved at the end of this frame.
    private void OnTeleported() { _task = null; _placeIn = 6; }

    private void Update()
    {
        if (_player == null && Camera.main != null) _player = Camera.main.transform;
        bool place = _placeIn >= 0 && --_placeIn < 0;
        if (_player == null || (!place && Time.time < _next)) return;
        _next = Time.time + 0.25f;

        _eye = Eye();
        Transform task = _subject = TaskNow();
        if (_felting != null && _felting.LookNow != null) _subject = _felting.LookNow;
        _acting.Watching = GerStory.Instance != null ? GerStory.Instance.WatchNow : null;
        _acting.Subject = _subject;
        if (task == null) { _task = null; return; }

        Vector3 at = task.position, player = _eye;
        bool far = Flat(at - player).magnitude > showWayFrom;
        if (place && IsDark)
        {
            // Beside the thing, or if that's far away, near the player to show the way.
            if (far ? NearPlayer(at, out Vector3 first) : Best(at, false, out first)) _her.StandAt(first, player - first);
            _placeIn = -1;
        }
        else if (task == _task && Flat(at - _taskAt).magnitude < followAfter && !(_wasFar && !far))
        {
            // Settled. She only moves if the player comes too close, or has moved so that she stands in
            // between or out at the edge of the view.
            if (_acting.IsWalking) return;
            Vector3 toHer = Flat(transform.position - player), toTask = Flat(at - player);
            bool crowded = toHer.magnitude < 0.95f;
            bool inWay = !far && toHer.magnitude < toTask.magnitude + 0.3f && InTheWay(transform.position, player, at) < 0.45f;
            bool aside = !far && Vector3.Angle(toTask, toHer) > 58f && Vector3.Angle(toTask, Flat(_player.forward)) < 40f;
            _uneasy = crowded || inWay || aside ? _uneasy + 0.25f : 0f;
            if (_uneasy < (crowded ? 0.25f : 1.5f)) return;
        }

        bool mustMove = _uneasy > 0f;
        _task = task;
        _taskAt = at;
        _wasFar = far;
        _uneasy = 0f;
        if (Best(at, !mustMove, out Vector3 to) && Flat(to - transform.position).magnitude > 0.35f) _acting.WalkTo(to);
        else if (!mustMove) _acting.StandStill();
    }

    /// <summary>The player's eyes. Right after a scene load the headset may not have told their height yet.</summary>
    private Vector3 Eye()
    {
        Vector3 eye = _player.position;
        if (_acting.OnFloor(eye + Vector3.down * 1.2f, 2.2f, out Vector3 floor)) eye.y = Mathf.Max(eye.y, floor.y + 1.1f);
        return eye;
    }

    private bool IsDark
    {
        get
        {
            if (Time.timeSinceLevelLoad < 1f || Time.frameCount - _born < 20) return true;      // Restart / Previous: it fades in now
            if (_fade == null) _fade = FindAnyObjectByType<OVRScreenFade>();
            return _fade != null && _fade.currentAlpha > 0.6f;
        }
    }

    // ---- What the player should do -------------------------------------------------------

    private Transform TaskNow()
    {
        PhaseManager phases = PhaseManager.Instance;
        ManzmaaCharacter.Spot spot = _her.CurrentSpot;
        if (phases == null || spot == ManzmaaCharacter.Spot.Arrival || spot == ManzmaaCharacter.Spot.Table) return null;
        switch (phases.Current)
        {
            case PhaseManager.Phase.Shearing:
                if (_sheep == null) _sheep = FindObjectsByType<SheepWoolMeter>();
                return Nearest(_sheep, s => !s.IsShorn, true);      // there are fences between them
            case PhaseManager.Phase.Beating:
                if (_clumps == null) _clumps = FindObjectsByType<WoolBeating>();
                return Nearest(_clumps, c => !c.IsBeaten, false);
            case PhaseManager.Phase.Felting:
                if (_felting == null) _felting = FindAnyObjectByType<FeltingSequence>();
                return _felting != null ? _felting.TaskNow : null;
            default:
                return MilkTeaSequence.Instance != null ? MilkTeaSequence.Instance.TaskNow : null;
        }
    }

    /// <summary>The nearest to the player that's still to do. The one she's at stays it until another is clearly nearer.</summary>
    private Transform Nearest<T>(T[] all, System.Predicate<T> toDo, bool onFoot) where T : Component
    {
        Vector3 feet = _eye + Vector3.down * 1.5f;
        Transform best = null;
        float nearest = float.MaxValue;
        foreach (T one in all)
        {
            if (one == null || !one.gameObject.activeInHierarchy || !toDo(one)) continue;
            float away = Flat(one.transform.position - _eye).magnitude;
            if (onFoot) away = Mathf.Min(away + 60f, _acting.WayLength(feet, one.transform.position));
            if (one.transform == _task) away -= Mathf.Max(1.2f, away * 0.35f);
            if (away < nearest) { nearest = away; best = one.transform; }
        }
        return best;
    }

    // ---- Where to stand ------------------------------------------------------------------

    /// <summary>The best place to stand beside <paramref name="task"/>: near it, in the player's view, not in between.</summary>
    private bool Best(Vector3 task, bool preferHere, out Vector3 place)
    {
        Vector3 player = _eye, view = Flat(_player.forward).normalized;
        Vector3 here = transform.position;
        _places.Clear();
        if (preferHere && _acting.OnFloor(here, 0.3f, out Vector3 now)) _places.Add(new Place { at = now, score = Score(now, task, player, view, here) - 0.6f });
        for (float r = 0.8f; r <= furthest; r += 0.2f)
            for (int i = 0; i < 24; i++)
            {
                Vector3 want = task + Quaternion.Euler(0f, i * 15f + r * 40f, 0f) * Vector3.forward * r;
                want.y = Mathf.Min(task.y, player.y - 1f);
                if (_acting.OnFloor(want, 0.8f, out Vector3 floor) && Flat(floor - want).sqrMagnitude < 0.01f)
                    _places.Add(new Place { at = floor, score = Score(floor, task, player, view, here) });
            }
        _places.Sort((a, b) => a.score.CompareTo(b.score));

        for (int i = 0; i < _places.Count && i < 60; i++)
            if (IsFree(_places[i].at) && CanSee(_places[i].at)) { place = _places[i].at; return true; }
        place = _places.Count > 0 ? _places[0].at : here;
        return _places.Count > 0;
    }

    /// <summary>Lower is better.</summary>
    private float Score(Vector3 at, Vector3 task, Vector3 player, Vector3 view, Vector3 here)
    {
        Vector3 toTask = Flat(task - player), toHer = Flat(at - player);
        // Where the player will stand to do it, and how much room she leaves them there.
        Vector3 stand = task - toTask.normalized * Mathf.Min(1.1f, toTask.magnitude);
        float room = Mathf.Min(toHer.magnitude, Flat(at - stand).magnitude);
        float score = Mathf.Abs(Flat(at - task).magnitude - beside);
        score += Mathf.Max(0f, fromPlayer + 0.3f - room) * 2f + (room < fromPlayer ? 5f : 0f);
        score += Mathf.Max(0f, 0.7f - InTheWay(at, player, task)) * 6f;
        // Beside the thing as the player sees it from there, not out at the edge of the view.
        score += Mathf.Max(0f, Vector3.Angle(toTask, at - stand) - 32f) * 0.06f;
        if (toTask.magnitude < showWayFrom) score += Vector3.Angle(view, toHer) * 0.004f;
        if (_subject != null && Flat(_subject.position - task).magnitude < 3f) score += Flat(at - _subject.position).magnitude * 0.1f;
        if (_acting.OnFloor(task, 1f, out Vector3 floor) && !_acting.IsOpen(at, floor)) score += 0.8f;      // on the other side of a fence
        return score + Flat(at - here).magnitude * 0.1f;
    }

    /// <summary>How far (m) a place is from the straight line from the player over the thing: not in between,
    /// and not right behind it either, where her face would be behind a progress bar.</summary>
    private static float InTheWay(Vector3 at, Vector3 player, Vector3 task)
    {
        Vector3 line = Flat(task - player).normalized, to = Flat(at - player);
        return (to - line * Mathf.Max(0f, Vector3.Dot(to, line))).magnitude;
    }

    /// <summary>Nobody and nothing else stands there (the sheep and the camp's animals move about).</summary>
    private bool IsFree(Vector3 at)
    {
        int n = Physics.OverlapCapsuleNonAlloc(at + Vector3.up * 0.55f, at + Vector3.up * 1.3f, 0.24f, _near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!_near[i].transform.IsChildOf(transform)) return false;
        return true;
    }

    private bool CanSee(Vector3 at)
    {
        Vector3 eye = _eye, head = at + Vector3.up * (_her.Height * 0.85f), to = head - eye;
        foreach (RaycastHit hit in Physics.RaycastAll(eye, to, to.magnitude, Physics.DefaultRaycastLayers & ~(1 << KitchenItem.GrabLayer), QueryTriggerInteraction.Ignore))
            if (hit.distance > 0.4f && !hit.transform.IsChildOf(transform) && IsVisible(hit.transform)) return false;
        return true;
    }

    /// <summary>Not one of the unseen blocks that keep the player out of the table.</summary>
    private static bool IsVisible(Transform thing) =>
        thing.TryGetComponent(out Renderer _) || thing.GetComponentInChildren<Renderer>() != null
        || (thing.parent != null && thing.parent.TryGetComponent(out Renderer _));

    /// <summary>In front of the player, on the side of the way to the thing.</summary>
    private bool NearPlayer(Vector3 task, out Vector3 place)
    {
        Vector3 view = Flat(_player.forward).normalized;
        float turn = Mathf.Clamp(Vector3.SignedAngle(view, Flat(task - _eye), Vector3.up), -35f, 35f);
        for (float away = 2.4f; away > 1.2f; away -= 0.3f)
            for (int i = 0; i < 5; i++)
            {
                Vector3 want = _eye + Quaternion.Euler(0f, turn * (1f - 0.5f * i), 0f) * view * away;
                want.y -= 1.4f;
                if (_acting.OnFloor(want, 1.2f, out place) && Flat(place - want).magnitude < 0.3f && IsFree(place) && CanSee(place)) return true;
            }
        place = default;
        return false;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
