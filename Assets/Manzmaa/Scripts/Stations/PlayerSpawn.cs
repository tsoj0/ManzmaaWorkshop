using System.Collections;
using Oculus.Interaction.Locomotion;
using UnityEngine;

/// <summary>
/// Puts the player's feet here at the start of the game, facing this transform's forward (Y only),
/// through the same FirstPersonLocomotor path the teleport and FeltingSequence use, so the body
/// collider moves too. Falls back to moving the camera rig if there is no locomotor. Does nothing
/// when the scene was reloaded straight into Felting, which puts the player at its own table.
/// </summary>
public class PlayerSpawn : MonoBehaviour
{
    private IEnumerator Start()
    {
        // Let the rig and locomotor finish their own start-up first.
        yield return null;
        yield return null;

        // PhaseManager has jumped to the right phase by now (Restart / Previous).
        if (PhaseManager.Instance != null && PhaseManager.Instance.Current == PhaseManager.Phase.Felting) yield break;

        var pose = new Pose(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        var locomotor = FindAnyObjectByType<FirstPersonLocomotor>();
        if (locomotor != null)
        {
            locomotor.HandleLocomotionEvent(new LocomotionEvent(0, pose,
                LocomotionEvent.TranslationType.Absolute, LocomotionEvent.RotationType.Absolute));
            yield break;
        }

        var rig = FindAnyObjectByType<OVRCameraRig>();
        if (rig == null) yield break;
        Transform head = rig.centerEyeAnchor;
        float yaw = pose.rotation.eulerAngles.y - head.eulerAngles.y;
        rig.transform.RotateAround(head.position, Vector3.up, yaw);
        Vector3 offset = pose.position - head.position;
        offset.y = pose.position.y - rig.transform.position.y;
        rig.transform.position += offset;
    }
}
