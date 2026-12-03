using Fusion;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Host/Client generator. Place this and GrabSync under the same NetworkObject.
/// GameManager owns the battery; this component owns the replicated rail offset.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public class NetworkGenerator : NetworkBehaviour
{
    [Header("Handle")]
    [SerializeField] private Transform slider;
    [SerializeField] private GeneratorLocalSlide slide;
    [SerializeField] private GrabSync grabSync;
    [SerializeField] private GameManager gameManager;

    [Header("Charging (parent-local units)")]
    [SerializeField, Min(0.01f)] private float minimumSpeed = 0.8f;
    [SerializeField, Min(0f)] private float chargePerUnit = 20f;
    [Tooltip("Maximum credited handle speed. Also bounds incoming client reports.")]
    [SerializeField, Min(0.01f)] private float maximumSpeed = 10f;
    [SerializeField, Range(5f, 60f)] private float updatesPerSecond = 20f;
    [SerializeField, Min(0f)] private float feedbackInterval = 0.2f;

    public UnityEvent onCharge = new UnityEvent();
    public UnityEvent<float> onBatteryChanged = new UnityEvent<float>();

    [Networked] public float HandleOffset { get; private set; }
    [Networked] private int ChargeSequence { get; set; }

    public float Battery => ManagerReady ? gameManager.currentBattery : 0f;
    public bool CanMoveHandle => ready && isActiveAndEnabled && grabSync != null &&
        grabSync.CanApplyGrab;

    private bool ready;
    private bool sampling;
    private int localRequest;
    private float previousOffset;
    private float totalDistance;
    private float nextSendTime;
    private float displayedBattery = float.NaN;
    private int displayedChargeSequence;
    private PlayerRef authorityGrabber;
    private int authorityRequest;
    private float receivedDistance;
    private float travelBudget;
    private float budgetTime;
    private float nextFeedbackTime;

    private bool ManagerReady => gameManager != null && gameManager.Object != null &&
        gameManager.Object.IsValid && gameManager.Runner == Runner;

    [Header("Handle movement audio (uses AudioSource.clip)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField, Min(0.001f)] private float audioMovementThreshold = 0.002f;
    [SerializeField, Min(0f)] private float audioHoldSeconds = 0.12f;
    [SerializeField, Min(0.01f)] private float audioFadeSeconds = 0.1f;

    private float audioVolume;
    private float audioOffset;
    private float audioMovingUntil;
    private bool audioSampling;
    private PlayerRef audioGrabber;
    private int audioRequest;


    private void Awake()
    {
        if (slider == null) slider = transform;
        if (slide == null) slide = slider.GetComponent<GeneratorLocalSlide>();
        if (grabSync == null) grabSync = GetComponent<GrabSync>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource != null)
        {
            audioVolume = audioSource.volume;
            audioSource.playOnAwake = false;
            audioSource.loop = true;
            StopMovementAudio();
        }
    }

    public override void Spawned()
    {
        if (grabSync == null || slide == null || grabSync.Object != Object ||
            slider.GetComponentInParent<NetworkGenerator>() != this)
        {
            Debug.LogError("Generator requires a handle with GeneratorLocalSlide beneath it, " +
                "and GrabSync sharing its NetworkObject. Assign slider, slide and grabSync.", this);
            enabled = false;
            return;
        }
        ready = true;
        sampling = false;
        authorityGrabber = PlayerRef.None;
        authorityRequest = 0;
        displayedBattery = float.NaN;
        displayedChargeSequence = ChargeSequence;
        if (gameManager == null) gameManager = GameManager.Instance;
    }

    // Legacy UnityEvent bindings remain valid; GrabSync now observes all grab points.
    public void BeginHold() { }
    public void EndHold() { }

    private float ReadOffset() => Mathf.Clamp(
        Vector3.Dot(slider.localPosition - slide.Origin, slide.Axis),
        Mathf.Min(slide.minOffset, slide.maxOffset), Mathf.Max(slide.minOffset, slide.maxOffset));

    private void LateUpdate()
    {
        if (!ready || !slide.IsInitialized)
        {
            StopMovementAudio();
            return;
        }
        UpdateMovementAudio();
        if (gameManager == null) gameManager = GameManager.Instance;

        if (!CanMoveHandle)
        {
            sampling = false;
            slider.localPosition = slide.Origin + slide.Axis * HandleOffset;
            slider.localRotation = slide.Rotation;
            return;
        }

        float offset = ReadOffset();
        if (!sampling || localRequest != grabSync.CurrentRequestId)
        {
            sampling = true;
            localRequest = grabSync.CurrentRequestId;
            previousOffset = offset;
            totalDistance = 0f;
            nextSendTime = Time.unscaledTime;
        }
        float distance = Mathf.Abs(offset - previousOffset);
        previousOffset = offset;
        float dt = Time.unscaledDeltaTime;
        if (dt > 0f && distance / dt >= minimumSpeed)
            totalDistance += Mathf.Min(distance, maximumSpeed * dt);

        if (Time.unscaledTime < nextSendTime) return;
        nextSendTime = Time.unscaledTime + 1f / Mathf.Clamp(updatesPerSecond, 5f, 60f);
        RPC_ReportMotion(localRequest, offset, totalDistance);
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
    private void RPC_ReportMotion(int requestId, float offset, float distance, RpcInfo info = default)
    {
        if (!ready || !isActiveAndEnabled || !slide.IsInitialized ||
            !grabSync.OwnsReservation(info.Source, requestId) ||
            !Finite(offset) || !Finite(distance) || distance < 0f) return;

        float now = Time.unscaledTime;
        if (authorityGrabber != info.Source || authorityRequest != requestId)
        {
            authorityGrabber = info.Source;
            authorityRequest = requestId;
            receivedDistance = 0f;
            travelBudget = 0f;
            budgetTime = now;
        }
        if (distance < receivedDistance) return;

        // A bounded budget tolerates packet batching without allowing arbitrary charging.
        travelBudget = Mathf.Min(travelBudget + Mathf.Max(0f, now - budgetTime) * maximumSpeed,
            maximumSpeed * 0.25f);
        budgetTime = now;
        float acceptedDistance = Mathf.Min(distance - receivedDistance, travelBudget);
        receivedDistance = distance;
        travelBudget -= acceptedDistance;
        HandleOffset = Mathf.Clamp(offset, Mathf.Min(slide.minOffset, slide.maxOffset),
            Mathf.Max(slide.minOffset, slide.maxOffset));

        if (gameManager == null) gameManager = GameManager.Instance;
        if (!ManagerReady || !gameManager.HasStateAuthority ||
            gameManager.State != GameState.InGame || acceptedDistance <= 0f) return;

        float before = gameManager.currentBattery;
        gameManager.AddBattery(acceptedDistance * chargePerUnit);
        if (gameManager.currentBattery > before && now >= nextFeedbackTime)
        {
            nextFeedbackTime = now + feedbackInterval;
            ChargeSequence++;
        }
    }

    public override void Render()
    {
        if (!ready || !isActiveAndEnabled) return;
        if (gameManager == null) gameManager = GameManager.Instance;
        if (ManagerReady && displayedBattery != Battery)
        {
            displayedBattery = Battery;
            onBatteryChanged?.Invoke(displayedBattery);
        }
        if (displayedChargeSequence != ChargeSequence)
        {
            displayedChargeSequence = ChargeSequence;
            onCharge?.Invoke();
        }
    }

    private void UpdateMovementAudio()
    {
        if (audioSource == null || audioSource.clip == null) return;

        // Local hands respond immediately; other peers use the already replicated
        // offset. No audio RPC or battery/charging event is needed.
        float offset = CanMoveHandle ? ReadOffset() : HandleOffset;
        bool held = grabSync.isActiveAndEnabled && grabSync.IsOccupied;
        if (!held)
        {
            audioSampling = false;
            audioMovingUntil = 0f;
        }
        else if (!audioSampling || audioGrabber != grabSync.CurrentGrabber ||
            audioRequest != grabSync.CurrentRequestId)
        {
            // Establish a baseline on spawn/regrab, without sounding a position snap.
            audioSampling = true;
            audioGrabber = grabSync.CurrentGrabber;
            audioRequest = grabSync.CurrentRequestId;
            audioOffset = offset;
            audioMovingUntil = 0f;
        }
        else if (Mathf.Abs(offset - audioOffset) >= Mathf.Max(0.001f, audioMovementThreshold))
        {
            audioOffset = offset;
            // Bridge gaps between replicated samples; also lets slow movement
            // accumulate past the jitter threshold independently of charging speed.
            float hold = Mathf.Max(audioHoldSeconds, 2f / Mathf.Clamp(updatesPerSecond, 5f, 60f));
            audioMovingUntil = Time.unscaledTime + hold;
        }

        bool moving = held && Time.unscaledTime < audioMovingUntil;
        if (moving && !audioSource.isPlaying) audioSource.Play();
        audioSource.volume = Mathf.MoveTowards(audioSource.volume, moving ? audioVolume : 0f,
            audioVolume * Time.unscaledDeltaTime / Mathf.Max(0.01f, audioFadeSeconds));
        if (!moving && audioSource.volume <= 0f && audioSource.isPlaying) audioSource.Stop();
    }

    private void StopMovementAudio()
    {
        audioSampling = false;
        audioMovingUntil = 0f;
        if (audioSource == null) return;
        audioSource.Stop();
        audioSource.volume = 0f;
    }

    private void OnDisable()
    {
        sampling = false;
        StopMovementAudio();
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        ready = false;
        sampling = false;
        StopMovementAudio();
    }
}
