using System.Collections.Generic;
using UnityEngine;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;

/// <summary>
/// Lives on a shearable sheep. At start it catalogues every wool patch hanging off the sheep
/// (children on the Wool layer) and floats an <see cref="OverheadProgressBar"/> above the sheep
/// showing how many patches are still attached. Each cut (WoolCutter detaches the patch from the
/// sheep) drops the count and the bar.
///
/// On the shearing -> beating fade, PhaseManager calls <see cref="ClearWool"/> so every patch —
/// still attached or already on the ground — is destroyed in one go and the bar is hidden, while
/// the sheep itself keeps roaming. It can't be grabbed any more from then on.
/// </summary>
public class SheepWoolMeter : MonoBehaviour
{
    [Tooltip("Layer the wool patches live on (must match WoolCutter's wool layer).")]
    [SerializeField] private LayerMask woolLayer = 1 << 8; // "Wool"
    [Tooltip("Seconds between count refreshes. Counting is cheap, this just avoids per-frame work.")]
    [SerializeField] private float updateInterval = 0.1f;
    [Tooltip("World-space height of the bar above the sheep's back.")]
    [SerializeField] private float barMargin = 0.45f;

    [Tooltip("The sheep counts as shorn with this many patches still on: the last ones are hard to find.")]
    [SerializeField, Min(0)] private int patchesLeftOver = 10;

    private readonly List<Transform> _patches = new List<Transform>();
    private int _maxCount;
    private OverheadProgressBar _bar;
    private float _nextUpdate;
    private bool _cleared;
    private bool _done;
    private SheepFleece _fleece;

    /// <summary>True once the first patch is off.</summary>
    public bool Begun => _patches.Count > 0 && _remaining < _maxCount;
    /// <summary>True once enough of its wool is off.</summary>
    public bool IsShorn => _done || _cleared;
    private int _remaining;
    public int WoolLayerIndex { get { for (int i = 0; i < 32; i++) if ((woolLayer.value & (1 << i)) != 0) return i; return 8; } }

    private void Start()
    {
        // Catalogue every patch currently parented under this sheep.
        Transform[] all = GetComponentsInChildren<Transform>(true);
        foreach (Transform t in all)
            if (((1 << t.gameObject.layer) & woolLayer.value) != 0)
                _patches.Add(t);

        _fleece = GetComponent<SheepFleece>();
        _maxCount = _fleece != null ? Mathf.Max(_fleece.CoatSize, _patches.Count) : _patches.Count;   // its tufts can come later
        _remaining = _maxCount;
        if (_maxCount == 0) { enabled = false; return; } // not a wool sheep — no bar

        Renderer sizeSource = GetComponentInChildren<SkinnedMeshRenderer>();
        _bar = OverheadProgressBar.Create("WoolMeter_" + name, transform, sizeSource, barMargin);
        UpdateBar(_maxCount);
    }

    private void Update()
    {
        if (_cleared || _bar == null) return;
        if (Time.time < _nextUpdate) return;
        _nextUpdate = Time.time + updateInterval;

        if (_patches.Count == 0) return;     // still in its smooth wool
        int remaining = _remaining = CountRemaining();
        UpdateBar(remaining);
        if (remaining <= patchesLeftOver)
        {
            _bar.Show(false);
            if (!_done)
            {
                _done = true;
                var sheep = GetComponent<SheepWanderer>();
                if (sheep != null) sheep.GoToRiver();   // shorn: off to graze by the river
                if (TryGetComponent(out WoolTracker tracker)) tracker.SheepDone();
            }
        }
    }

    /// <summary>SheepFleece made the tufts.</summary>
    public void SetPatches(List<Transform> patches)
    {
        _patches.Clear();
        _patches.AddRange(patches);
        _remaining = _maxCount = _patches.Count;
    }

    // A patch counts as "still on the sheep" while it remains parented under us. WoolCutter cuts by
    // re-parenting the patch to the scene root, which flips IsChildOf false.
    private int CountRemaining()
    {
        int n = 0;
        for (int i = 0; i < _patches.Count; i++)
        {
            Transform t = _patches[i];
            if (t == null) continue;
            if (t.gameObject.activeInHierarchy && t.IsChildOf(transform)) n++;
        }
        return n;
    }

    private void UpdateBar(int remaining)
    {
        if (_bar == null) return;
        // Bar fills up as wool comes off: empty when every patch is still on, full once all have
        // that have to be are off.
        int removed = _maxCount - remaining;
        float fill = Mathf.Clamp01((float)removed / Mathf.Max(1, _maxCount - patchesLeftOver));
        _bar.SetValue(fill, remaining.ToString());
    }

    /// <summary>Destroy every patch this sheep ever had (attached or already sheared off) and hide
    /// the bar. Called by PhaseManager under the black fade when shearing ends.</summary>
    public void ClearWool()
    {
        _cleared = true;
        if (_fleece != null) _fleece.Finish();
        StopBeingGrabbable();
        for (int i = 0; i < _patches.Count; i++)
            if (_patches[i] != null) Destroy(_patches[i].gameObject);
        _patches.Clear();
        if (_bar != null) _bar.Show(false);
    }

    /// <summary>The sheep's grab components remember the colliders of all its wool patches from the
    /// start. Once the patches are destroyed, Meta's grab code throws on them every frame, and then
    /// nothing in the scene can be grabbed. So they're switched off (which unregisters them) first.</summary>
    private void StopBeingGrabbable()
    {
        foreach (var grab in GetComponentsInChildren<GrabInteractable>(true)) grab.enabled = false;
        foreach (var grab in GetComponentsInChildren<HandGrabInteractable>(true)) grab.enabled = false;
        foreach (var grab in GetComponentsInChildren<DistanceGrabInteractable>(true)) grab.enabled = false;
        foreach (var grab in GetComponentsInChildren<DistanceHandGrabInteractable>(true)) grab.enabled = false;
    }
}
