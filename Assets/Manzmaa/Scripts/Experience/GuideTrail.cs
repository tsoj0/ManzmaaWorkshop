using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A trail of small felt dots on the ground from the player to wherever they should go next:
/// the station board when the stage's tool isn't in hand yet, then the sheep / wool pile / felting
/// area, and at the end back to the living ger. Follows the sheep NavMesh where it can (so it goes
/// round fences), otherwise a straight line on the ground. Hidden when you're already there.
/// </summary>
public class GuideTrail : MonoBehaviour
{
    [SerializeField] private Material dotMaterial;
    [SerializeField] private int maxDots = 24;
    [SerializeField] private float spacing = 1.4f;
    [SerializeField] private float startAhead = 1.2f;
    [SerializeField] private float arriveDistance = 2.5f;
    [SerializeField] private float refresh = 0.4f;
    [SerializeField] private float dotSize = 0.09f;

    [Header("Places")]
    [SerializeField] private Transform station;
    [SerializeField] private Transform sheepArea;
    [SerializeField] private Transform beatingArea;
    [SerializeField] private Transform feltingArea;
    [SerializeField] private Transform livingGer;

    private readonly List<Transform> _dots = new List<Transform>();
    private readonly List<float> _dotScale = new List<float>();
    private NavMeshPath _path;
    private float _next;
    private Transform _head;
    private WorkshopStation _station;

    private void Start()
    {
        _path = new NavMeshPath();
        _head = ExperienceEvents.Head;
        _station = FindAnyObjectByType<WorkshopStation>();
        var mesh = DotMesh();
        for (int i = 0; i < maxDots; i++)
        {
            var go = new GameObject("GuideDot");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = dotMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            _dots.Add(go.transform);
            _dotScale.Add(0f);
        }
    }

    private void Update()
    {
        // grow / shrink dots smoothly (no bobbing: still things are comfortable in VR)
        for (int i = 0; i < _dots.Count; i++)
        {
            if (!_dots[i].gameObject.activeSelf) continue;
            _dotScale[i] = Mathf.MoveTowards(_dotScale[i], 1f, Time.deltaTime * 3f);
            _dots[i].localScale = new Vector3(dotSize, dotSize * 0.45f, dotSize) * _dotScale[i];
        }
        if (Time.time < _next) return;
        _next = Time.time + refresh;
        if (_head == null) { _head = ExperienceEvents.Head; if (_head == null) return; }

        var target = Target();
        Vector3 feet = Ground(_head.position);
        if (target == null || Flat(target.Value - feet).magnitude < arriveDistance) { Show(null); return; }
        Show(BuildPoints(feet, target.Value));
    }

    private Vector3? Target()
    {
        var ev = ExperienceEvents.Instance;
        if (ev == null || !ev.TutorialDone) return null;
        switch (ev.Current)
        {
            case ExperienceEvents.Beat.Finished:
                return livingGer != null ? livingGer.position : (Vector3?)null;
            case ExperienceEvents.Beat.Shearing:
                return !StageToolHeld() ? StationSpot() : NearestWoollySheep();
            case ExperienceEvents.Beat.Beating:
                return !StageToolHeld() ? StationSpot() : Pos(beatingArea);
            case ExperienceEvents.Beat.Felting:
            case ExperienceEvents.Beat.Rolling:
                var f = ev.Felting;
                bool needsBottle = f != null && (f.Current == FeltingSequence.Step.Soaking || f.Current == FeltingSequence.Step.WateringRoll);
                return needsBottle && !StageToolHeld() ? StationSpot() : Pos(feltingArea);
        }
        return null;
    }

    private bool StageToolHeld()
    {
        var st = _station != null ? _station.Current : null;
        if (st == null || st.tools == null || st.tools.Length == 0) return true;
        foreach (var t in st.tools) if (t != null && t.IsHeld) return true;
        return false;
    }

    private Vector3? StationSpot() => station != null ? station.position + station.forward * 0.9f : (Vector3?)null;
    private static Vector3? Pos(Transform t) => t != null ? t.position : (Vector3?)null;

    private Vector3? NearestWoollySheep()
    {
        Vector3? best = null; float bestD = float.MaxValue;
        foreach (var tr in FindObjectsByType<WoolTracker>())
        {
            var meter = tr.GetComponent<SheepWoolMeter>();
            float d = (tr.transform.position - _head.position).sqrMagnitude;
            if (d < bestD) { bestD = d; best = tr.transform.position; }
        }
        return best ?? Pos(sheepArea);
    }

    private List<Vector3> BuildPoints(Vector3 from, Vector3 to)
    {
        var corners = new List<Vector3>();
        if (NavMesh.SamplePosition(from, out var a, 3f, NavMesh.AllAreas) &&
            NavMesh.SamplePosition(to, out var b, 3f, NavMesh.AllAreas) &&
            NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, _path) &&
            _path.status == NavMeshPathStatus.PathComplete && _path.corners.Length >= 2)
        {
            corners.Add(from);
            corners.AddRange(_path.corners);
            corners.Add(to);   // the last metres (e.g. into a ger) are off the sheep NavMesh
        }
        else { corners.Add(from); corners.Add(to); }

        var pts = new List<Vector3>();
        float walked = 0f, nextAt = startAhead;
        for (int i = 1; i < corners.Count && pts.Count < maxDots; i++)
        {
            Vector3 p0 = corners[i - 1], p1 = corners[i];
            float seg = Flat(p1 - p0).magnitude;
            while (nextAt <= walked + seg && pts.Count < maxDots)
            {
                var p = Vector3.Lerp(p0, p1, (nextAt - walked) / Mathf.Max(seg, 1e-4f));
                if (Flat(to - p).magnitude < 0.8f) break;
                pts.Add(Ground(p) + Vector3.up * 0.015f);
                nextAt += spacing;
            }
            walked += seg;
        }
        return pts;
    }

    private void Show(List<Vector3> pts)
    {
        int n = pts != null ? pts.Count : 0;
        for (int i = 0; i < _dots.Count; i++)
        {
            bool on = i < n;
            if (on)
            {
                if (!_dots[i].gameObject.activeSelf) { _dots[i].gameObject.SetActive(true); _dotScale[i] = 0f; }
                _dots[i].position = pts[i];
            }
            else if (_dots[i].gameObject.activeSelf) _dots[i].gameObject.SetActive(false);
        }
    }

    private static Vector3 Ground(Vector3 p)
    {
        // highest walkable surface under the point (terrain collider, ger floors), ignoring triggers
        if (Physics.Raycast(p + Vector3.up * 2.5f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;
        return new Vector3(p.x, 0f, p.z);
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>A soft felt ball: a once-subdivided icosahedron (80 triangles).</summary>
    private static Mesh DotMesh()
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var v = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized * 0.5f;
        var f = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        var mid = new Dictionary<long, int>();
        int Mid(int a, int b)
        {
            long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
            if (mid.TryGetValue(key, out int i)) return i;
            v.Add(((v[a] + v[b]) * 0.5f).normalized * 0.5f);
            mid[key] = v.Count - 1;
            return v.Count - 1;
        }
        var f2 = new List<int>();
        for (int i = 0; i < f.Count; i += 3)
        {
            int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            f2.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }
        var m = new Mesh { name = "GuideDot" };
        m.SetVertices(v);
        m.SetNormals(v.ConvertAll(x => x.normalized));
        m.SetUVs(0, v.ConvertAll(x => new Vector2(x.x + 0.5f, x.z + 0.5f)));
        m.SetTriangles(f2, 0);
        m.RecalculateBounds();
        return m;
    }
}
