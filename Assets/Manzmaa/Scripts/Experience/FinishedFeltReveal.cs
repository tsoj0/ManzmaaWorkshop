using System.Collections;
using UnityEngine;

/// <summary>
/// The payoff: when the felt is finished, the felt you made appears unrolled as a new rug in the
/// living ger ("This is our ger, our home…"). It unrolls from one end over a couple of seconds.
/// </summary>
public class FinishedFeltReveal : MonoBehaviour
{
    [SerializeField] private Transform rug;
    [SerializeField] private float unrollSeconds = 2.5f;

    private Vector3 _fullScale;

    private void Start()
    {
        if (rug == null) return;
        _fullScale = rug.localScale;
        rug.gameObject.SetActive(false);
        if (ExperienceEvents.Instance != null) ExperienceEvents.Instance.WhenBeat += OnBeat;
    }

    private void OnDestroy()
    {
        if (ExperienceEvents.Instance != null) ExperienceEvents.Instance.WhenBeat -= OnBeat;
    }

    private void OnBeat(ExperienceEvents.Beat b)
    {
        if (b == ExperienceEvents.Beat.Finished && rug != null) StartCoroutine(Unroll());
    }

    private IEnumerator Unroll()
    {
        rug.gameObject.SetActive(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / unrollSeconds)
        {
            float s = Mathf.SmoothStep(0.02f, 1f, t);
            rug.localScale = new Vector3(_fullScale.x, _fullScale.y, _fullScale.z * s);
            yield return null;
        }
        rug.localScale = _fullScale;
    }
}
