using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What is around and in the ger and isn't the ger itself. Until the ger is ready the barrels, the van, the clothes line and
/// so on are stored in the shipping container and not seen; then they fly out, each thing to its own place. The things in the
/// ger (the pot, the bowls) appear just above their places and settle, the way the kit's furniture does.
/// GerStory says when. What flies is a copy: the real thing never moves, it's switched on where the copy lands.
/// Tools/Manzmaa/Build Ger Story fills this in. The animals, the container itself and what is made of wood
/// aren't on the lists: they are there from the start.
/// </summary>
public class GerCamp : MonoBehaviour
{
    [Tooltip("The camp. Switched off until each thing lands.")]
    [SerializeField] private Transform[] outdoors = new Transform[0];
    [Tooltip("Things inside the ger. They appear there, after the furniture they stand on.")]
    [SerializeField] private Transform[] indoors = new Transform[0];

    [Header("The container")]
    [SerializeField] private GerDoor[] containerDoors = new GerDoor[0];
    [Tooltip("Inside the container, and just outside its doors.")]
    [SerializeField] private Transform inside, mouth;

    [Header("Timing (seconds after Deliver)")]
    [SerializeField] private float outdoorsFrom = 1.5f, outdoorsFor = 5f;
    [SerializeField] private float settleFrom = 2.4f, settleFor = 0.8f;
    [Tooltip("As the kit's furniture: from this high above its place (m), in this many seconds.")]
    [SerializeField] private float settleHeight = 0.22f, settleSeconds = 0.6f;
    [Tooltip("Metres per second.")]
    [SerializeField, Min(1f)] private float flySpeed = 13f;

    private class Flight
    {
        public Transform thing;
        public bool indoor;
        public float start, seconds;
        public Transform copy;
        public Vector3[] way;
        public Quaternion turn;
    }

    private readonly List<Flight> _flights = new List<Flight>();
    private readonly Dictionary<Transform, List<Renderer>> _hidden = new Dictionary<Transform, List<Renderer>>();
    private readonly List<Transform> _off = new List<Transform>();
    private bool _closeAfter;

    /// <summary>True while something is on its way.</summary>
    public bool IsBusy => _flights.Count > 0;

    /// <summary>Everything into the container.</summary>
    public void Hide()
    {
        foreach (Transform t in outdoors)
            if (t != null && t.gameObject.activeSelf) { t.gameObject.SetActive(false); _off.Add(t); }
        foreach (Transform t in indoors) if (t != null) HideRenderers(t);
    }

    public void OpenContainer(bool open)
    {
        _closeAfter = false;
        foreach (GerDoor d in containerDoors) if (d != null) d.SetOpen(open);
    }

    /// <summary>Closes the container once nothing is on its way any more.</summary>
    public void CloseWhenDone() => _closeAfter = true;

    /// <summary>Everything flies to its place.</summary>
    public void Deliver()
    {
        // The nearest things last: what flies far has the longest way.
        _off.Sort((a, b) => Far(b).CompareTo(Far(a)));
        for (int i = 0; i < _off.Count; i++) Send(_off[i], false, outdoorsFrom + outdoorsFor * i / Mathf.Max(1, _off.Count));
        int n = 0;
        foreach (Transform t in indoors)
            if (t != null && _hidden.ContainsKey(t)) Send(t, true, settleFrom + settleFor * n++ / Mathf.Max(1, indoors.Length));
    }

    /// <summary>One more thing that has just been put in its place: it flies there now.</summary>
    public void Bring(Transform thing)
    {
        if (thing == null) return;
        HideRenderers(thing);
        Send(thing, false, 0f);
    }

    /// <summary>Everything in its place at once.</summary>
    public void ShowAll()
    {
        foreach (Flight f in _flights) if (f.copy != null) Destroy(f.copy.gameObject);
        _flights.Clear();
        foreach (Transform t in _off) if (t != null) t.gameObject.SetActive(true);
        _off.Clear();
        foreach (List<Renderer> list in _hidden.Values) foreach (Renderer r in list) if (r != null) r.enabled = true;
        _hidden.Clear();
    }

    private float Far(Transform t) => (t.position - mouth.position).sqrMagnitude;

    private void HideRenderers(Transform thing)
    {
        if (_hidden.ContainsKey(thing)) return;
        var list = new List<Renderer>();
        foreach (Renderer r in thing.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { r.enabled = false; list.Add(r); }
        _hidden[thing] = list;
    }

    private void Send(Transform thing, bool indoor, float after) =>
        _flights.Add(new Flight { thing = thing, indoor = indoor, start = Time.time + after });

    private void Update()
    {
        for (int i = _flights.Count - 1; i >= 0; i--)
        {
            Flight f = _flights[i];
            if (Time.time < f.start) continue;
            if (f.way == null) Launch(f);
            float k = (Time.time - f.start) / f.seconds;
            if (f.copy == null || k >= 1f) { Land(f); _flights.RemoveAt(i); continue; }
            f.copy.position = GerWay.Along(f.way, Mathf.SmoothStep(0f, 1f, k));
            f.copy.rotation = Quaternion.Slerp(f.turn, Quaternion.identity, Mathf.SmoothStep(0f, 1f, k / 0.8f));
            f.copy.localScale = Vector3.one * (f.indoor ? 1f : GerWay.Size(k));
        }
        if (_closeAfter && _flights.Count == 0) OpenContainer(false);
    }

    private void Launch(Flight f)
    {
        // What of it can be seen. For things that are switched off as a whole, as if they were on.
        var seen = new List<MeshRenderer>();
        _hidden.TryGetValue(f.thing, out List<Renderer> hidden);
        foreach (MeshRenderer r in f.thing.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (hidden != null ? !hidden.Contains(r) : !r.enabled) continue;
            bool on = true;
            for (Transform t = r.transform; t != f.thing && on; t = t.parent) on = t.gameObject.activeSelf;
            if (hidden != null) on &= f.thing.gameObject.activeInHierarchy;
            if (on && r.TryGetComponent(out MeshFilter m) && m.sharedMesh != null) seen.Add(r);
        }
        f.way = new Vector3[0];
        f.seconds = 0.01f;
        if (seen.Count == 0) return;

        // The middle of it, from the meshes: a renderer that is off has no up-to-date bounds.
        var box = new Bounds(seen[0].transform.TransformPoint(seen[0].localBounds.center), Vector3.zero);
        foreach (MeshRenderer r in seen)
        {
            Bounds b = r.localBounds;
            for (int c = 0; c < 8; c++)
                box.Encapsulate(r.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1))));
        }

        f.copy = new GameObject(f.thing.name + " (flying)").transform;
        f.copy.position = box.center;
        foreach (MeshRenderer r in seen)
        {
            var part = new GameObject(r.name) { layer = r.gameObject.layer };
            part.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
            part.transform.localScale = r.transform.lossyScale;
            part.transform.SetParent(f.copy, true);
            part.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
            var copy = part.AddComponent<MeshRenderer>();
            copy.sharedMaterials = r.sharedMaterials;
            copy.shadowCastingMode = r.shadowCastingMode;
            copy.receiveShadows = r.receiveShadows;
        }

        Vector3 from = inside.position, door = mouth.position, to = box.center;
        if (f.indoor)
        {
            f.way = new[] { to + Vector3.up * settleHeight, to };
            f.seconds = settleSeconds;
            f.turn = Quaternion.identity;
            return;
        }
        float high = 4f + 0.12f * (to - door).magnitude;
        f.way = new[] { from, door, Vector3.Lerp(door, to, 0.35f) + Vector3.up * high, Vector3.Lerp(door, to, 0.75f) + Vector3.up * high, to + Vector3.up * 0.8f, to };
        float length = 0f;
        for (int i = 1; i < f.way.Length; i++) length += (f.way[i] - f.way[i - 1]).magnitude;
        f.seconds = Mathf.Clamp(length / flySpeed, 1.8f, 3.6f);
        f.turn = Quaternion.Euler(0f, UnityEngine.Random.Range(-140f, 140f), 0f);
    }

    private void Land(Flight f)
    {
        if (f.copy != null) Destroy(f.copy.gameObject);
        if (f.thing == null) return;
        if (_off.Remove(f.thing)) f.thing.gameObject.SetActive(true);
        if (_hidden.TryGetValue(f.thing, out List<Renderer> list))
        {
            foreach (Renderer r in list) if (r != null) r.enabled = true;
            _hidden.Remove(f.thing);
        }
    }
}
