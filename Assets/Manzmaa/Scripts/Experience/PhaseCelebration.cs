using System.Collections;
using UnityEngine;

/// <summary>
/// A small celebration each time a felt-making phase is finished: a burst of felt confetti in front
/// of you, a soft felt-bell chime and a happy haptic pulse. Kept short and in front of you (nothing
/// flying past your face) so it stays comfortable in VR.
/// </summary>
public class PhaseCelebration : MonoBehaviour
{
    [SerializeField] private ParticleSystem confetti;
    [SerializeField] private AudioClip chime;
    [SerializeField, Range(0f, 1f)] private float volume = 0.7f;
    [SerializeField] private float distance = 1.6f;

    private void Start()
    {
        if (ExperienceEvents.Instance != null) ExperienceEvents.Instance.WhenBeat += OnBeat;
    }

    private void OnDestroy()
    {
        if (ExperienceEvents.Instance != null) ExperienceEvents.Instance.WhenBeat -= OnBeat;
    }

    private void OnBeat(ExperienceEvents.Beat b)
    {
        // a phase was just completed when the next one starts, and at the very end
        if (b == ExperienceEvents.Beat.Beating || b == ExperienceEvents.Beat.Felting || b == ExperienceEvents.Beat.Finished)
            StartCoroutine(Celebrate(b == ExperienceEvents.Beat.Finished ? 2 : 1));
    }

    private IEnumerator Celebrate(int bursts)
    {
        var head = ExperienceEvents.Head;
        if (head == null) yield break;
        for (int i = 0; i < bursts; i++)
        {
            Vector3 fwd = head.forward; fwd.y = 0f; fwd.Normalize();
            if (confetti != null)
            {
                confetti.transform.position = head.position + fwd * distance + Vector3.up * 0.1f;
                confetti.transform.rotation = Quaternion.LookRotation(Vector3.up);
                confetti.Play(true);
            }
            if (chime != null) AudioSource.PlayClipAtPoint(chime, head.position + fwd * 0.5f, volume);
            OVRInput.SetControllerVibration(1f, 0.5f, OVRInput.Controller.Touch);
            yield return new WaitForSeconds(0.12f);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.Touch);
            yield return new WaitForSeconds(0.9f);
        }
    }
}
