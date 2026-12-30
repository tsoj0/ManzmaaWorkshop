using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Oculus.Interaction;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Rigidbody))]
public class SheepWanderer : MonoBehaviour
{
    [Header("Wandering")]
    [SerializeField] private Vector3 wanderCenter = Vector3.zero;
    [SerializeField] private float wanderAreaSize = 80f;
    [SerializeField] private float minIdleSeconds = 0.2f;
    [SerializeField] private float maxIdleSeconds = 1.5f;
    [SerializeField] private float arrivalThreshold = 0.6f;

    [Header("Staying out / getting unstuck")]
    [Tooltip("Seconds of pushing against something (a fence) without moving before picking a new spot.")]
    [SerializeField] private float stuckSeconds = 1.5f;

    [Header("Facing")]
    [SerializeField] private bool flipModelForward = true;
    [SerializeField] private float turnSpeedDegPerSec = 160f;

    [Header("Feet")]
    [Tooltip("How fast the walk animation's feet sweep the ground when it plays at normal speed (m/s). The animation " +
             "plays as fast as the sheep really goes, so the feet stay where they step.")]
    [SerializeField, Min(0.05f)] private float walkClipSpeed = 0.56f;

    [Header("Physics")]
    [SerializeField] private float bodyMass = 30f;
    [SerializeField] private float bodyDrag = 3f;

    [Header("Grab Integration")]
    [SerializeField] private Grabbable _grabbable;
    [SerializeField] private float grabAnimSpeed = 2f;
    [SerializeField] private float normalAnimSpeed = 1f;

    [Header("Idle Animation")]
    [SerializeField] private string walkStateName = "sheep";
    [SerializeField] private string idleStateName = "Idle";
    [SerializeField, Range(0f, 1f)] private float idleAnimationChance = 0.5f;
    [SerializeField] private float animationCrossfade = 0.2f;
    [Tooltip("How long to walk before rolling the dice again.")]
    [SerializeField] private float walkPhaseDuration = 5f;
    [Tooltip("Min/max seconds the sheep stays in the Idle pose when the dice picks Idle.")]
    [SerializeField] private float idlePhaseMinDuration = 2f;
    [SerializeField] private float idlePhaseMaxDuration = 4f;

    [Header("Audio")]
    [SerializeField] private AudioClip[] bleatClips;
    [SerializeField, Range(0f, 1f)] private float bleatVolume = 1f;
    [SerializeField] private float minGapBetweenBleats = 0.05f;
    [SerializeField] private float maxGapBetweenBleats = 0.3f;
    [SerializeField] private AudioSource _audioSource;

    private NavMeshAgent _agent;
    private Animator _animator;
    private Rigidbody _rb;
    private float _idleUntil;
    private int _activeGrabs;
    private float _navMeshY;
    private Coroutine _bleatLoop;
    private int _lastBleatIndex = -1;
    private bool _isIdling;
    private float _idleEndTime;
    private float _nextAnimationCheck;
    private int _areaMask = NavMesh.AllAreas;
    private bool _toRiver;
    private float _stuckCheckAt;
    private Vector3 _stuckCheckPos;
    private Vector3 _lastPosition;
    private float _lastYaw;
    private float _steps;            // how fast the feet have to go, m/s
    private float _stillFor;
    private bool _standing;          // it can't get on for a moment, so it stands instead of walking on the spot

    /// <summary>NavMesh area that only sheep avoid (the workshop and the gers).</summary>
    public const string BlockedArea = "SheepBlocked";

    void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _animator = GetComponent<Animator>();
        _rb = GetComponent<Rigidbody>();

        if (_agent != null)
        {
            _agent.updatePosition = false;
            _agent.updateRotation = false;
            _agent.autoBraking = false;
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;

            // Keep sheep paths out of the workshop and the gers (the guide trail still uses them).
            int blocked = NavMesh.GetAreaFromName(BlockedArea);
            if (blocked >= 0) _agent.areaMask &= ~(1 << blocked);
            _areaMask = _agent.areaMask;
        }
        if (_animator != null) _animator.applyRootMotion = false;
        if (_rb != null)
        {
            _rb.isKinematic = false;
            _rb.useGravity = false;
            _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ | RigidbodyConstraints.FreezePositionY;
            _rb.interpolation = RigidbodyInterpolation.None;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;   // no slipping through thin fence rails
            _rb.linearDamping = bodyDrag;
            _rb.angularDamping = 8f;
            _rb.mass = bodyMass;
        }
        if (_animator != null) _animator.cullingMode = AnimatorCullingMode.CullCompletely;
        if (_grabbable == null) _grabbable = GetComponent<Grabbable>();
        if (_grabbable != null) _grabbable.WhenPointerEventRaised += OnPointerEvent;

        if (_audioSource == null) _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 1f;
        }
    }

    void OnDestroy()
    {
        if (_grabbable != null) _grabbable.WhenPointerEventRaised -= OnPointerEvent;
    }

    void Start()
    {
        if (_animator != null) _animator.speed = normalAnimSpeed;
        SnapToNavMesh();
        _navMeshY = transform.position.y;
        _lastPosition = transform.position;
        _lastYaw = transform.eulerAngles.y;
        _idleUntil = Time.time + Random.Range(0f, maxIdleSeconds);
        _nextAnimationCheck = Time.time + walkPhaseDuration;
    }

    void Update()
    {
        if (_activeGrabs > 0) return;
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;

        // Currently in idle pose — hold position, wait for the phase to end.
        if (_isIdling)
        {
            if (Time.time >= _idleEndTime)
            {
                _isIdling = false;
                PlayWalkAnimation();
                _nextAnimationCheck = Time.time + walkPhaseDuration;
            }
            return;
        }

        // Time-based dice roll: every walkPhaseDuration seconds, maybe switch to idle.
        if (Time.time >= _nextAnimationCheck)
        {
            _nextAnimationCheck = Time.time + walkPhaseDuration;
            if (Random.value < idleAnimationChance)
            {
                EnterIdlePhase();
                return;
            }
        }

        // Pushing into a fence: give up on this spot and pick another.
        if (Time.time >= _stuckCheckAt)
        {
            bool pushing = _agent.hasPath && _agent.desiredVelocity.sqrMagnitude > 0.04f;
            Vector3 moved = transform.position - _stuckCheckPos; moved.y = 0f;
            if (pushing && moved.sqrMagnitude < 0.0025f && _stuckCheckPos != Vector3.zero)
            {
                _agent.ResetPath();
                PickNewDestination();
            }
            _stuckCheckPos = transform.position;
            _stuckCheckAt = Time.time + stuckSeconds;
        }

        if (!_agent.pathPending && _agent.remainingDistance <= arrivalThreshold)
        {
            if (Time.time >= _idleUntil)
            {
                PickNewDestination();
                _idleUntil = Time.time + Random.Range(minIdleSeconds, maxIdleSeconds);
            }
        }
    }

    void FixedUpdate()
    {
        if (_activeGrabs > 0 || _agent == null || !_agent.enabled || _rb == null) return;

        if (!_agent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(_rb.position, out NavMeshHit reAttach, 5f, _areaMask))
            {
                _agent.Warp(reAttach.position);
                _navMeshY = reAttach.position.y;
            }
            return;
        }

        // Drive horizontal velocity from agent's desired direction.
        // Y is locked by RigidbodyConstraints.FreezePositionY, so we don't touch position directly
        // (setting rb.position teleports through colliders — that's why sheep used to phase through fences).
        Vector3 desired = _agent.desiredVelocity;
        desired.y = 0f;
        // It goes slowly until it looks where it's going, so it doesn't slide sideways.
        Vector3 ahead = flipModelForward ? -transform.forward : transform.forward;
        desired *= Mathf.Lerp(0.2f, 1f, Mathf.InverseLerp(0.3f, 0.95f, Vector3.Dot(ahead, desired.normalized)));
        _rb.linearVelocity = new Vector3(desired.x, 0f, desired.z);

        // Tell the agent where the rigidbody actually is, so pathfinding stays correct after collisions
        _agent.nextPosition = _rb.position;
    }

    void LateUpdate()
    {
        TurnToPath();
        MatchFeet();
    }

    /// <summary>Plays the walk as fast as the sheep really goes (turning takes steps too), and lets it stand when it doesn't get on.</summary>
    private void MatchFeet()
    {
        Vector3 moved = transform.position - _lastPosition;
        float turned = Mathf.Abs(Mathf.DeltaAngle(_lastYaw, transform.eulerAngles.y)) * Mathf.Deg2Rad;
        _lastPosition = transform.position;
        _lastYaw = transform.eulerAngles.y;
        moved.y = 0f;
        if (_animator == null || Time.deltaTime <= 0f || _activeGrabs > 0) return;

        float now = moved.magnitude + turned * 0.15f;
        now = moved.magnitude > 0.5f ? 0f : now / Time.deltaTime;          // a jump that long isn't walking
        _steps = Mathf.Lerp(_steps, now, 1f - Mathf.Exp(-6f * Time.deltaTime));
        if (_isIdling) return;

        _stillFor = _steps < 0.06f ? _stillFor + Time.deltaTime : 0f;
        if (!_standing && _stillFor > 0.3f)
        {
            _standing = true;
            _animator.speed = normalAnimSpeed;
            if (!string.IsNullOrEmpty(idleStateName)) _animator.CrossFadeInFixedTime(idleStateName, animationCrossfade);
        }
        else if (_standing && _steps > 0.1f) PlayWalkAnimation();
        if (!_standing) _animator.speed = Mathf.Clamp(_steps / walkClipSpeed, 0.15f, 2f) * normalAnimSpeed;
    }

    private void TurnToPath()
    {
        if (_activeGrabs > 0 || _agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;
        if (!_agent.hasPath || _agent.velocity.sqrMagnitude < 0.0025f) return;

        Vector3 dir = _agent.steeringTarget - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0025f) dir = _agent.velocity;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0025f) return;

        Vector3 forward = flipModelForward ? -dir.normalized : dir.normalized;
        Quaternion target = Quaternion.LookRotation(forward, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeedDegPerSec * Time.deltaTime);
    }

    private void OnPointerEvent(PointerEvent evt)
    {
        if (evt.Type == PointerEventType.Select)
        {
            _activeGrabs++;
            if (_activeGrabs == 1) SetGrabbed(true);
        }
        else if (evt.Type == PointerEventType.Unselect)
        {
            _activeGrabs = Mathf.Max(0, _activeGrabs - 1);
            if (_activeGrabs == 0) SetGrabbed(false);
        }
    }

    private void SetGrabbed(bool grabbed)
    {
        if (_animator != null)
            _animator.speed = grabbed ? grabAnimSpeed : normalAnimSpeed;

        if (grabbed)
        {
            StartBleatLoop();
            _isIdling = false;
            PlayWalkAnimation();
            _nextAnimationCheck = Time.time + walkPhaseDuration;

            if (_agent != null && _agent.enabled)
            {
                if (_agent.isOnNavMesh) _agent.ResetPath();
                _agent.enabled = false;
            }
            if (_rb != null)
            {
                // Clear freeze constraints so the grab system can lift the sheep on all axes
                _rb.constraints = RigidbodyConstraints.None;
                _rb.isKinematic = true;
            }
        }
        else
        {
            StopBleatLoop();

            if (_rb != null)
            {
                _rb.isKinematic = false;
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                // Restore ground-locomotion constraints after release
                _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ | RigidbodyConstraints.FreezePositionY;
            }
            if (_agent != null) _agent.enabled = true;

            // Snap the body down to the nearest NavMesh point. FreezePositionY then locks
            // the sheep at this new ground height. Sampling from a high point so we always
            // find ground even if the hand released the sheep way up in the air.
            Vector3 from = transform.position + Vector3.up * 0.5f;
            if (NavMesh.SamplePosition(from, out NavMeshHit hit, 30f, _areaMask))
            {
                if (_rb != null) _rb.position = hit.position;
                transform.position = hit.position;
                if (_agent.isActiveAndEnabled) _agent.Warp(hit.position);
            }

            _idleUntil = Time.time + Random.Range(minIdleSeconds, maxIdleSeconds);
        }
    }

    /// <summary>Once sheared, the sheep walks off to graze by the river and stays there.</summary>
    public void GoToRiver()
    {
        if (_toRiver) return;
        _toRiver = true;
        _isIdling = false;
        _idleUntil = 0f;
        if (_activeGrabs == 0 && _agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh)
        {
            PlayWalkAnimation();
            PickNewDestination();
        }
    }

    /// <summary>Send every sheep to the river (shearing is over).</summary>
    public static void SendAllToRiver()
    {
        foreach (var sheep in FindObjectsByType<SheepWanderer>(FindObjectsSortMode.None))
            sheep.GoToRiver();
    }

    /// <summary>The sheep still on their way are at the river at once. Only for under black: they jump.</summary>
    public static void PutAllAtRiver()
    {
        var pasture = RiverPasture.Instance;
        if (pasture == null) return;
        foreach (var sheep in FindObjectsByType<SheepWanderer>(FindObjectsSortMode.None))
        {
            sheep.GoToRiver();
            if (sheep._activeGrabs > 0 || sheep._agent == null || !sheep._agent.isActiveAndEnabled) continue;
            if (pasture.DistanceToWater(sheep.transform.position) < 15f) continue;       // it's there already
            if (!pasture.TryPickSpot(sheep.transform.position, sheep._areaMask, out Vector3 spot)) continue;
            if (sheep._rb != null) sheep._rb.position = spot;
            sheep.transform.position = spot;
            sheep._agent.Warp(spot);
            sheep.PickNewDestination();
        }
    }

    private void PickNewDestination()
    {
        var pasture = RiverPasture.Instance;
        if (_toRiver && pasture != null && pasture.TryPickSpot(transform.position, _areaMask, out Vector3 spot))
        {
            _agent.SetDestination(spot);
            return;
        }

        float half = wanderAreaSize * 0.5f;
        for (int i = 0; i < 24; i++)
        {
            Vector3 candidate = wanderCenter + new Vector3(
                Random.Range(-half, half), 0f, Random.Range(-half, half));

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 15f, _areaMask)
                && !SheepNoGoZone.IsBlocked(hit.position))
            {
                _agent.SetDestination(hit.position);
                return;
            }
        }
    }

    private void SnapToNavMesh()
    {
        if (_agent == null || !_agent.enabled) return;
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, _areaMask))
        {
            _agent.Warp(hit.position);
        }
    }

    private void StartBleatLoop()
    {
        if (_bleatLoop != null) return;
        if (_audioSource == null || bleatClips == null || bleatClips.Length == 0) return;
        _bleatLoop = StartCoroutine(BleatLoopWhileGrabbed());
    }

    private void StopBleatLoop()
    {
        if (_bleatLoop != null)
        {
            StopCoroutine(_bleatLoop);
            _bleatLoop = null;
        }
        if (_audioSource != null) _audioSource.Stop();
    }

    private IEnumerator BleatLoopWhileGrabbed()
    {
        while (_activeGrabs > 0)
        {
            AudioClip clip = PickRandomBleat();
            if (clip == null) yield break;
            _audioSource.PlayOneShot(clip, bleatVolume);
            float gap = Random.Range(minGapBetweenBleats, maxGapBetweenBleats);
            yield return new WaitForSeconds(clip.length + gap);
        }
        _bleatLoop = null;
    }

    private void EnterIdlePhase()
    {
        _isIdling = true;
        _idleEndTime = Time.time + Random.Range(idlePhaseMinDuration, idlePhaseMaxDuration);

        // Stop walking so the sheep stands still while the idle anim plays.
        // ResetPath drops the destination; desiredVelocity goes to zero, so FixedUpdate
        // stops feeding velocity into the Rigidbody.
        if (_agent != null && _agent.isOnNavMesh) _agent.ResetPath();

        if (_animator != null) _animator.speed = normalAnimSpeed;
        if (_standing) { _standing = false; return; }                       // it stands already
        if (_animator != null && !string.IsNullOrEmpty(idleStateName))
            _animator.CrossFadeInFixedTime(idleStateName, animationCrossfade);
    }

    private void PlayWalkAnimation()
    {
        _standing = false;
        _stillFor = 0f;
        if (_animator == null) return;
        if (string.IsNullOrEmpty(walkStateName)) return;
        _animator.CrossFadeInFixedTime(walkStateName, animationCrossfade);
    }

    private AudioClip PickRandomBleat()
    {
        if (bleatClips == null || bleatClips.Length == 0) return null;
        if (bleatClips.Length == 1) return bleatClips[0];
        int idx;
        do { idx = Random.Range(0, bleatClips.Length); } while (idx == _lastBleatIndex);
        _lastBleatIndex = idx;
        return bleatClips[idx];
    }
}
