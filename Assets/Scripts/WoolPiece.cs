using UnityEngine;

/// <summary>
/// Lives on a single sheared wool patch (added by WoolCutter the instant the patch is detached
/// and given a Rigidbody). Watches that Rigidbody and flips <see cref="isSettled"/> true once the
/// patch comes to rest, then reports the landing to ManzmaaFeedback exactly once.
///
/// Resting state — the Rigidbody going to sleep / dropping below a small speed — is what counts a
/// landing. Collision events are deliberately never used, and each piece counts at most once, so
/// later clumping/merging cannot change the tally.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class WoolPiece : MonoBehaviour
{
    [Tooltip("Speed (m/s) at/under which the piece is treated as at rest.")]
    [SerializeField] private float restSpeed = 0.05f;
    [Tooltip("Continuous seconds at/under restSpeed before the piece counts as settled.")]
    [SerializeField] private float restTime = 0.5f;
    [Tooltip("Grace period after spawn before settling can register (lets the piece fall clear first).")]
    [SerializeField] private float minFallTime = 0.25f;

    /// <summary>True once this piece has come to rest. Set once, never cleared.</summary>
    public bool isSettled { get; private set; }

    private Rigidbody _rb;
    private bool hasCountedLanding;
    private float _spawnTime;
    private float _restTimer;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _spawnTime = Time.time;
    }

    private void FixedUpdate()
    {
        if (isSettled) return;
        if (Time.time - _spawnTime < minFallTime) return;

        bool atRest = _rb == null
                      || _rb.IsSleeping()
                      || _rb.linearVelocity.sqrMagnitude <= restSpeed * restSpeed;

        _restTimer = atRest ? _restTimer + Time.fixedDeltaTime : 0f;

        if (_restTimer >= restTime)
            MarkSettled();
    }

    // Five sheep leave some 850 pieces behind. Only the newest stay, for the Quest's sake. The older ones
    // are switched off, not destroyed: the sheep's grab components still know their colliders.
    private const int MostOnGround = 220;
    private static readonly System.Collections.Generic.Queue<WoolPiece> _onGround = new System.Collections.Generic.Queue<WoolPiece>();

    private void KeepGroundTidy()
    {
        _onGround.Enqueue(this);
        while (_onGround.Count > MostOnGround)
        {
            WoolPiece old = _onGround.Dequeue();
            if (old != null && old.isActiveAndEnabled | old.gameObject.activeInHierarchy) old.StartCoroutine(old.ShrinkAway());
        }
    }

    private System.Collections.IEnumerator ShrinkAway()
    {
        Vector3 size = transform.localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
        {
            transform.localScale = size * (1f - t);
            yield return null;
        }
        gameObject.SetActive(false);
    }

    private void MarkSettled()
    {
        if (isSettled) return;
        isSettled = true;

        if (!hasCountedLanding)
        {
            hasCountedLanding = true;
            ManzmaaFeedback.Instance?.RegisterWoolLanded();
        }

        KeepGroundTidy();
        enabled = false; // settled for good — stop watching
    }
}
