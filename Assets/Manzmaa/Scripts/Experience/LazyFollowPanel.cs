using UnityEngine;

/// <summary>
/// The HUD panel (tutorial video + Previous / Restart / Next). Locked to the view with no follow delay:
/// it sits just below eye level while you're using it, and after a few seconds without interaction it
/// shrinks and docks in the top-right corner of your view. Point at it (or at one of its buttons) and
/// it comes back to full size in the middle.
/// (Name kept from the old lazy-follow version so existing scene references still work.)
/// </summary>
public class LazyFollowPanel : MonoBehaviour
{
    [Tooltip("The panel never appears. Also Tools/Manzmaa/Hide The Three-Button Screen.")]
    [SerializeField] private bool switchedOff = true;
    /// <summary>True: TutorialSequence leaves the panel out when it shows the HUD.</summary>
    public bool SwitchedOff => switchedOff;

    [Header("Full size (in use)")]
    [Tooltip("Distance in front of the eyes (m). < 0 = use the panel's own distance at start.")]
    [SerializeField] private float distance = -1f;
    [Tooltip("Position when in use: right / up of the view centre (m). Off to the upper right, so it\n" +
             "doesn't sit in front of what the user is doing.")]
    [SerializeField] private Vector2 viewOffset = new Vector2(0.2f, 0.1f);

    [Header("Docked (idle)")]
    [Tooltip("Seconds without interaction before the panel docks in the corner.")]
    [SerializeField] private float idleSeconds = 6f;
    [Tooltip("Size when docked, as a fraction of full size.")]
    [SerializeField, Range(0.1f, 1f)] private float dockScale = 0.4f;
    [Tooltip("Docked position: right / up of the view centre, at the same distance (m).")]
    [SerializeField] private Vector2 dockOffset = new Vector2(0.34f, 0.26f);
    [Tooltip("How fast it shrinks into / grows out of the corner (per second).")]
    [SerializeField] private float dockSpeed = 6f;

    [Header("Wake by pointing")]
    [Tooltip("Max length of the controller ray that wakes the docked panel (m).")]
    [SerializeField] private float pointDistance = 5f;

    private Transform _head;
    private Vector3 _baseScale;
    private float _lastInteraction;
    private float _dock;          // 0 = full size in the middle, 1 = docked in the corner
    private FeltButton[] _buttons;
    private Bounds _localRect;    // the panel's face, in its own space (for the pointing test)
    private bool _ready;
    private OVRCameraRig _rig;

    private void Awake()
    {
        _baseScale = transform.localScale;
        if (distance < 0f) distance = transform.localPosition.z > 0.3f ? transform.localPosition.z : 0.8f;
        _buttons = GetComponentsInChildren<FeltButton>(true);
        _localRect = LocalBounds();
    }

    private void OnEnable()
    {
        Attach();
        Wake();
        _dock = 0f;
        Apply();
    }

    /// <summary>Bring the panel back to full size in front of you (new content, or you pointed at it).</summary>
    public void Wake() => _lastInteraction = Time.unscaledTime;

    /// <summary>Tuck the panel into its corner, and from now on keep it there unless it's pointed at
    /// (the end of the experience, when the big Restart button takes the middle of the view).</summary>
    public void StayDocked()
    {
        idleSeconds = 0f;
        _lastInteraction = float.MinValue;
    }

    /// <summary>Kept for older callers: same as Wake, and jumps straight to full size.</summary>
    public void Snap()
    {
        Wake();
        _dock = 0f;
        Apply();
    }

    private void LateUpdate()
    {
        if (!_ready) { Attach(); if (!_ready) return; }

        if (IsBeingUsed()) Wake();
        float target = Time.unscaledTime - _lastInteraction > idleSeconds ? 1f : 0f;
        _dock = Mathf.MoveTowards(_dock, target, dockSpeed * Time.unscaledDeltaTime);
        Apply();
    }

    /// <summary>Child of the eyes, so it follows the view exactly, with no lag.</summary>
    private void Attach()
    {
        _head = ExperienceEvents.Head;
        if (_head == null) { _ready = false; return; }
        if (transform.parent != _head) transform.SetParent(_head, false);
        _ready = true;
    }

    private void Apply()
    {
        if (!_ready) return;
        float t = Mathf.SmoothStep(0f, 1f, _dock);
        Vector3 centre = new Vector3(viewOffset.x, viewOffset.y, distance);
        Vector3 corner = new Vector3(dockOffset.x, dockOffset.y, distance);
        Vector3 pos = Vector3.Lerp(centre, corner, t);
        transform.localPosition = pos;
        transform.localRotation = Quaternion.LookRotation(pos, Vector3.up);   // face the eyes
        transform.localScale = _baseScale * Mathf.Lerp(1f, dockScale, t);
    }

    private bool IsBeingUsed()
    {
        foreach (var b in _buttons)
            if (b != null && b.isActiveAndEnabled && b.IsHovered) return true;

        if (_rig == null) _rig = FindAnyObjectByType<OVRCameraRig>();
        if (_rig == null) return false;
        return PointsAtPanel(_rig.rightControllerAnchor) || PointsAtPanel(_rig.leftControllerAnchor);
    }

    /// <summary>Ray from a controller against the panel's face (maths only, no collider in the way of
    /// other pointers).</summary>
    private bool PointsAtPanel(Transform anchor)
    {
        if (anchor == null || !anchor.gameObject.activeInHierarchy) return false;
        Vector3 o = transform.InverseTransformPoint(anchor.position);
        Vector3 d = transform.InverseTransformDirection(anchor.forward);
        if (Mathf.Abs(d.z) < 1e-4f) return false;
        float k = (_localRect.center.z - o.z) / d.z;
        if (k <= 0f) return false;
        Vector3 hit = o + d * k;
        if ((transform.TransformPoint(hit) - anchor.position).magnitude > pointDistance) return false;
        Vector3 e = _localRect.extents;
        return Mathf.Abs(hit.x - _localRect.center.x) <= e.x && Mathf.Abs(hit.y - _localRect.center.y) <= e.y;
    }

    /// <summary>Bounds of the panel's meshes in this transform's space.</summary>
    private Bounds LocalBounds()
    {
        var b = new Bounds(Vector3.zero, new Vector3(0.3f, 0.2f, 0.01f));
        bool any = false;
        foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds m = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = m.center + Vector3.Scale(m.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }
}
