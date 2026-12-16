using UnityEngine;

/// <summary>
/// Info for one tappable object: the living-ger furniture (F_*) and the outdoor camp props (SM_*).
/// FurniturePointer shows it in the shared FurniturePopup just above <see cref="AnchorPosition"/>.
/// If Mongolian text is added, the popup's TMP font asset needs Cyrillic incl. Ө ө Ү ү.
/// </summary>
public class FurnitureInfo : MonoBehaviour
{
    public string title;
    [TextArea(3, 10)] public string body = "TODO";
    [Tooltip("Where the pop-up appears. Auto-assigned to the child named Info_<this object's name>. " +
             "If empty, the pop-up sits just above the top of the object's renderers.")]
    public Transform anchor;

    [Tooltip("Gap between the top of the object and the bottom of the pop-up (no anchor only).")]
    public float topMargin = 0.15f;

    private bool _hasTop;
    private Vector3 _topLocal;   // top-centre of the renderer bounds, in this object's local space

    /// <summary>The point the pop-up's bottom edge rests on.</summary>
    public Vector3 AnchorPosition
    {
        get
        {
            if (anchor != null) return anchor.position;
            if (!_hasTop) CacheTop();
            return transform.TransformPoint(_topLocal) + Vector3.up * topMargin;
        }
    }

    private void CacheTop()
    {
        _hasTop = true;
        var rs = GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { _topLocal = Vector3.up * 0.3f; return; }
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        _topLocal = transform.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z));
    }

    private void Reset() => AutoAssignAnchor();

    private void OnValidate()
    {
        _hasTop = false;
        if (anchor == null) AutoAssignAnchor();
    }

    public void AutoAssignAnchor()
    {
        var t = transform.Find("Info_" + name);
        if (t != null) anchor = t;
    }
}
