using System;
using System.Collections;
using System.Collections.Generic;
using Oculus.Interaction;
using TMPro;
using UnityEngine;

/// <summary>
/// Something the player picks up in the milk tea ending: a piece of argal, the match, the stove's lid, the
/// pot, or a container that pours (water, milk, dry tea, salt). It can only be grabbed while MilkTeaSequence
/// says so. The lid can also be tapped (FurniturePointer).
/// Let go and it either is used (MilkTeaSequence decides, on <see cref="Released"/>), falls to the ground
/// (argal outside), or floats back to where it stood.
/// Set up by Tools/Manzmaa/Build Milk Tea Ending, with the same grab parts as the wool tufts.
/// </summary>
public class KitchenItem : MonoBehaviour
{
    public enum Kind { Argal, Match, Pot, Water, Tea, Milk, Salt, Teapot, Bowl, Lid }

    public Kind kind;
    [Tooltip("Shown above it while it can be picked up. Empty = nothing.")]
    public string label;
    [SerializeField] private Grabbable grabbable;
    [Tooltip("Its mouth, for things that pour: the green arrow points out of the opening.")]
    public Transform spout;
    [Tooltip("Size inside the ger during the tea steps, as a share of its own size (a barrel is too big to lift).")]
    [Min(0.05f)] public float carryScale = 1f;
    [Tooltip("How far (degrees) it has to be tipped to pour.")]
    public float pourAngle = 60f;
    [Tooltip("Half the width of the opening (m): it pours over the lowest edge.")]
    [Min(0f)] public float mouthRadius;
    [Tooltip("Loose bits that fall out of it when it's tipped (dry tea, salt). Empty = it pours a stream.")]
    public ParticleSystem sprinkle;

    /// <summary>Raised a frame after the player lets go.</summary>
    public event Action<KitchenItem> Released;
    /// <summary>Raised when the player points at it and presses the trigger. Only the lid listens to that.</summary>
    public event Action<KitchenItem> Tapped;
    public bool CanTap => CanGrab && Tapped != null;
    public void Tap() => Tapped?.Invoke(this);
    /// <summary>It lies in the fire and glows like an ember.</summary>
    public bool Burns { get; set; }

    public bool IsHeld => grabbable != null && grabbable.SelectingPointsCount > 0;
    public bool CanGrab { get; private set; }
    /// <summary>Any item in a hand (FurniturePointer then ignores presses).</summary>
    public static bool AnyHeld
    {
        get
        {
            foreach (KitchenItem i in _all) if (i.IsHeld) return true;
            return false;
        }
    }
    private static readonly List<KitchenItem> _all = new List<KitchenItem>();

    public const int GrabLayer = 8;   // the layer of the wool tufts and handles: the player's body passes through
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseColorId = Shader.PropertyToID("_BaseColor");

    private readonly List<Behaviour> _interactables = new List<Behaviour>();
    private Renderer[] _renderers;
    private MaterialPropertyBlock _block;
    private Vector3 _home, _homeScale;
    private Quaternion _homeRotation;
    private bool _wasHeld, _glowing;
    private float _charred;      // 0..1, once it burns
    private Coroutine _moving;
    private TextMeshPro _label;
    private Transform _eye;

    private void Awake()
    {
        if (grabbable == null) grabbable = GetComponent<Grabbable>();
        foreach (MonoBehaviour b in GetComponentsInChildren<MonoBehaviour>(true))
            if (b is IInteractable) _interactables.Add(b);
        _renderers = GetComponentsInChildren<Renderer>(true);
        _block = new MaterialPropertyBlock();
        SetHome();
        foreach (Behaviour b in _interactables) b.enabled = false;
    }

    private void OnEnable() => _all.Add(this);
    private void OnDisable() => _all.Remove(this);

    /// <summary>Where it stands now is where it goes back to.</summary>
    public void SetHome()
    {
        _home = transform.position;
        _homeRotation = transform.rotation;
        _homeScale = transform.localScale;
    }

    /// <summary>Let the player pick it up, or not.</summary>
    public void SetGrabbable(bool on)
    {
        if (CanGrab == on) return;
        CanGrab = on;
        if (on)
        {
            // Baked light belongs to the place it stood in: once it can move it's lit by the probes.
            foreach (Renderer r in _renderers)
            {
                r.lightmapIndex = -1;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            }
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.gameObject.layer = GrabLayer;
            foreach (FurnitureInfo info in GetComponentsInChildren<FurnitureInfo>(true)) info.enabled = false;   // no info card while cooking
        }
        foreach (Behaviour b in _interactables) b.enabled = on;
        if (!on) SetGlow(0f);
    }

    /// <summary>Smaller, so it can be carried. Meant for when the screen is black.</summary>
    public void UseCarrySize()
    {
        transform.localScale = _homeScale * carryScale;
        SetHome();
    }

    /// <summary>Light it as if it stood there, wherever it's carried. The light probe under the ger's
    /// ceiling lamp is far too bright and the one inside the stove is black.</summary>
    public void LitFrom(Transform anchor)
    {
        foreach (Renderer r in _renderers) if (r != null) r.probeAnchor = anchor;
    }

    /// <summary>Put it back where it stood, at once.</summary>
    public void PutHome()
    {
        StopMoving();
        transform.SetPositionAndRotation(_home, _homeRotation);
    }

    /// <summary>Where it pours from: the lowest point of its rim.</summary>
    public Vector3 PourPoint
    {
        get
        {
            Vector3 down = Vector3.ProjectOnPlane(Vector3.down, spout.up);
            return spout.position + (down.sqrMagnitude > 0.0001f ? down.normalized * (mouthRadius * transform.lossyScale.y) : Vector3.zero);
        }
    }

    public float Tilt => spout != null ? Vector3.Angle(spout.up, Vector3.up) : 0f;
    public bool IsTipped => IsHeld && spout != null && Tilt >= pourAngle;

    private void Update()
    {
        bool held = IsHeld;
        if (_wasHeld && !held && CanGrab) StartCoroutine(TellReleased());
        if (held && !_wasHeld) StopMoving();
        _wasHeld = held;

        bool hint = CanGrab && !held;
        if (hint) SetGlow(0.24f + 0.18f * Mathf.Sin(Time.time * 3.5f));
        else if (Burns)
        {
            _charred = Mathf.MoveTowards(_charred, 1f, Time.deltaTime / 6f);
            SetGlow(0.1f + 0.5f * Mathf.PerlinNoise(Time.time * 1.7f, transform.position.x * 9f));
        }
        else if (_glowing) SetGlow(0f);
        ShowLabel(hint);
    }

    // The Grabbable finishes its own release first.
    private IEnumerator TellReleased()
    {
        yield return null;
        if (!IsHeld) Released?.Invoke(this);
    }

    // ---- Moving by itself ------------------------------------------------------------

    public void ReturnHome(float seconds = 0.45f) => MoveTo(_home, _homeRotation, seconds);

    /// <summary>Falls straight down to the ground and stays there.</summary>
    public void DropToGround()
    {
        float y = float.NegativeInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(transform.position + Vector3.up * 0.3f, Vector3.down, 6f, ~(1 << GrabLayer), QueryTriggerInteraction.Ignore))
            if (hit.rigidbody == null && hit.normal.y > 0.6f && hit.point.y > y) y = hit.point.y;
        if (float.IsNegativeInfinity(y)) y = _home.y;
        Vector3 to = new Vector3(transform.position.x, y + 0.01f, transform.position.z);
        float height = Mathf.Max(0.02f, transform.position.y - to.y);
        MoveTo(to, Quaternion.Euler(0f, transform.eulerAngles.y, 0f), Mathf.Sqrt(2f * height / 9.8f) + 0.05f, SetHome, true);
    }

    public void MoveTo(Vector3 position, Quaternion rotation, float seconds, Action then = null, bool fall = false, float scale = 1f)
    {
        StopMoving();
        _moving = StartCoroutine(Move(position, rotation, seconds, then, fall, scale));
    }

    private void StopMoving()
    {
        if (_moving != null) StopCoroutine(_moving);
        _moving = null;
    }

    private IEnumerator Move(Vector3 position, Quaternion rotation, float seconds, Action then, bool fall, float scale)
    {
        Vector3 from = transform.position, size = transform.localScale;
        Quaternion turn = transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, seconds))
        {
            float k = fall ? t * t : Mathf.SmoothStep(0f, 1f, t);
            transform.SetPositionAndRotation(Vector3.Lerp(from, position, k), Quaternion.Slerp(turn, rotation, k));
            transform.localScale = size * Mathf.Lerp(1f, scale, k);
            yield return null;
        }
        transform.SetPositionAndRotation(position, rotation);
        transform.localScale = size * scale;
        _moving = null;
        then?.Invoke();
    }

    // ---- Hints -------------------------------------------------------------------------

    private void SetGlow(float amount)
    {
        _glowing = amount > 0f;
        foreach (Renderer r in _renderers)
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            r.GetPropertyBlock(_block);
            _block.SetColor(EmissionId, (Burns ? new Color(1f, 0.22f, 0.03f) : new Color(1f, 0.75f, 0.3f)) * amount);
            if (Burns) _block.SetColor(BaseColorId, Color.Lerp(Color.white, new Color(0.28f, 0.2f, 0.17f), _charred));
            r.SetPropertyBlock(_block);
        }
    }

    private void ShowLabel(bool show)
    {
        if (string.IsNullOrEmpty(label)) return;
        if (_label == null)
        {
            if (!show) return;
            _label = new GameObject("Label").AddComponent<TextMeshPro>();
            _label.transform.SetParent(transform.parent, false);
            _label.text = label;
            _label.fontSize = 0.6f;
            _label.fontStyle = FontStyles.Bold;
            _label.alignment = TextAlignmentOptions.Center;
            _label.rectTransform.sizeDelta = new Vector2(1f, 0.1f);
            _label.color = new Color(1f, 0.95f, 0.85f);
            _label.outlineColor = new Color32(60, 30, 15, 255);
            _label.outlineWidth = 0.25f;
        }
        if (_label.gameObject.activeSelf != show) _label.gameObject.SetActive(show);
        if (!show) return;

        if (_eye == null && Camera.main != null) _eye = Camera.main.transform;
        float top = transform.position.y;
        foreach (Renderer r in _renderers) if (r != null && r.enabled && !(r is ParticleSystemRenderer)) top = Mathf.Max(top, r.bounds.max.y);
        _label.transform.position = new Vector3(transform.position.x, top + 0.07f, transform.position.z);
        if (_eye == null) return;
        Vector3 to = _label.transform.position - _eye.position;
        _label.transform.rotation = Quaternion.LookRotation(to, Vector3.up);
        _label.transform.localScale = Vector3.one * Mathf.Clamp(to.magnitude / 1.6f, 1f, 3f);
    }

    private void OnDestroy() { if (_label != null) Destroy(_label.gameObject); }
}
