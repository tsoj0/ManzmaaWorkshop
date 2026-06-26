using UnityEngine;
using UnityEngine.EventSystems; // OVRInputModule lives here

/// <summary>
/// Drives the OVRInputModule with whichever controller is currently pointing/triggering,
/// and shows a laser beam on each controller so the user can aim at world-space UI.
/// Self-contained: does not depend on the Interaction SDK interactor groups.
/// </summary>
public class OVRUIPointer : MonoBehaviour
{
    [SerializeField] private Transform rightAnchor;
    [SerializeField] private Transform leftAnchor;
    [SerializeField] private OVRInputModule inputModule;
    [SerializeField] private float beamLength = 3f;
    [SerializeField] private Color beamColor = new Color(0.30f, 0.85f, 1f, 1f);

    private LineRenderer _right, _left;

    private void Start()
    {
        _right = MakeBeam(rightAnchor);
        _left = MakeBeam(leftAnchor);
        if (inputModule != null && rightAnchor != null)
            inputModule.rayTransform = rightAnchor;
    }

    private LineRenderer MakeBeam(Transform t)
    {
        if (t == null) return null;
        var go = new GameObject("UILaser");
        go.transform.SetParent(t, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.widthMultiplier = 0.006f;
        lr.numCapVertices = 2;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.startColor = lr.endColor = beamColor;
        return lr;
    }

    private void Update()
    {
        float rt = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, OVRInput.Controller.RTouch);
        float lt = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, OVRInput.Controller.LTouch);
        bool useLeft = leftAnchor != null && lt > 0.1f && lt >= rt;

        if (inputModule != null)
        {
            inputModule.rayTransform = useLeft ? leftAnchor
                                               : (rightAnchor != null ? rightAnchor : inputModule.rayTransform);
            inputModule.joyPadClickButton = useLeft ? OVRInput.Button.SecondaryIndexTrigger
                                                    : OVRInput.Button.PrimaryIndexTrigger;
        }

        DrawBeam(_right, rightAnchor);
        DrawBeam(_left, leftAnchor);
    }

    private void DrawBeam(LineRenderer lr, Transform t)
    {
        if (lr == null || t == null) return;
        Vector3 start = t.position;
        Vector3 end = start + t.forward * beamLength;
        if (Physics.Raycast(start, t.forward, out RaycastHit hit, beamLength, ~0, QueryTriggerInteraction.Collide))
            end = hit.point;
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
    }
}
