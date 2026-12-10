using Fusion;
using Oculus.Interaction;
using UnityEngine;

/// <summary>Reserved VR grabs drive the trap; released traps use host physics and replicated poses.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(Rigidbody))]
public class NetworkBearTrapGrab : NetworkBehaviour, ITransformer
{
    public Grabbable grabbable;
    public GrabSync grabSync;
    public GrabFreeTransformer freeTransformer;
    public Rigidbody body;
    [Min(0f)] public float maxThrowSpeed = 15f;
    [Min(0f), Tooltip("Maximum release angular speed in radians per second.")]
    public float maxThrowAngularSpeed = 20f;

    [Networked] public Vector3 Position { get; private set; }
    [Networked] public Quaternion Rotation { get; private set; }
    private bool ready;
    private bool subscribed;
    private PlayerRef releasedGrabber;
    private int releasedRequest;

    private void Awake()
    {
        if (body == null) body = GetComponent<Rigidbody>();
        SetPhysics(false); // A proxy must not fall before Fusion has assigned authority.
    }

    private void Start()
    {
        if (grabbable == null) return;
        grabbable.VelocityThrow.WhenThrown += OnThrown;
        subscribed = true;
    }

    public override void Spawned()
    {
        if (grabbable == null || grabSync == null || freeTransformer == null || body == null || grabSync.Object != Object)
        {
            Debug.LogError("Bear trap requires a Grabbable, free transformer and GrabSync on the same NetworkObject.", this);
            enabled = false;
            return;
        }
        if (HasStateAuthority)
        {
            Position = transform.position;
            Rotation = transform.rotation;
            // Fusion places the instance after Awake; initialize PhysX before enabling gravity.
            body.position = Position;
            body.rotation = Rotation;
        }
        ready = true;
        releasedGrabber = PlayerRef.None;
        releasedRequest = 0;
        SetPhysics(HasStateAuthority);
        ApplyPose();
    }

    public void Initialize(IGrabbable target) => freeTransformer.Initialize(target);
    public void BeginTransform() => freeTransformer.BeginTransform();
    public void EndTransform() => freeTransformer.EndTransform();

    public void UpdateTransform()
    {
        if (!ready || !isActiveAndEnabled || !grabSync.CanApplyGrab) return;
        freeTransformer.UpdateTransform();
        RPC_Move(grabSync.CurrentRequestId, transform.position, transform.rotation);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
    private void RPC_Move(int requestId, Vector3 position, Quaternion rotation, RpcInfo info = default)
    {
        if (!ready || !isActiveAndEnabled || !grabSync.OwnsReservation(info.Source, requestId) ||
            WasReleased(info.Source, requestId) ||
            !Finite(position.x) || !Finite(position.y) || !Finite(position.z) ||
            !Finite(rotation.x) || !Finite(rotation.y) || !Finite(rotation.z) || !Finite(rotation.w) ||
            Quaternion.Dot(rotation, rotation) < .0001f) return;
        Position = position;
        Rotation = rotation.normalized;
        SetPhysics(false);
        body.position = Position;
        body.rotation = Rotation;
        transform.SetPositionAndRotation(Position, Rotation);
    }

    private void OnThrown(Vector3 velocity, Vector3 angularVelocity)
    {
        if (!ready || !isActiveAndEnabled || !grabSync.CanApplyGrab) return;
        // The SDK raises this before GrabSync sends its release RPC, so the reservation is still valid.
        RPC_Throw(grabSync.CurrentRequestId, transform.position, transform.rotation, velocity, angularVelocity);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
    private void RPC_Throw(int requestId, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angularVelocity, RpcInfo info = default)
    {
        if (!ready || !isActiveAndEnabled || !grabSync.OwnsReservation(info.Source, requestId) ||
            WasReleased(info.Source, requestId) || !Finite(position) || !Finite(velocity) || !Finite(angularVelocity) ||
            !Finite(rotation.x) || !Finite(rotation.y) || !Finite(rotation.z) || !Finite(rotation.w) ||
            Quaternion.Dot(rotation, rotation) < .0001f) return;
        releasedGrabber = info.Source;
        releasedRequest = requestId;
        Position = position;
        Rotation = rotation.normalized;
        body.position = Position;
        body.rotation = Rotation;
        transform.SetPositionAndRotation(Position, Rotation);
        SetPhysics(true);
        body.linearVelocity = Vector3.ClampMagnitude(velocity, Mathf.Max(0, maxThrowSpeed));
        body.angularVelocity = Vector3.ClampMagnitude(angularVelocity, Mathf.Max(0, maxThrowAngularSpeed));
        body.WakeUp();
    }

    private bool WasReleased(PlayerRef player, int requestId) => player == releasedGrabber && requestId == releasedRequest;
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);

    private void SetPhysics(bool simulate)
    {
        if (body == null) return;
        if (body.isKinematic == simulate)
        {
            if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.isKinematic = !simulate;
            if (simulate) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        }
        body.useGravity = simulate;
        body.collisionDetectionMode = simulate ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.ContinuousSpeculative;
        body.interpolation = simulate ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
        body.maxAngularVelocity = Mathf.Max(.01f, maxThrowAngularSpeed);
    }

    private void ApplyPose()
    {
        if (!ready || HasStateAuthority || grabSync.CanApplyGrab) return;
        SetPhysics(false);
        body.position = Position;
        body.rotation = Rotation;
        transform.SetPositionAndRotation(Position, Rotation);
    }
    public override void Render() => ApplyPose();
    public override void FixedUpdateNetwork()
    {
        if (!ready || !isActiveAndEnabled) return;
        if (!HasStateAuthority) { ApplyPose(); return; }
        bool held = grabSync.IsOccupied && !WasReleased(grabSync.CurrentGrabber, grabSync.CurrentRequestId);
        SetPhysics(!held);
        if (!held) { Position = body.position; Rotation = body.rotation; }
    }
    private void OnDisable() => SetPhysics(false);
    private void OnDestroy()
    {
        if (subscribed && grabbable != null) grabbable.VelocityThrow.WhenThrown -= OnThrown;
    }
    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        ready = false;
        SetPhysics(false);
    }
}
