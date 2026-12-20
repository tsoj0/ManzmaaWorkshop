using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using Oculus.Interaction;

/// <summary>
/// The wooden rod lying along the quilt's rolling edge. Grab it and push it across the quilt and
/// the quilt (with the wet wool skinned to it by QuiltRoller) rolls up as the hand moves, pushGain
/// times as far, so the far side never has to be reached. The rod stays on the edge of the roll and
/// doesn't have to be gripped exactly: the collider, which reaches back towards the player, is what
/// counts. Rolling only goes forwards. Push it past finishAt and the rest rolls up on its own and
/// onRolled fires.
/// </summary>
public class QuiltRollHandle : MonoBehaviour
{
    [SerializeField] private QuiltRoller roller;
    [SerializeField] private Grabbable _grabbable;
    [Tooltip("The rod's model. While the rod is held it stays on the rolling edge instead of in the hand.")]
    [SerializeField] private Transform model;
    [Tooltip("How far the quilt rolls for each meter the hand pushes the rod (1 = exactly with the hand).")]
    [SerializeField, Range(1f, 3f)] private float pushGain = 1f;
    [Tooltip("Roll progress (0..1) at which the roll is treated as done and finishes by itself.")]
    [SerializeField, Range(0.5f, 1f)] private float finishAt = 0.92f;
    [Tooltip("Seconds the automatic finish takes.")]
    [SerializeField] private float finishTime = 0.6f;
    [Tooltip("How far above the rolling edge the rod rests (meters).")]
    [SerializeField] private float restHeight = 0.04f;

    [Header("Events")]
    public UnityEvent onRolled;

    public bool IsHeld => _grabbable != null && _grabbable.SelectingPointsCount > 0;

    private Vector3 _start, _end;
    private bool _active, _done, _wasHeld;
    private float _grabbedAlong, _grabbedProgress;   // where the hand and the roll were when the rod was grabbed
    private Vector3 _modelPosition;                  // the model's own place on this object
    private Quaternion _modelRotation = Quaternion.identity;
    private bool _modelKnown;

    /// <summary>Measure the roll path and put the rod on the quilt's edge. Call while the quilt is flat,
    /// before QuiltRoller.AttachWoolOnQuilt.</summary>
    public void Begin()
    {
        if (_grabbable == null) _grabbable = GetComponent<Grabbable>();
        if (model != null && !_modelKnown)
        {
            _modelPosition = model.localPosition;
            _modelRotation = model.localRotation;
            _modelKnown = true;
        }
        gameObject.SetActive(true);

        // The rolling edge starts at one side of the quilt and ends on top of the finished roll.
        roller.SetProgress(1f);
        _end = roller.RollFront;
        roller.SetProgress(0f);
        _start = roller.RollFront;

        _active = true;
        _done = false;
        _wasHeld = false;
        RestOnEdge();
    }

    /// <summary>Roll the rest of the way by itself, as if the player had pushed past finishAt.</summary>
    public void FinishNow()
    {
        if (_active && !_done) StartCoroutine(Finish());
    }

    private void Update()
    {
        if (!_active || _done) return;

        if (!IsHeld)
        {
            _wasHeld = false;
            RestOnEdge();
            return;
        }

        // How far along the roll path the hand has pushed the rod since it was grabbed.
        Vector3 path = _end - _start;
        float along = Vector3.Dot(transform.position - _start, path) / path.sqrMagnitude;
        if (!_wasHeld)
        {
            _wasHeld = true;
            _grabbedAlong = along;
            _grabbedProgress = roller.Progress;
        }
        float rolled = _grabbedProgress + (along - _grabbedAlong) * pushGain;
        if (rolled > roller.Progress)
            roller.SetProgress(Mathf.Min(rolled, 1f));

        if (roller.Progress >= finishAt)
            StartCoroutine(Finish());
    }

    /// <summary>After the hand has moved this object, put the model back on the roll.</summary>
    private void LateUpdate()
    {
        if (_active && _modelKnown)
            model.SetPositionAndRotation(EdgePosition + roller.transform.rotation * _modelPosition, roller.transform.rotation * _modelRotation);
    }

    private Vector3 EdgePosition => roller.RollFront + roller.transform.up * restHeight;

    private void RestOnEdge() => transform.SetPositionAndRotation(EdgePosition, roller.transform.rotation);

    private IEnumerator Finish()
    {
        _done = true;

        // Drop out of the hand and stop being grabbable.
        foreach (var interactable in GetComponentsInChildren<GrabInteractable>(true)) interactable.enabled = false;
        foreach (var interactable in GetComponentsInChildren<Oculus.Interaction.HandGrab.HandGrabInteractable>(true)) interactable.enabled = false;

        float from = roller.Progress;
        for (float t = 0f; t < finishTime; t += Time.deltaTime)
        {
            roller.SetProgress(Mathf.Lerp(from, 1f, Mathf.SmoothStep(0f, 1f, t / finishTime)));
            RestOnEdge();
            yield return null;
        }
        roller.SetProgress(1f);

        onRolled?.Invoke();
        gameObject.SetActive(false);   // last: deactivating stops this coroutine
    }
}
