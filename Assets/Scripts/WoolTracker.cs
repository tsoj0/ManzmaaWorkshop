using UnityEngine;

/// <summary>
/// On every sheep that can be shorn. Counts the finished sheep (SheepWoolMeter says when one is) and goes
/// on to beating once enough of them are done.
/// </summary>
public class WoolTracker : MonoBehaviour
{
    [Header("Phase advance")]
    [Tooltip("Go from shearing to beating once this many sheep are shorn.")]
    [SerializeField, Min(1)] private int sheepToAdvance = 5;

    private static int _done;

    /// <summary>Sheep shorn so far.</summary>
    public static int Done => _done;

    /// <summary>The shearing goal in wool patches, for ManzmaaFeedback's cue at the half mark.</summary>
    public int PatchesToAdvance => sheepToAdvance * 170;

    private void Awake() => _done = 0;     // a new scene load starts at zero

    /// <summary>This sheep is shorn.</summary>
    public void SheepDone()
    {
        _done++;
        if (_done < sheepToAdvance) ManzmaaFeedback.Instance?.TellSheepDone(_done, sheepToAdvance);
        // Single-scene merge: PhaseManager owns the fade; asking again while it runs does nothing.
        else PhaseManager.Instance?.AdvancePhase(PhaseManager.Phase.Shearing);
    }
}
