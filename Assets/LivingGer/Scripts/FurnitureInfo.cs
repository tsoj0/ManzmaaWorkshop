using UnityEngine;

/// <summary>
/// Info for one living-ger furniture piece (on each F_* object). FurniturePointer shows it in the
/// shared FurniturePopup at <see cref="anchor"/> (the piece's Info_F_* child, ~0.3 m above it).
/// If Mongolian text is added, the popup's TMP font asset needs Cyrillic incl. Ө ө Ү ү.
/// </summary>
public class FurnitureInfo : MonoBehaviour
{
    public string title;
    [TextArea(3, 10)] public string body = "TODO";
    [Tooltip("Where the pop-up appears. Auto-assigned to the child named Info_<this object's name>.")]
    public Transform anchor;

    /// <summary>Pop-up position: the anchor, or 0.3 m above the piece if the anchor is missing.</summary>
    public Vector3 AnchorPosition => anchor != null ? anchor.position : transform.position + Vector3.up * 0.3f;

    private void Reset() => AutoAssignAnchor();

    private void OnValidate()
    {
        if (anchor == null) AutoAssignAnchor();
    }

    public void AutoAssignAnchor()
    {
        var t = transform.Find("Info_" + name);
        if (t != null) anchor = t;
    }
}
