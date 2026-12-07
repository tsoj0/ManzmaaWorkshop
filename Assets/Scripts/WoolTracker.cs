using System.Collections.Generic;
using UnityEngine;

public class WoolTracker : MonoBehaviour
{
    [Header("Phase advance")]
    [Tooltip("Advance shearing -> beating once this many wool patches have been detached from the sheep.")]
    [SerializeField] private int patchesToAdvance = 180;

    private int _cutCount;
    private readonly HashSet<EntityId> _cutIDs = new HashSet<EntityId>();
    private bool _transitioning;

    /// <summary>The shearing goal: patches that must be detached before beating begins. Read by
    /// ManzmaaFeedback so the shear2 cue can fire at the half mark.</summary>
    public int PatchesToAdvance => patchesToAdvance;

    // Called by WoolCutter each time a wool patch is cut (detached).
    public void OnWoolCut(GameObject wool)
    {
        if (!_cutIDs.Add(wool.GetEntityId())) return;
        _cutCount++;

        if (!_transitioning && _cutCount >= patchesToAdvance)
        {
            _transitioning = true;
            // Single-scene merge: advance shearing -> beating once enough patches are detached.
            // PhaseManager owns the fade; the guard means a late second tracker can't skip ahead.
            PhaseManager.Instance?.AdvancePhase(PhaseManager.Phase.Shearing);
        }
    }
}
