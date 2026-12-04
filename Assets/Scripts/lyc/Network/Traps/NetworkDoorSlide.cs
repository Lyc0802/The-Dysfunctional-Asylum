using Fusion;
using UnityEngine;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;

/// <summary>
/// Replace Door_slide on the moving door. Add one GrabSync to each handle,
/// with its own Grabbable/interactables, all under the same NetworkObject.
/// Do not also drive the door with a NetworkTransform or another transformer.
/// </summary>
[DisallowMultipleComponent]
public class NetworkDoorSlide : NetworkBehaviour, ITransformer
{
    [Header("Door handles (children of the moving door)")]
    [SerializeField] private Transform handleA;
    [SerializeField] private Transform handleB;
    [SerializeField] private GrabSync grabSyncA;
    [SerializeField] private GrabSync grabSyncB;
    [Header("Slide (world units and units/second)")]
    [SerializeField, Min(0f)] private float maxSlideDistance = 2f;
    [SerializeField, Min(0f)] private float maxSlideSpeed = 1f;
    [Header("Return after both handles are released")]
    [SerializeField] private bool autoReturn = true;
    [SerializeField, Min(0f)] private float returnSpeed = 0.5f;
    [SerializeField, Range(5f, 60f)] private float updatesPerSecond = 20f;

    [Networked] public float SlideDistance { get; private set; }
    [Networked] public NetworkBool AutoReturn { get; private set; }
    [Networked] private Vector3 TopPosition { get; set; }
    [Networked] private Vector3 DownDirection { get; set; }

    public bool IsHandleAHeld => ready && grabSyncA.IsOccupied;
    public bool IsHandleBHeld => ready && grabSyncB.IsOccupied;

    private readonly Grabbable[] grabs = new Grabbable[2];
    private readonly GrabSync[] syncs = new GrabSync[2];
    private readonly PlayerRef[] samplePlayers = new PlayerRef[2];
    private readonly int[] sampleRequests = new int[2];
    private readonly float[] positions = new float[2];
    private readonly float[] startPositions = new float[2];
    private readonly int[] localRequests = new int[2];
    private readonly float[] nextSendTimes = new float[2];
    private bool ready;
    private bool trackingReady;
    private float startDistance;
    private DoorFloorImpact floorImpact;

    public override void Spawned()
    {
        if (!isActiveAndEnabled) return;
        floorImpact = GetComponent<DoorFloorImpact>();
        if (handleA == null || handleB == null || handleA == handleB ||
            !handleA.IsChildOf(transform) || !handleB.IsChildOf(transform))
        {
            Debug.LogError("Assign two different door handle children on NetworkDoorSlide.", this);
            enabled = false;
            return;
        }

        if (grabSyncA == null) grabSyncA = handleA.GetComponent<GrabSync>();
        if (grabSyncB == null) grabSyncB = handleB.GetComponent<GrabSync>();
        grabs[0] = handleA.GetComponent<Grabbable>();
        grabs[1] = handleB.GetComponent<Grabbable>();
        syncs[0] = grabSyncA;
        syncs[1] = grabSyncB;
        for (int i = 0; i < 2; i++)
        {
            if (grabs[i] == null || syncs[i] == null || syncs[i].Object != Object ||
                syncs[i].gameObject != grabs[i].gameObject || grabSyncA == grabSyncB)
            {
                Debug.LogError("Each handle needs its own Grabbable and GrabSync, " +
                    "assigned to that handle's interactables, sharing the door's NetworkObject.", this);
                enabled = false;
                return;
            }
        }

        // Configure existing SDK components after Awake; GrabSync requires them in the prefab.
        for (int i = 0; i < 2; i++)
        {
            grabs[i].MaxGrabPoints = 1;
            grabs[i].InjectOptionalOneGrabTransformer(this);
            grabs[i].InjectOptionalTwoGrabTransformer(this);
            Rigidbody body = grabs[i].GetComponent<Rigidbody>();
            if (body != null)
            {
                body.useGravity = false;
                body.isKinematic = true;
            }
            samplePlayers[i] = PlayerRef.None;
            sampleRequests[i] = 0;
            localRequests[i] = 0;
            nextSendTimes[i] = 0f;
        }

        if (HasStateAuthority)
        {
            TopPosition = transform.position;
            DownDirection = -transform.up.normalized;
            AutoReturn = autoReturn;
            SlideDistance = 0f;
        }
        trackingReady = false;
        ready = true;
        ApplyPose();
    }

    private void LateUpdate()
    {
        if (!ready) return;
        for (int i = 0; i < 2; i++)
        {
            if (!syncs[i].CanApplyGrab || grabs[i].GrabPoints.Count == 0)
            {
                localRequests[i] = 0;
                continue;
            }
            int request = syncs[i].CurrentRequestId;
            if (localRequests[i] == request && Time.unscaledTime < nextSendTimes[i]) continue;
            localRequests[i] = request;
            nextSendTimes[i] = Time.unscaledTime + 1f / Mathf.Clamp(updatesPerSecond, 5f, 60f);
            float position = Vector3.Dot(grabs[i].GrabPoints[0].position - TopPosition, DownDirection);
            RPC_ReportHandle(i, request, position);
        }
        ApplyPose();
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
    private void RPC_ReportHandle(int index, int request, float position, RpcInfo info = default)
    {
        if (!ready || !isActiveAndEnabled || index < 0 || index > 1 ||
            float.IsNaN(position) || float.IsInfinity(position) ||
            !syncs[index].OwnsReservation(info.Source, request)) return;

        // A new grab starts a new two-handle stroke, even if it occurs between ticks.
        if (samplePlayers[index] != info.Source || sampleRequests[index] != request)
            trackingReady = false;
        samplePlayers[index] = info.Source;
        sampleRequests[index] = request;
        positions[index] = position;
    }

    public override void FixedUpdateNetwork()
    {
        if (!ready || !isActiveAndEnabled || !HasStateAuthority) return;
        bool heldA = IsHandleAHeld;
        bool heldB = IsHandleBHeld;
        bool samplesValid = syncs[0].OwnsReservation(samplePlayers[0], sampleRequests[0]) &&
            syncs[1].OwnsReservation(samplePlayers[1], sampleRequests[1]);
        if (heldA && heldB && samplesValid)
        {
            if (!trackingReady)
            {
                startPositions[0] = positions[0];
                startPositions[1] = positions[1];
                startDistance = SlideDistance;
                trackingReady = true;
            }
            float travel = Mathf.Min(positions[0] - startPositions[0], positions[1] - startPositions[1]);
            float target = Mathf.Clamp(startDistance + travel, SlideDistance,
                Mathf.Max(SlideDistance, maxSlideDistance));
            SlideDistance = Mathf.MoveTowards(SlideDistance, target, Mathf.Max(0f, maxSlideSpeed) * Runner.DeltaTime);
        }
        else
        {
            trackingReady = false;
            if (!heldA && !heldB && AutoReturn)
                SlideDistance = Mathf.MoveTowards(SlideDistance, 0f, Mathf.Max(0f, returnSpeed) * Runner.DeltaTime);
        }
        if (floorImpact != null && floorImpact.isActiveAndEnabled)
        {
            Vector3 desired = TopPosition + DownDirection * SlideDistance;
            Vector3 resolved = floorImpact.ResolveMovement(desired, Runner.DeltaTime, out float volume);
            SlideDistance = Mathf.Clamp(Vector3.Dot(resolved - TopPosition, DownDirection), 0f, maxSlideDistance);
            if (volume > 0f) RPC_PlayImpact(volume);
        }
        ApplyPose();
        if (floorImpact != null && floorImpact.isActiveAndEnabled && floorImpact.KillTouchingEnemies())
            RPC_PlayKillSound();
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_PlayKillSound()
    {
        if (floorImpact != null) floorImpact.PlayKillSound();
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_PlayImpact(float volume)
    {
        if (floorImpact != null) floorImpact.PlayImpact(volume);
    }

    public override void Render()
    {
        if (ready && isActiveAndEnabled) ApplyPose();
    }

    private void ApplyPose() => transform.position = TopPosition + DownDirection * SlideDistance;

    // Before spawning, these configure the initial value. After spawning, call on the Host.
    public void EnableAutoReturn() => SetAutoReturn(true);
    public void DisableAutoReturn() => SetAutoReturn(false);
    public void SetAutoReturn(bool enabled)
    {
        if (!ready) autoReturn = enabled;
        else if (HasStateAuthority) AutoReturn = enabled;
    }

    private void OnDisable() => trackingReady = false;

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        ready = false;
        trackingReady = false;
    }

    // Keep the handles fixed to the door; only the replicated slide moves them.
    public void Initialize(IGrabbable grabbable) { }
    public void BeginTransform() { }
    public void UpdateTransform() { }
    public void EndTransform() { }
}
