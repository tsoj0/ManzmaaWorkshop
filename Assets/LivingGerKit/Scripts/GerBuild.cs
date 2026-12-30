using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR;

/// <summary>
/// Builds the ger step by step in Play mode: floor, lattice walls, pillars and crown, roof poles, the rope around the wall,
/// lining, felt, canvas, outer ropes, crown cover, stove. Folded walls open, rolled covers unroll and coiled ropes pay out.
/// While it builds, nothing can be picked up. At the end every part is back in its own place and works as before.
///
/// From your own code or a UI button: Play, Pause, TogglePlay, NextStep, PreviousStep, GoToStep, Restart, Finish.
/// The order and the times are in Building/GerBuild_Plan.json; the shapes come from GerRoll.cs.
/// </summary>
[DefaultExecutionOrder(100)]                   // after KitPart, so that every part already knows its home
public class GerBuild : MonoBehaviour
{
    [Serializable]
    class Step
    {
        public string name;
        public string mongolian;
        public float start;
        public float end;
    }

    [Serializable]
    class Cloth
    {
        public string name;
        public int kind;
        public float[] numbers;
        public float[] line;
        public float coilLength;
        public float coilInner;
        public float coilGap;
        public int coilTurns;
        public float[] origin;
        public float first;
        public float last;
        public int at;
        public int points;
        public int triangles;
    }

    [Serializable]
    class Track
    {
        public string part;
        public int cloth;
        public float start;
        public float carry;
        public float wait;
        public float roll;
        public float[] pile;
        public float[] turn;
        public float[] pivot;
        public float[] over;
        public float lift;
        public bool appear;
        public float[] home;
        public float angle;
        public float[] way;                     // Manzmaa project: the way out of the container (ger space), see GerStoryBuilder
        public float[] centre;                  // ... and what of the part follows it
    }

    [Serializable]
    class Plan
    {
        public float length;
        public Step[] steps;
        public Cloth[] cloths;
        public Track[] tracks;
    }

    /// <summary>The points of one cloth, rope or wall, and room to work in.</summary>
    class Shape
    {
        public Cloth info;
        public Vector3 origin;
        public Vector3[] home, normals, localNormals, shaped, shapedNormals, vertices, vertexNormals;
        public Vector4[] marks;
        public Vector2[] uv;
        public int[] triangles;
        public float[] coil;
        public Bounds bounds;
    }

    /// <summary>One part on its way from the pile to its place.</summary>
    class Mover
    {
        public Track track;
        public Transform part;
        public Transform parent;
        public Vector3 homePosition;
        public Quaternion homeRotation;
        public Vector3 pile, over, pivot;
        public Quaternion turn;
        public Renderer[] renderers;
        public bool windy;
        public float end;
        public int phase;                       // 0 = not set yet, 1 = waits in the pile, 2 = moves, 3 = in place
        public GameObject copy;                 // the soft copy that is shown until a cloth lies in its place
        public Mesh mesh;
        public float front, flex;
        public float settled;
        public Vector3[] way;                   // null: from the pile, as the plan says
        public Vector3 centre, gerHome, homeScale;
        public Quaternion gerTurn;
        public bool nested;                     // hangs under another part, so its parent isn't in ger space
    }

    [Header("What to build")]
    public Transform ger;
    public TextAsset plan;
    public TextAsset shapes;

    [Header("How to play")]
    [Tooltip("Start building as soon as the scene starts. Off: the ger simply stands there until you call Play.")]
    public bool playOnStart = true;
    [Tooltip("Stop after every step and wait for NextStep.")]
    public bool stepByStep = false;
    [Range(0.25f, 4f)]
    public float speed = 1f;
    [Tooltip("Show the parts lying beside the ger from the beginning. Off: each part appears when its turn comes.")]
    public bool showPiles = true;
    [Tooltip("Right controller: A = play / pause / next step, B = start again.")]
    public bool controllerButtons = false;

    [Tooltip("Sends the number of the step that starts (0 = floor).")]
    public UnityEvent<int> onStep;
    public UnityEvent onFinished;

    public bool IsBuilding { get; private set; }        // from the first moment until everything is in place
    public bool IsPlaying { get; private set; }
    public float Clock { get; private set; }            // seconds
    public float Length => data != null ? data.length : 0f;
    public int StepCount => data != null ? data.steps.Length : 0;
    public int CurrentStep { get; private set; } = -1;

    Plan data;
    Mover[] movers;
    Shape[] ready;
    byte[] raw;
    Collider[] colliders;
    bool[] colliderWasOn;
    readonly List<Mover> settling = new List<Mover>();
    MaterialPropertyBlock block;
    bool wasA, wasB;

    static readonly int Sway = Shader.PropertyToID("_WindSway");
    static readonly int Lift = Shader.PropertyToID("_WindLift");

    /// <summary>Name of a step, in English or Mongolian (Latin letters).</summary>
    public string StepName(int step, bool mongolian = false)
    {
        if (data == null || step < 0 || step >= data.steps.Length) return "";
        return mongolian ? data.steps[step].mongolian : data.steps[step].name;
    }

    // ---------------------------------------------------------------- controls

    /// <summary>Starts from the beginning, or goes on after a pause.</summary>
    public void Play()
    {
        if (data == null) return;
        if (!IsBuilding) Begin();
        IsPlaying = true;
    }

    public void Pause() => IsPlaying = false;

    public void TogglePlay()
    {
        if (IsPlaying) Pause();
        else Play();
    }

    public void Restart()
    {
        if (data == null) return;
        Begin();
        IsPlaying = true;
    }

    /// <summary>With Step By Step on: builds the next step. Otherwise: jumps to it.</summary>
    public void NextStep()
    {
        if (data == null) return;
        if (!IsBuilding || stepByStep) { Play(); return; }
        if (CurrentStep + 1 >= StepCount) Finish();
        else GoToStep(CurrentStep + 1);
    }

    public void PreviousStep()
    {
        if (data == null) return;
        GoToStep(IsBuilding ? Mathf.Max(0, CurrentStep - 1) : StepCount - 1);
    }

    public void GoToStep(int step)
    {
        if (data == null) return;
        SetClock(data.steps[Mathf.Clamp(step, 0, StepCount - 1)].start);
    }

    /// <summary>Shows the ger as it is at this second of the animation.</summary>
    public void SetClock(float seconds)
    {
        if (data == null) return;
        if (seconds >= data.length) { Finish(); return; }
        if (!IsBuilding) Begin();
        Clock = Mathf.Max(0f, seconds);
        Show();
        TellStep();
    }

    /// <summary>Everything in place at once.</summary>
    public void Finish()
    {
        if (data == null || !IsBuilding) return;
        Clock = data.length;
        Show();
        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null) colliders[i].enabled = colliderWasOn[i];
        foreach (var m in movers) DropCopy(m);
        ready = new Shape[data.cloths.Length];           // gives the memory back
        raw = null;
        IsPlaying = false;
        IsBuilding = false;
        CurrentStep = StepCount - 1;
        onFinished?.Invoke();
    }

    // ---------------------------------------------------------------- life

    void Start()
    {
        if (!Load()) return;
        if (playOnStart) Play();
    }

    void Update()
    {
        if (data == null) return;
        if (controllerButtons) ReadButtons();
        if (IsPlaying)
        {
            float next = Clock + Mathf.Min(Time.deltaTime, 0.1f) * speed;      // a slow frame must not skip half a step
            float stop = stepByStep ? data.steps[Mathf.Max(0, CurrentStep)].end : float.MaxValue;
            if (next >= stop && stop < data.length)
            {
                Clock = stop;
                Show();
                TellStep();
                IsPlaying = false;
            }
            else if (next >= data.length) Finish();
            else
            {
                Clock = next;
                Show();
                TellStep();
            }
        }
        for (int i = settling.Count - 1; i >= 0; i--)
            if (LetWindIn(settling[i])) settling.RemoveAt(i);
    }

    void OnDestroy()
    {
        if (movers != null)
            foreach (var m in movers) DropCopy(m);
    }

    void ReadButtons()
    {
        var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        right.TryGetFeatureValue(CommonUsages.primaryButton, out bool a);
        right.TryGetFeatureValue(CommonUsages.secondaryButton, out bool b);
        if (a && !wasA) TogglePlay();
        if (b && !wasB) Restart();
        wasA = a;
        wasB = b;
    }

    void TellStep()
    {
        int now = 0;
        while (now + 1 < data.steps.Length && Clock >= data.steps[now + 1].start) now++;
        if (now == CurrentStep) return;
        CurrentStep = now;
        onStep?.Invoke(now);
    }

    bool Load()
    {
        if (ger == null || plan == null || shapes == null)
        {
            Debug.LogError("Ger Build needs the ger and the two files from LivingGerKit/Building. Run Tools > Living Ger > Build Ger again.", this);
            return false;
        }
        var read = JsonUtility.FromJson<Plan>(plan.text);
        var parts = new Dictionary<string, Transform>();
        foreach (var t in ger.GetComponentsInChildren<Transform>(true)) parts[t.name] = t;

        var list = new List<Mover>();
        var missing = new List<string>();
        foreach (var track in read.tracks)
        {
            if (!parts.TryGetValue(track.part, out var part)) { missing.Add(track.part); continue; }
            var m = new Mover
            {
                track = track,
                part = part,
                parent = part.parent,
                homePosition = part.localPosition,
                homeRotation = part.localRotation,
                pile = ToVector(track.pile),
                over = ToVector(track.over),
                pivot = ToVector(track.pivot),
                turn = new Quaternion(track.turn[0], track.turn[1], track.turn[2], track.turn[3]),
                renderers = part.GetComponentsInChildren<Renderer>(true),
                end = track.start + track.carry + track.wait + track.roll
            };
            m.windy = track.cloth >= 0 && m.renderers.Length > 0 && m.renderers[0].sharedMaterial != null && m.renderers[0].sharedMaterial.HasProperty(Sway);
            list.Add(m);
        }
        if (missing.Count > 0) Debug.LogWarning($"Ger Build: {missing.Count} parts are not in the scene and are left out: {string.Join(", ", missing)}", this);

        movers = list.ToArray();
        // Manzmaa project: the ways out of the container.
        foreach (var m in movers)
        {
            m.homeScale = m.part.localScale;
            m.gerHome = ger.InverseTransformPoint(m.part.position);
            m.gerTurn = Quaternion.Inverse(ger.rotation) * m.part.rotation;
            if (m.track.way == null || m.track.way.Length < 6) continue;
            m.centre = ToVector(m.track.centre);
            m.way = new Vector3[m.track.way.Length / 3 + 1];
            for (int i = 0; i < m.way.Length - 1; i++) m.way[i] = new Vector3(m.track.way[i * 3], m.track.way[i * 3 + 1], m.track.way[i * 3 + 2]);
            m.way[m.way.Length - 1] = m.centre + m.over;
        }
        // Manzmaa project: here the stove's doors and pipes hang under its body. A part that has its own turn must not appear with its parent.
        var own = new HashSet<Transform>();
        foreach (var m in movers) own.Add(m.part);
        foreach (var m in movers)
            for (var t = m.part.parent; t != null; t = t.parent) m.nested |= own.Contains(t);
        foreach (var m in movers)
            m.renderers = Array.FindAll(m.renderers, r => { var t = r.transform; while (t != m.part && !own.Contains(t)) t = t.parent; return t == m.part; });
        ready = new Shape[read.cloths.Length];
        block = new MaterialPropertyBlock();
        var found = new HashSet<Collider>();
        foreach (var m in movers)
            foreach (var c in m.part.GetComponentsInChildren<Collider>(true)) found.Add(c);
        colliders = new Collider[found.Count];
        found.CopyTo(colliders);
        colliderWasOn = new bool[colliders.Length];
        data = read;
        return true;
    }

    /// <summary>Takes the ger apart: everything back home first, then onto the piles.</summary>
    void Begin()
    {
        if (!IsBuilding)
        {
            foreach (var stove in ger.GetComponentsInChildren<StoveInteraction>(true)) stove.Clear();
            foreach (var p in ger.GetComponentsInChildren<KitPart>(true)) p.ReturnHome();
            for (int i = 0; i < colliders.Length; i++)
            {
                colliderWasOn[i] = colliders[i] != null && colliders[i].enabled;
                if (colliders[i] != null) colliders[i].enabled = false;
            }
        }
        foreach (var m in settling) m.renderers[0].SetPropertyBlock(null);
        settling.Clear();
        IsBuilding = true;
        CurrentStep = -1;
        Clock = 0f;
        foreach (var m in movers) m.phase = 0;
        Show();
        TellStep();
    }

    // ---------------------------------------------------------------- moving the parts

    void Show()
    {
        foreach (var m in movers)
        {
            int phase = Clock >= m.end ? 3 : (Clock > m.track.start ? 2 : 1);
            if (phase == m.phase && phase != 2) continue;
            bool cameHome = phase == 3 && m.phase == 2;
            m.phase = phase;

            if (phase == 3)
            {
                m.part.localPosition = m.homePosition;
                m.part.localRotation = m.homeRotation;
                m.part.localScale = m.homeScale;
                if (m.copy != null) m.copy.SetActive(false);
                Visible(m, true);
                if (m.windy && cameHome)
                {
                    m.settled = 0f;
                    if (!settling.Contains(m)) settling.Add(m);
                    LetWindIn(m);
                }
                continue;
            }

            bool seen = phase == 2 || (showPiles && !m.track.appear);
            float k = m.track.carry > 0f ? Mathf.Clamp01((Clock - m.track.start) / m.track.carry) : (phase == 2 ? 1f : 0f);
            Vector3 offset = GerRoll.Carry(k, m.pile, m.over, m.track.lift);
            Quaternion turn = Quaternion.Slerp(m.turn, Quaternion.identity, GerRoll.Turned(k));

            float size = 1f;
            Vector3 flown = Vector3.zero;
            if (m.way != null)
            {
                size = GerWay.Size(k);
                flown = GerWay.Along(m.way, GerRoll.Smooth(k / 0.82f)) - m.over * GerRoll.Smooth((k - 0.72f) / 0.28f);
            }

            if (m.track.cloth < 0 && m.way != null)
            {
                Visible(m, seen);
                Vector3 at = Flip(flown + turn * ((Back(m.gerHome) - m.centre) * size));
                Quaternion turned = Flip(turn) * m.gerTurn;
                if (m.nested) m.part.SetPositionAndRotation(ger.TransformPoint(at), ger.rotation * turned);
                else
                {
                    m.part.localPosition = at;
                    m.part.localRotation = turned;
                }
                m.part.localScale = m.homeScale * size;
                continue;
            }
            if (m.track.cloth < 0)
            {
                Visible(m, seen);
                m.part.localPosition = Flip(m.pivot + offset + turn * (Back(m.homePosition) - m.pivot));
                m.part.localRotation = Flip(turn) * m.homeRotation;
                continue;
            }

            Visible(m, false);
            if (!seen)
            {
                if (m.copy != null) m.copy.SetActive(false);
                continue;
            }
            var shape = Prepare(m);
            m.copy.SetActive(true);
            m.copy.transform.localPosition = m.way != null
                ? Flip(flown + turn * ((ToVector(m.track.home) - m.centre) * size))
                : Flip(m.pivot + offset + turn * (ToVector(m.track.home) - m.pivot));
            m.copy.transform.localScale = Vector3.one * size;
            m.copy.transform.localRotation = Flip(turn * Quaternion.AngleAxis(m.track.angle, Vector3.forward));      // forward = up in ger space
            float r = m.track.roll > 0f ? Mathf.Clamp01((Clock - m.track.start - m.track.carry - m.track.wait) / m.track.roll) : 1f;
            Bend(m, shape, shape.info.first + (shape.info.last - shape.info.first) * GerRoll.Ease(r), m.track.carry > 0f ? GerRoll.Bend(k) : 1f);
        }
    }

    static void Visible(Mover m, bool on)
    {
        foreach (var r in m.renderers)
            if (r != null && r.enabled != on) r.enabled = on;
    }

    /// <summary>A cloth that has just been laid starts to move in the wind little by little. True when it is done.</summary>
    bool LetWindIn(Mover m)
    {
        var r = m.renderers[0];
        if (r == null) return true;
        m.settled += Time.deltaTime / 2f;
        if (m.settled >= 1f || m.phase != 3)
        {
            r.SetPropertyBlock(null);
            return true;
        }
        float k = GerRoll.Smooth(m.settled);
        block.Clear();
        block.SetFloat(Sway, r.sharedMaterial.GetFloat(Sway) * k);
        block.SetFloat(Lift, r.sharedMaterial.GetFloat(Lift) * k);
        r.SetPropertyBlock(block);
        return false;
    }

    // ---------------------------------------------------------------- soft copies

    Shape Prepare(Mover m)
    {
        var s = ready[m.track.cloth];
        if (s == null) s = ready[m.track.cloth] = ReadShape(data.cloths[m.track.cloth]);
        if (m.copy != null) return s;

        m.mesh = new Mesh { name = "Build " + m.track.part };
        m.mesh.MarkDynamic();
        m.mesh.SetVertices(s.vertices);
        m.mesh.SetNormals(s.vertexNormals);
        m.mesh.SetUVs(0, s.uv);
        m.mesh.SetColors(new Color32[s.info.points]);            // wind marks, all zero: without them the shader would shake the copy
        m.mesh.SetTriangles(s.triangles, 0, false);
        m.mesh.bounds = s.bounds;
        m.front = float.NaN;

        m.copy = new GameObject("Build " + m.track.part) { layer = m.part.gameObject.layer };
        m.copy.transform.SetParent(m.parent, false);
        m.copy.AddComponent<MeshFilter>().sharedMesh = m.mesh;
        var r = m.copy.AddComponent<MeshRenderer>();
        r.sharedMaterials = m.renderers[0].sharedMaterials;
        r.shadowCastingMode = m.renderers[0].shadowCastingMode;
        r.receiveShadows = m.renderers[0].receiveShadows;
        return s;
    }

    void DropCopy(Mover m)
    {
        if (m.copy != null) Destroy(m.copy);
        if (m.mesh != null) Destroy(m.mesh);
        m.copy = null;
        m.mesh = null;
    }

    static void Bend(Mover m, Shape s, float front, float flex)
    {
        if (front == m.front && flex == m.flex) return;
        m.front = front;
        m.flex = flex;
        int n = s.info.points;
        GerRoll.Shape(s.info.kind, s.info.numbers, s.info.line, s.info.line.Length / 7, s.coil, s.home, s.normals, s.marks, s.localNormals, n, front, flex, s.shaped, s.shapedNormals);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = s.shaped[i];
            Vector3 q = s.shapedNormals[i];
            s.vertices[i] = new Vector3(s.origin.x - p.x, p.z - s.origin.z, s.origin.y - p.y);
            s.vertexNormals[i] = new Vector3(-q.x, q.z, -q.y);
        }
        m.mesh.SetVertices(s.vertices);
        m.mesh.SetNormals(s.vertexNormals);
    }

    /// <summary>
    /// One block of GerBuild_Shapes.bytes: positions (3 floats), marks (4 floats), normals (4 signed bytes), uv (2 ushorts), triangles (3 ushorts).
    /// </summary>
    Shape ReadShape(Cloth c)
    {
        if (raw == null) raw = shapes.bytes;                    // a copy each time it is asked, so it is kept while building
        int n = c.points;
        var s = new Shape
        {
            info = c,
            origin = ToVector(c.origin),
            home = new Vector3[n],
            normals = new Vector3[n],
            localNormals = new Vector3[n],
            shaped = new Vector3[n],
            shapedNormals = new Vector3[n],
            vertices = new Vector3[n],
            vertexNormals = new Vector3[n],
            marks = new Vector4[n],
            uv = new Vector2[n],
            triangles = new int[c.triangles * 3]
        };
        var f = new float[n * 7];
        Buffer.BlockCopy(raw, c.at, f, 0, n * 28);
        int normalsAt = c.at + n * 28;
        var u = new ushort[n * 2 + c.triangles * 3];
        Buffer.BlockCopy(raw, normalsAt + n * 4, u, 0, u.Length * 2);
        for (int i = 0; i < n; i++)
        {
            s.home[i] = new Vector3(f[i * 3], f[i * 3 + 1], f[i * 3 + 2]);
            int k = n * 3 + i * 4;
            s.marks[i] = new Vector4(f[k], f[k + 1], f[k + 2], f[k + 3]);
            int b = normalsAt + i * 4;
            s.normals[i] = new Vector3((sbyte)raw[b], (sbyte)raw[b + 1], (sbyte)raw[b + 2]).normalized;
            s.uv[i] = new Vector2(u[i * 2] / 65535f, u[i * 2 + 1] / 65535f);
        }
        for (int i = 0; i < s.triangles.Length; i += 3)         // Unity looks at triangles the other way round than Blender
        {
            s.triangles[i] = u[n * 2 + i];
            s.triangles[i + 1] = u[n * 2 + i + 2];
            s.triangles[i + 2] = u[n * 2 + i + 1];
        }
        if (c.coilTurns > 0)
        {
            s.coil = new float[4096];
            GerRoll.MakeCoil(c.coilLength, c.coilInner, c.coilGap, c.coilTurns, s.coil);
        }
        GerRoll.LocalNormals(c.kind, c.numbers, c.line, c.line.Length / 7, s.normals, s.marks, n, s.localNormals);

        var box = new Bounds(Flip(s.home[0] - s.origin), Vector3.zero);
        for (int i = 0; i < n; i++)
        {
            s.vertices[i] = Flip(s.home[i] - s.origin);
            s.vertexNormals[i] = Flip(s.normals[i]);
            box.Encapsulate(s.vertices[i]);
        }
        box.Expand(3f);                                         // room for the roll that lies beside or above it
        s.bounds = box;
        return s;
    }

    // ---------------------------------------------------------------- ger space (x east, y north, z up) <-> the model in Unity

    static Vector3 ToVector(float[] v) => new Vector3(v[0], v[1], v[2]);
    /// <summary>Ger space to Unity.</summary>
    static Vector3 Flip(Vector3 v) => new Vector3(-v.x, v.z, -v.y);
    /// <summary>Unity to ger space.</summary>
    static Vector3 Back(Vector3 v) => new Vector3(-v.x, -v.z, v.y);
    static Quaternion Flip(Quaternion q) => new Quaternion(q.x, -q.z, q.y, q.w);
}
