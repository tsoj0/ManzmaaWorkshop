using UnityEngine;

/// <summary>
/// The raised work area of the Felting phase. Everything the player works on (table top, basket
/// stand, quilt, wool, rod and handle spots) is a child of this object, whose origin is on the table's
/// surface, so Height alone moves all of it. The legs are longer than the table is high and simply go
/// into the ground.
/// </summary>
public class FeltingTable : MonoBehaviour
{
    const float MinHeight = 0.6f, MaxHeight = 1.1f;

    [Tooltip("Height of the table's surface above the ground (meters).")]
    [SerializeField, Range(MinHeight, MaxHeight)] private float height = 0.8f;

    [Header("Set the height from the player (optional)")]
    [Tooltip("When felting starts, set the height from how tall the player is instead of using Height.")]
    [SerializeField] private bool fitToPlayer;
    [Tooltip("Table height as a share of the player's eye height. 0.5 = 0.8 m for eyes at 1.6 m.")]
    [SerializeField, Range(0.4f, 0.65f)] private float eyeHeightShare = 0.5f;
    [Tooltip("Lowest and highest table the player's height can give (meters).")]
    [SerializeField] private Vector2 fitRange = new Vector2(0.7f, 0.95f);

    public float Height
    {
        get => height;
        set { height = Mathf.Clamp(value, MinHeight, MaxHeight); Apply(); }
    }

    /// <summary>Called by FeltingSequence under the black fade, before the quilt is used.</summary>
    public void Prepare()
    {
        if (fitToPlayer)
        {
            var rig = FindAnyObjectByType<OVRCameraRig>();
            float eyes = rig != null ? rig.centerEyeAnchor.localPosition.y : 0f;   // floor-level tracking
            if (eyes > 1f) height = Mathf.Clamp(eyes * eyeHeightShare, fitRange.x, fitRange.y);
        }
        Apply();
    }

    private void OnValidate() => Apply();

    private void Apply()
    {
        Vector3 p = transform.localPosition;
        p.y = height;
        transform.localPosition = p;
    }
}
