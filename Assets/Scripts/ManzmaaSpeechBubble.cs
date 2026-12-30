using TMPro;
using UnityEngine;

/// <summary>
/// The chat bubble next to Manzmaa's head. ManzmaaFeedback.ShowInstruction puts every instruction here:
/// the words appear as she speaks and stay until the next line. It always faces the player, grows with
/// distance so it stays readable, and stands on whichever side of her is in view.
/// Built by Tools/Manzmaa/Set Up New Manzmaa.
/// </summary>
[DefaultExecutionOrder(60)]
public class ManzmaaSpeechBubble : MonoBehaviour
{
    public static ManzmaaSpeechBubble Instance { get; private set; }

    [SerializeField] private RectTransform panel;
    [SerializeField] private RectTransform tail;
    [SerializeField] private TMP_Text text;
    [SerializeField] private CanvasGroup group;

    [Header("Size")]
    [Tooltip("Metres per canvas unit when the player is Near Distance away.")]
    [SerializeField] private float unit = 0.0016f;
    [SerializeField] private float nearDistance = 2f;
    [SerializeField] private float maxGrow = 4f;
    [SerializeField] private Vector2 padding = new Vector2(44f, 34f);
    [SerializeField] private float maxTextWidth = 520f;

    [Header("Place")]
    [Tooltip("Gap (m) between the middle of her head and the bubble.")]
    [SerializeField] private float besideHead = 0.42f;
    [SerializeField] private float aboveHead = 0.16f;
    [Tooltip("Things without a collider that can stand in front of the bubble (the ger's posts). It then comes closer to the player.")]
    [SerializeField] private Renderer[] posts = new Renderer[0];

    private string _line;
    private float _shown, _pop;       // letters shown; 0..1 open
    private float _side = 1f;         // +1 right of her as the player sees it, -1 left
    private float _placedSide = 1f;
    private Transform _eye;
    private Camera _camera;

    public bool IsShowing => !string.IsNullOrEmpty(_line);

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        text.raycastTarget = false;
        group.alpha = 0f;
        group.blocksRaycasts = group.interactable = false;
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    public void Show(string line)
    {
        if (string.IsNullOrEmpty(line)) { Hide(); return; }
        _line = line;
        _shown = 0f;
        _pop = Mathf.Min(_pop, 0.5f);   // a small pop for a new line
        text.text = line;
        text.maxVisibleCharacters = 0;
        Vector2 size = text.GetPreferredValues(line, maxTextWidth, 0f);
        size.x = Mathf.Min(size.x, maxTextWidth);
        text.rectTransform.sizeDelta = size;
        panel.sizeDelta = size + padding * 2f;
        ChooseSide(true);
    }

    public void Hide() => _line = null;

    /// <summary>True if the player can read the bubble now. ManzmaaFeedback shows the HUD strip if not.</summary>
    public bool IsInView
    {
        get
        {
            if (!IsShowing || !FindEye()) return false;
            if ((transform.position - _eye.position).magnitude > 11f) return false;
            Vector3 v = _camera.WorldToViewportPoint(transform.position);
            return v.z > 0f && v.x > 0.08f && v.x < 0.92f && v.y > 0.05f && v.y < 0.95f;
        }
    }

    private bool FindEye()
    {
        if (_camera == null) { _camera = Camera.main; _eye = _camera != null ? _camera.transform : null; }
        return _camera != null;
    }

    /// <summary>On the side nearest the middle of the player's view.</summary>
    private void ChooseSide(bool now)
    {
        ManzmaaCharacter her = ManzmaaCharacter.Instance;
        if (her == null || !FindEye()) return;
        Vector3 local = _eye.InverseTransformPoint(her.HeadPosition);
        if (local.z <= 0f) return;
        float across = local.x / local.z;
        if (now || Mathf.Abs(across) > 0.35f) _side = across > -0.08f ? -1f : 1f;
    }

    private float _near = 1f, _free = 1f, _nextCheck;
    private readonly RaycastHit[] _hits = new RaycastHit[12];

    /// <summary>How far along the way from the player to <paramref name="at"/> the view of the whole bubble is free, 0..1.</summary>
    private float FreeShare(Vector3 at, Vector3 halfWidth, ManzmaaCharacter her)
    {
        float free = 1f;
        Vector3 eye = _eye.position;
        for (int i = -2; i <= 2; i++)
        {
            Vector3 to = at + halfWidth * (i * 0.5f) - eye;
            float length = to.magnitude;
            var ray = new Ray(eye, to);
            int n = Physics.RaycastNonAlloc(ray, _hits, length, ~(1 << KitchenItem.GrabLayer), QueryTriggerInteraction.Collide);
            for (int h = 0; h < n; h++)
                if (_hits[h].distance > 0.45f && (!_hits[h].collider.isTrigger || _hits[h].collider.TryGetComponent(out FurnitureInfo _)) && !_hits[h].collider.transform.IsChildOf(her.transform)) free = Mathf.Min(free, _hits[h].distance / length);
            foreach (Renderer post in posts)
                if (post != null && post.bounds.IntersectRay(ray, out float d) && d > 0.45f && d < length) free = Mathf.Min(free, d / length);
        }
        return free < 1f ? Mathf.Max(0.3f, free * 0.92f) : 1f;
    }

    private void LateUpdate()
    {
        ManzmaaCharacter her = ManzmaaCharacter.Instance;
        bool open = IsShowing && her != null && FindEye();
        _pop = Mathf.MoveTowards(_pop, open ? 1f : 0f, Time.deltaTime * 5f);
        group.alpha = ManzmaaCharacter.IsHidden ? 0f : Mathf.Clamp01(_pop * 1.5f);
        if (_pop <= 0f || her == null || !FindEye()) return;

        ManzmaaActing acting = ManzmaaActing.Instance;
        if (open)
        {
            _shown += Time.deltaTime * (acting != null ? acting.LettersPerSecond : 24f);
            text.maxVisibleCharacters = Mathf.FloorToInt(_shown);
        }

        ChooseSide(false);
        _placedSide = Mathf.MoveTowards(_placedSide, _side, Time.deltaTime * 6f);

        Vector3 head = her.HeadPosition;
        Vector3 to = head - _eye.position;
        float grow = Mathf.Clamp(to.magnitude / nearDistance, 0.8f, maxGrow);
        float scale = unit * grow * Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0f, 1f, _pop));
        transform.localScale = Vector3.one * scale;

        Vector3 right = Vector3.Cross(Vector3.up, new Vector3(to.x, 0f, to.z).normalized);
        Vector2 half = panel.sizeDelta * (0.5f * scale);
        Vector3 at = head + right * (_placedSide * (besideHead + half.x))
                   + Vector3.up * (aboveHead + Mathf.Max(0f, half.y - 0.1f))
                   - to.normalized * Mathf.Min(0.35f, to.magnitude * 0.2f);
        // Something in between: the bubble comes in front of it and gets smaller, so it looks the same size.
        if (Time.time >= _nextCheck) { _nextCheck = Time.time + 0.15f; _free = FreeShare(at, right * half.x, her); }
        _near = Mathf.MoveTowards(_near, _free, Time.deltaTime * 2f);
        transform.localScale = Vector3.one * (scale * _near);
        transform.position = Vector3.Lerp(_eye.position, at, _near);
        transform.rotation = Quaternion.LookRotation(at - _eye.position, Vector3.up);

        // The tail points back at her.
        bool toLeft = _placedSide > 0f;
        tail.anchorMin = tail.anchorMax = new Vector2(toLeft ? 0f : 1f, 0.28f);
        tail.localScale = new Vector3(toLeft ? 1f : -1f, 1f, 1f);
        tail.anchoredPosition = new Vector2(toLeft ? 8f : -8f, 0f);
    }
}
