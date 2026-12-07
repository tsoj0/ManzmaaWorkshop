using UnityEngine;

/// <summary>
/// Makes a head-locked UI panel world-stable: it stays still in front of you (so a laser can rest on
/// its buttons) and only glides back in front when you look clearly away, move far, or teleport.
/// Head-locked panels move with every tiny head motion, which made their buttons hard to hit, and
/// head-locked content is also uncomfortable in VR.
/// </summary>
public class LazyFollowPanel : MonoBehaviour
{
    [Tooltip("Distance in front of the eyes (m). < 0 = use the panel's own distance at start.")]
    [SerializeField] private float distance = -1f;
    [Tooltip("Height relative to the eyes (m). NaN-free: use -99 to keep the panel's own offset.")]
    [SerializeField] private float heightOffset = -99f;
    [Tooltip("Re-centre once the panel is this many degrees away from where you look.")]
    [SerializeField] private float recenterAngle = 30f;
    [Tooltip("Stop gliding when back within this many degrees.")]
    [SerializeField] private float settleAngle = 3f;
    [SerializeField] private float followSpeed = 2.5f;
    [Tooltip("Snap instead of glide if the panel is this far (m) from where it should be (e.g. after a teleport).")]
    [SerializeField] private float snapDistance = 2.5f;

    private Transform _head;
    private bool _moving;
    private bool _placed;

    private void OnEnable()
    {
        _head = ExperienceEvents.Head;
        if (_head == null) return;
        // Learn the original head-locked placement, then detach so the panel lives in the world.
        if (transform.parent == _head)
        {
            if (distance < 0f) distance = Mathf.Max(0.6f, transform.localPosition.z);
            if (heightOffset < -50f) heightOffset = transform.localPosition.y;
            transform.SetParent(null, true);
        }
        if (distance < 0f) distance = 1.2f;
        if (heightOffset < -50f) heightOffset = -0.1f;
        Snap();
    }

    private void LateUpdate()
    {
        if (_head == null) { _head = ExperienceEvents.Head; if (_head == null) return; }
        if (!_placed) Snap();

        Vector3 fwd = Flat(_head.forward);
        Vector3 target = _head.position + fwd * distance + Vector3.up * heightOffset;
        Vector3 toPanel = Flat(transform.position - _head.position);
        float angle = Vector3.Angle(fwd, toPanel);

        if ((transform.position - target).magnitude > snapDistance) { Snap(); return; }
        if (angle > recenterAngle || Mathf.Abs(toPanel.magnitude - distance) > 0.5f ||
            Mathf.Abs(transform.position.y - target.y) > 0.35f)
            _moving = true;

        if (_moving)
        {
            transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime));
            if (angle < settleAngle && (transform.position - target).sqrMagnitude < 0.01f) _moving = false;
        }
        Face();
    }

    /// <summary>Place it straight in front now (e.g. when shown).</summary>
    public void Snap()
    {
        if (_head == null) return;
        transform.position = _head.position + Flat(_head.forward) * distance + Vector3.up * heightOffset;
        Face();
        _placed = true;
        _moving = false;
    }

    private void Face()
    {
        Vector3 away = transform.position - _head.position;
        if (away.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(away, Vector3.up);
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
    }
}
