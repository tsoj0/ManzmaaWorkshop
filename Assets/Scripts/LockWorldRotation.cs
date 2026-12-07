using UnityEngine;

/// <summary>
/// Keeps this transform's world rotation fixed (identity) every frame, so a position-following
/// child (e.g. the dim sphere parented to CenterEyeAnchor) does not inherit head-rotation jitter.
/// </summary>
[DefaultExecutionOrder(1000)]
public class LockWorldRotation : MonoBehaviour
{
    private void LateUpdate()
    {
        transform.rotation = Quaternion.identity;
    }
}
