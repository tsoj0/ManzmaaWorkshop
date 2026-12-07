using UnityEngine;

/// <summary>
/// Lets both hands press FeltButtons from a distance. With controllers it casts from the controller
/// and presses on the index trigger; with hand tracking it casts from the hand's pointer pose and
/// presses on an index pinch. A short beam is drawn only while a button is aimed at, so it doesn't
/// clutter the rest of the experience. One instance in the scene is enough.
/// </summary>
public class FeltButtonPointer : MonoBehaviour
{
    [SerializeField] private float maxDistance = 8f;
    [SerializeField] private Color beamColor = new Color(1f, 0.95f, 0.85f, 0.9f);
    [SerializeField] private float beamWidth = 0.005f;

    private class Side
    {
        public bool right;
        public OVRHand hand;
        public LineRenderer beam;
        public FeltButton hovered;
        public bool wasPinching;
    }

    private OVRCameraRig _rig;
    private Side _left, _right;
    private readonly RaycastHit[] _hits = new RaycastHit[32];

    private void Start()
    {
        _rig = FindAnyObjectByType<OVRCameraRig>();
        _left = new Side { right = false };
        _right = new Side { right = true };

        foreach (var h in FindObjectsByType<OVRHand>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var which = h.GetHand();
            if (which == OVRPlugin.Hand.HandLeft && _left.hand == null) _left.hand = h;
            if (which == OVRPlugin.Hand.HandRight && _right.hand == null) _right.hand = h;
        }

        _left.beam = MakeBeam("FeltButtonBeam_L");
        _right.beam = MakeBeam("FeltButtonBeam_R");
    }

    private LineRenderer MakeBeam(string beamName)
    {
        var go = new GameObject(beamName);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.widthMultiplier = beamWidth;
        lr.numCapVertices = 2;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = new Color(beamColor.r, beamColor.g, beamColor.b, 0.15f);
        lr.endColor = beamColor;
        lr.enabled = false;
        return lr;
    }

    private void Update()
    {
        if (_rig == null) _rig = FindAnyObjectByType<OVRCameraRig>();
        if (_rig == null) return;
        Handle(_left);
        Handle(_right);
    }

    private void Handle(Side s)
    {
        var controller = s.right ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch;
        Ray ray;
        bool press;

        bool useHand = s.hand != null && s.hand.IsTracked && s.hand.IsPointerPoseValid
                       && !OVRInput.IsControllerConnected(controller);
        if (useHand)
        {
            var pose = s.hand.PointerPose;
            ray = new Ray(pose.position, pose.forward);
            bool pinching = s.hand.GetFingerIsPinching(OVRHand.HandFinger.Index);
            press = pinching && !s.wasPinching;
            s.wasPinching = pinching;
        }
        else
        {
            Transform anchor = s.right ? _rig.rightControllerAnchor : _rig.leftControllerAnchor;
            if (anchor == null) anchor = s.right ? _rig.rightHandAnchor : _rig.leftHandAnchor;
            if (anchor == null || !anchor.gameObject.activeInHierarchy) { SetHover(s, null, default); return; }
            ray = new Ray(anchor.position, anchor.forward);
            press = OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, controller);
            s.wasPinching = false;
        }

        FeltButton button = FindButton(ray, out Vector3 point);
        SetHover(s, button, button != null ? point : default);
        if (button != null)
        {
            s.beam.SetPosition(0, ray.origin);
            s.beam.SetPosition(1, point);
            if (press && button.Press() && !useHand)
                Haptic(controller);
        }
    }

    /// <summary>The nearest FeltButton along the ray, unless something solid is in front of it.</summary>
    private FeltButton FindButton(Ray ray, out Vector3 point)
    {
        point = default;
        int n = Physics.RaycastNonAlloc(ray, _hits, maxDistance, ~0, QueryTriggerInteraction.Collide);
        FeltButton best = null;
        float bestDist = float.MaxValue, solidDist = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var h = _hits[i];
            var b = h.collider.GetComponentInParent<FeltButton>();
            if (b != null && b.isActiveAndEnabled && b.Interactable)
            {
                if (h.distance < bestDist) { bestDist = h.distance; best = b; point = h.point; }
            }
            else if (!h.collider.isTrigger && h.collider.attachedRigidbody == null && h.distance < solidDist)
            {
                solidDist = h.distance;
            }
        }
        return best != null && bestDist <= solidDist + 0.01f ? best : null;
    }

    private static void SetHover(Side s, FeltButton b, Vector3 _)
    {
        if (s.hovered != b)
        {
            if (s.hovered != null) s.hovered.SetHovered(false);
            if (b != null) b.SetHovered(true);
            s.hovered = b;
        }
        if (s.beam != null) s.beam.enabled = b != null;
    }

    private void Haptic(OVRInput.Controller c)
    {
        OVRInput.SetControllerVibration(1f, 0.35f, c);
        StartCoroutine(StopHaptic(c));
    }

    private System.Collections.IEnumerator StopHaptic(OVRInput.Controller c)
    {
        yield return new WaitForSecondsRealtime(0.06f);
        OVRInput.SetControllerVibration(0f, 0f, c);
    }
}
