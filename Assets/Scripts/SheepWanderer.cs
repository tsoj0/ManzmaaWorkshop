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

    [Header("Facing")]
    [SerializeField] private bool flipModelForward = true;
    [SerializeField] private float turnSpeedDegPerSec = 720f;

    [Header("Physics")]
    [SerializeField] private float bodyMass = 30f;
    [SerializeField] private float bodyDrag = 3f;

    [Header("Grab Integration")]
    [SerializeField] private Grabbable _grabbable;
    [SerializeField] private float grabAnimSpeed = 2f;
    [SerializeField] private float normalAnimSpeed = 1f;

    private NavMeshAgent _agent;
    private Animator _animator;
    private Rigidbody _rb;
    private float _idleUntil;
    private int _activeGrabs;
    private float _navMeshY;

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
        }
        if (_animator != null) _animator.applyRootMotion = false;
        if (_rb != null)
        {
            _rb.isKinematic = false;
            _rb.useGravity = false;
            _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ | RigidbodyConstraints.FreezePositionY;
            _rb.interpolation = RigidbodyInterpolation.None;
            _rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            _rb.drag = bodyDrag;
            _rb.angularDrag = 8f;
            _rb.mass = bodyMass;
        }
        if (_animator != null) _animator.cullingMode = AnimatorCullingMode.CullCompletely;
        if (_grabbable == null) _grabbable = GetComponent<Grabbable>();
        if (_grabbable != null) _grabbable.WhenPointerEventRaised += OnPointerEvent;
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
        _idleUntil = Time.time + Random.Range(0f, maxIdleSeconds);
    }

    void Update()
    {
        if (_activeGrabs > 0) return;
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;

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
            if (NavMesh.SamplePosition(_rb.position, out NavMeshHit reAttach, 5f, NavMesh.AllAreas))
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
        _rb.velocity = new Vector3(desired.x, 0f, desired.z);

        // Tell the agent where the rigidbody actually is, so pathfinding stays correct after collisions
        _agent.nextPosition = _rb.position;
    }

    void LateUpdate()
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
            if (_rb != null)
            {
                _rb.isKinematic = false;
                _rb.velocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                // Restore ground-locomotion constraints after release
                _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ | RigidbodyConstraints.FreezePositionY;
            }
            if (_agent != null) _agent.enabled = true;

            // Snap the body down to the nearest NavMesh point. FreezePositionY then locks
            // the sheep at this new ground height. Sampling from a high point so we always
            // find ground even if the hand released the sheep way up in the air.
            Vector3 from = transform.position + Vector3.up * 0.5f;
            if (NavMesh.SamplePosition(from, out NavMeshHit hit, 30f, NavMesh.AllAreas))
            {
                if (_rb != null) _rb.position = hit.position;
                transform.position = hit.position;
                if (_agent.isActiveAndEnabled) _agent.Warp(hit.position);
            }

            _idleUntil = Time.time + Random.Range(minIdleSeconds, maxIdleSeconds);
        }
    }

    private void PickNewDestination()
    {
        float half = wanderAreaSize * 0.5f;
        for (int i = 0; i < 24; i++)
        {
            Vector3 candidate = wanderCenter + new Vector3(
                Random.Range(-half, half), 0f, Random.Range(-half, half));

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 15f, NavMesh.AllAreas))
            {
                _agent.SetDestination(hit.position);
                return;
            }
        }
    }

    private void SnapToNavMesh()
    {
        if (_agent == null || !_agent.enabled) return;
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
        {
            _agent.Warp(hit.position);
        }
    }
}
