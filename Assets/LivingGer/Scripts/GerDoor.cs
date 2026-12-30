using UnityEngine;

/// <summary>
/// On GER_Door_Leaf (its origin is the hinge), the outhouse door and the stove's fire door. FurniturePointer
/// toggles it when the player points at the door and presses the index trigger; the leaf swings around its
/// local Y between closed and open.
/// The leaf's BoxCollider swings with it, so a closed door blocks the player and an open one doesn't.
/// </summary>
public class GerDoor : MonoBehaviour
{
    [Tooltip("Swing angle (degrees, local Y) when open. Its sign makes the door open outward.")]
    [SerializeField] private float openAngle = 100f;
    [SerializeField] private float swingSeconds = 0.8f;
    [SerializeField] private bool startOpen;
    [SerializeField] private AudioClip swingSound;
    [Tooltip("The other leaf of a double door: it opens and closes along with this one.")]
    [SerializeField] private GerDoor otherLeaf;

    private Quaternion _closed;
    private float _t;
    private bool _open;
    private AudioSource _audio;

    public bool IsOpen => _open;
    /// <summary>A tap does nothing for now: the stove stays open while the player cooks.</summary>
    public bool Locked { get; set; }
    public float OpenAngle { get => openAngle; set => openAngle = value; }

    private void Awake()
    {
        _closed = transform.localRotation;
        _open = startOpen;
        _t = startOpen ? 1f : 0f;
        Apply();
    }

    public void Toggle() => SetOpen(!_open);

    public void SetOpen(bool open)
    {
        if (open == _open) return;
        _open = open;
        if (otherLeaf != null) otherLeaf.SetOpen(open);
        if (swingSound != null)
        {
            if (_audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.spatialBlend = 1f;
                _audio.playOnAwake = false;
            }
            _audio.PlayOneShot(swingSound);
        }
    }

    private void Update()
    {
        float target = _open ? 1f : 0f;
        if (Mathf.Approximately(_t, target)) return;
        _t = Mathf.MoveTowards(_t, target, Time.deltaTime / Mathf.Max(0.01f, swingSeconds));
        Apply();
    }

    private void Apply() =>
        transform.localRotation = _closed * Quaternion.Euler(0f, openAngle * Mathf.SmoothStep(0f, 1f, _t), 0f);
}
