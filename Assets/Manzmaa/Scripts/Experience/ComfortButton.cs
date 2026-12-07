using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Makes a UI button easy to hit with the controller laser: a larger invisible hit area around it,
/// a light haptic tick when the laser reaches it, a firmer tick and a soft click when pressed, and
/// a small grow on hover so you can see it's targeted.
/// </summary>
[RequireComponent(typeof(Button))]
public class ComfortButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [Tooltip("Extra hit area around the button (fraction of its size on each side).")]
    [SerializeField] private float hitPadding = 0.35f;
    [SerializeField] private float hoverScale = 1.08f;
    [SerializeField] private AudioClip clickClip;
    [SerializeField, Range(0f, 1f)] private float clickVolume = 0.6f;

    private Vector3 _baseScale;
    private bool _hover;

    private void Awake()
    {
        _baseScale = transform.localScale;
        var rt = (RectTransform)transform;
        if (transform.Find("HitArea") == null)
        {
            var hit = new GameObject("HitArea", typeof(RectTransform), typeof(Image));
            var hrt = (RectTransform)hit.transform;
            hrt.SetParent(rt, false);
            hrt.SetAsFirstSibling();
            hrt.anchorMin = Vector2.zero; hrt.anchorMax = Vector2.one;
            float px = rt.rect.width * hitPadding, py = rt.rect.height * hitPadding;
            hrt.offsetMin = new Vector2(-px, -py);
            hrt.offsetMax = new Vector2(px, py);
            var img = hit.GetComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0f);   // invisible, still catches the laser
            img.raycastTarget = true;
        }
    }

    private void OnDisable()
    {
        _hover = false;
        transform.localScale = _baseScale;
    }

    private void Update()
    {
        var target = _hover ? _baseScale * hoverScale : _baseScale;
        transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
    }

    public void OnPointerEnter(PointerEventData e)
    {
        _hover = true;
        StartCoroutine(Buzz(0.35f, 0.04f));
    }

    public void OnPointerExit(PointerEventData e) => _hover = false;

    public void OnPointerClick(PointerEventData e)
    {
        StartCoroutine(Buzz(0.8f, 0.07f));
        var head = ExperienceEvents.Head;
        if (clickClip != null && head != null) AudioSource.PlayClipAtPoint(clickClip, head.position, clickVolume);
    }

    private static IEnumerator Buzz(float amp, float seconds)
    {
        var c = OVRInput.GetActiveController();
        if (c == OVRInput.Controller.None || c == OVRInput.Controller.Hands) c = OVRInput.Controller.Touch;
        OVRInput.SetControllerVibration(1f, amp, c);
        yield return new WaitForSecondsRealtime(seconds);
        OVRInput.SetControllerVibration(0f, 0f, c);
    }
}
