using System;
using System.Collections;
using UnityEngine;
using Oculus.Interaction;

/// <summary>
/// Makes a wet-wool tuft something the player picks up from the basket and lays on the quilt.
/// Let go over the quilt and it snaps into the nearest free square (one tuft per square, via
/// WoolGrid); let go anywhere else and it floats back to its basket slot.
/// Once placed it can no longer be grabbed, so the grid can't be emptied again by accident.
/// Put this on the root of the WetWoolTuft prefab, next to WetWool and the Grabbable.
/// </summary>
[RequireComponent(typeof(WetWool))]
public class PlaceableWool : MonoBehaviour
{
    [SerializeField] private Grabbable _grabbable;
    [Tooltip("Highest (meters) above the quilt a tuft can be let go and still snap into its square.\n" +
             "Generous: the player lets go from where they stand, at waist or chest height.")]
    [SerializeField] private float maxDropHeight = 1.6f;
    [Tooltip("Seconds a dropped tuft takes to float back to its basket slot.")]
    [SerializeField] private float returnTime = 0.4f;

    /// <summary>The grid this tuft is placed on. Set by WoolSupply when it spawns the tuft.</summary>
    public WoolGrid Grid { get; set; }
    /// <summary>The basket slot this tuft returns to, and that is refilled once it is placed.</summary>
    public Transform Slot { get; set; }
    /// <summary>World scale the tuft grows to once it lands on a square (zero = keep its size).
    /// Set by WoolSupply: tufts are carried hand-sized and spread out to cover a square when placed.</summary>
    public Vector3 PlacedScale { get; set; }
    public bool IsPlaced { get; private set; }
    public bool IsHeld => _grabbable != null && _grabbable.SelectingPointsCount > 0;

    /// <summary>Raised once, the moment the tuft snaps into a square.</summary>
    public event Action<PlaceableWool> Placed;

    private WetWool _wool;
    private bool _releasePending;
    private Coroutine _returnRoutine;

    private void Awake()
    {
        _wool = GetComponent<WetWool>();
        if (_grabbable == null) _grabbable = GetComponent<Grabbable>();

        if (_grabbable != null)
            _grabbable.WhenPointerEventRaised += OnPointerEvent;
        else
            Debug.LogWarning("PlaceableWool: no Grabbable found; this tuft can't be picked up.", this);
    }

    private void OnDestroy()
    {
        if (_grabbable != null)
            _grabbable.WhenPointerEventRaised -= OnPointerEvent;
    }

    private void OnPointerEvent(PointerEvent evt)
    {
        if (IsPlaced) return;

        if (evt.Type == PointerEventType.Select && _returnRoutine != null)
        {
            StopCoroutine(_returnRoutine);   // caught again on its way back to the basket
            _returnRoutine = null;
        }

        // Handle the drop next frame, once the Grabbable has finished its own release work.
        if (evt.Type == PointerEventType.Unselect && _grabbable.SelectingPointsCount == 0)
            _releasePending = true;
    }

    private void Update()
    {
        if (IsPlaced || Grid == null) return;

        if (_releasePending)
        {
            _releasePending = false;
            Grid.SetHover(null);

            // Mark placed before snapping: filling the last square ends the placing step, which
            // clears every tuft that isn't placed out of the basket — this one included otherwise.
            IsPlaced = true;
            if (WithinDropHeight() && TrySnap(transform.position))
                LockInPlace();
            else
            {
                IsPlaced = false;
                _returnRoutine = StartCoroutine(ReturnToSlot());
            }
            return;
        }

        if (IsHeld)
            Grid.SetHover(WithinDropHeight() ? transform.position : (Vector3?)null);
    }

    /// <summary>Snap straight into the square under <paramref name="point"/>, without being carried there.</summary>
    public void PlaceAt(Vector3 point)
    {
        if (IsPlaced || Grid == null) return;
        if (_returnRoutine != null)
        {
            StopCoroutine(_returnRoutine);
            _returnRoutine = null;
        }

        // Marked placed before snapping, for the same reason as a drop (see Update).
        Grid.SetHover(null);
        IsPlaced = true;
        if (TrySnap(point)) LockInPlace();
        else IsPlaced = false;
    }

    /// <summary>Snap into a square at full size. It has to be spread out before snapping: the last tuft
    /// starts the rolling step straight from there, which skins the wool to the quilt as it is.</summary>
    private bool TrySnap(Vector3 point)
    {
        Vector3 carried = transform.localScale;
        SpreadOut();
        if (Grid.TrySnapWool(_wool, point)) return true;
        transform.localScale = carried;
        return false;
    }

    private void SpreadOut()
    {
        if (PlacedScale.x <= 0f) return;
        float parent = transform.parent != null ? transform.parent.lossyScale.x : 1f;
        transform.localScale = PlacedScale / Mathf.Max(parent, 1e-4f);
    }

    private bool WithinDropHeight()
    {
        float height = Grid.transform.InverseTransformPoint(transform.position).y * Grid.transform.lossyScale.y;
        return height >= -0.05f && height <= maxDropHeight;
    }

    private void LockInPlace()
    {
        // Switch off grabbing so the placed tuft stays put.
        foreach (var interactable in GetComponentsInChildren<GrabInteractable>(true)) interactable.enabled = false;
        foreach (var interactable in GetComponentsInChildren<Oculus.Interaction.HandGrab.HandGrabInteractable>(true)) interactable.enabled = false;
        foreach (var interactable in GetComponentsInChildren<DistanceGrabInteractable>(true)) interactable.enabled = false;
        foreach (var interactable in GetComponentsInChildren<Oculus.Interaction.HandGrab.DistanceHandGrabInteractable>(true)) interactable.enabled = false;

        if (_wool.Wetness <= 0f) _wool.DryPuff = 1.22f;     // dry wool fills its square
        Placed?.Invoke(this);
    }

    private IEnumerator ReturnToSlot()
    {
        if (Slot == null) { _returnRoutine = null; yield break; }

        Vector3 fromPos = transform.position;
        Quaternion fromRot = transform.rotation;
        for (float t = 0f; t < returnTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / returnTime);
            transform.SetPositionAndRotation(Vector3.Lerp(fromPos, Slot.position, k), Quaternion.Slerp(fromRot, Slot.rotation, k));
            yield return null;
        }
        transform.SetPositionAndRotation(Slot.position, Slot.rotation);
        _returnRoutine = null;
    }
}
