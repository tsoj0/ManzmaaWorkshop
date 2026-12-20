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

    private readonly List<Transform> _patches = new List<Transform>();
    private int _maxCount;
    private OverheadProgressBar _bar;
    private float _nextUpdate;
    private bool _cleared;
    private bool _sentToRiver;

    private void Start()
    {
        // Catalogue every patch currently parented under this sheep.
        Transform[] all = GetComponentsInChildren<Transform>(true);
        foreach (Transform t in all)
            if (((1 << t.gameObject.layer) & woolLayer.value) != 0)
                _patches.Add(t);

        _maxCount = _patches.Count;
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

        int remaining = CountRemaining();
        UpdateBar(remaining);
        if (remaining <= 0)
        {
            _bar.Show(false);
            if (!_sentToRiver)
            {
                _sentToRiver = true;
                var sheep = GetComponent<SheepWanderer>();
                if (sheep != null) sheep.GoToRiver();   // fully sheared: off to graze by the river
            }
        }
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
        // fallen. The label still counts the patches remaining on the sheep (180 -> 0).
        int removed = _maxCount - remaining;
        float fill = _maxCount > 0 ? (float)removed / _maxCount : 0f;
        _bar.SetValue(fill, remaining.ToString());
    }

    /// <summary>Destroy every patch this sheep ever had (attached or already sheared off) and hide
    /// the bar. Called by PhaseManager under the black fade when shearing ends.</summary>
    public void ClearWool()
    {
        _cleared = true;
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
