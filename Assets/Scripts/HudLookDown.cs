using UnityEngine;

/// <summary>
/// Keeps the head-locked HUD readable while the player looks down at the felting table. The HUD sits
/// 0.9 m away, so when the head tips down it would sink into the table. While one of the listed
/// objects is showing, this swings the HUD up around the eyes by as much as the head looks down past
/// startAngle, so it seems to hang above the far side of the table instead.
/// Sits on FeedbackHUD, which must be a direct child of CenterEyeAnchor.
/// </summary>
public class HudLookDown : MonoBehaviour
{
    [Tooltip("The HUD only swings up while one of these is showing (the instruction strip, the end Restart button).")]
    [SerializeField] private GameObject[] whileShowing;
    [Tooltip("How far down the player can look (degrees) before the HUD stops following.")]
    [SerializeField, Range(0f, 45f)] private float startAngle = 6f;
    [Tooltip("The most the HUD swings up from its normal place in the view (degrees).")]
    [SerializeField, Range(0f, 45f)] private float maxSwing = 40f;
    [Tooltip("Degrees per second when the HUD swings up or back because something appeared or went away.")]
    [SerializeField] private float returnSpeed = 90f;

    private Vector3 _restPosition;
    private Quaternion _restRotation;
    private float _amount;   // 0 = normal place, 1 = full swing for the current look angle

    private void Awake()
    {
        _restPosition = transform.localPosition;
        _restRotation = transform.localRotation;
    }

    private void LateUpdate()
    {
        Transform eyes = transform.parent;
        if (eyes == null) return;

        _amount = Mathf.MoveTowards(_amount, AnyShowing() ? 1f : 0f, returnSpeed / Mathf.Max(1f, maxSwing) * Time.deltaTime);

        float down = Mathf.Asin(Mathf.Clamp(-eyes.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        float swing = Mathf.Clamp(down - startAngle, 0f, maxSwing) * _amount;
        Quaternion up = Quaternion.Euler(-swing, 0f, 0f);
        transform.localPosition = up * _restPosition;
        transform.localRotation = up * _restRotation;
    }

    private bool AnyShowing()
    {
        if (whileShowing == null) return false;
        foreach (GameObject go in whileShowing)
            if (go != null && go.activeInHierarchy) return true;
        return false;
    }
}
