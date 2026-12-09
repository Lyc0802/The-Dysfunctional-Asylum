using Fusion;
using Oculus.Interaction;
using UnityEngine;

/// <summary>Moves the whole bear trap through the existing VR grab reservation.</summary>
[DisallowMultipleComponent]
public class NetworkBearTrapGrab : NetworkBehaviour, ITransformer
{
    public Grabbable grabbable;
    public GrabSync grabSync;
    public GrabFreeTransformer freeTransformer;

    [Networked] public Vector3 Position { get; private set; }
    [Networked] public Quaternion Rotation { get; private set; }
    private bool ready;

    public override void Spawned()
    {
        if (grabbable == null || grabSync == null || freeTransformer == null || grabSync.Object != Object)
        {
            Debug.LogError("Bear trap requires a Grabbable, free transformer and GrabSync on the same NetworkObject.", this);
            enabled = false;
            return;
        }
        if (HasStateAuthority)
        {
            Position = transform.position;
            Rotation = transform.rotation;
        }
        ready = true;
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
            !Finite(position.x) || !Finite(position.y) || !Finite(position.z) ||
            !Finite(rotation.x) || !Finite(rotation.y) || !Finite(rotation.z) || !Finite(rotation.w) ||
            Quaternion.Dot(rotation, rotation) < .0001f) return;
        Position = position;
        Rotation = rotation.normalized;
        transform.SetPositionAndRotation(Position, Rotation);
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private void ApplyPose()
    {
        if (ready && !grabSync.CanApplyGrab) transform.SetPositionAndRotation(Position, Rotation);
    }
    public override void Render() => ApplyPose();
    public override void FixedUpdateNetwork() => ApplyPose();
    public override void Despawned(NetworkRunner runner, bool hasState) => ready = false;
}
