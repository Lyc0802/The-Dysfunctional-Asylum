using System.Collections.Generic;
using Asylum.Enemies;
using Fusion;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public class VentFire : MonoBehaviour
{
    public const float BurnSeconds = 3;
    public const float DefaultCooldownSeconds = 10;
    [Tooltip("Pipe interior volumes. Colliders are disabled; their shapes define the final damage area.")]
    [SerializeField] private BoxCollider[] regions;
    [SerializeField] private ParticleSystem[] flames;
    public UnityEvent onStarted = new UnityEvent();
    public UnityEvent onFinished = new UnityEvent();
    public bool IsFiring => firing;
    public float CooldownSeconds => Mathf.Max(0, cooldownSettings != null ? cooldownSettings.ventFireCooldownSeconds : DefaultCooldownSeconds);
    public float RemainingCooldownSeconds
    {
        get
        {
            var network = GetComponent<NetworkVentFire>();
            if (network != null && network.Object != null && network.Object.IsValid) return network.RemainingCooldownSeconds;
            return firing ? 0 : Mathf.Max(0, cooldownUntil - Time.time);
        }
    }
    public bool IsCoolingDown => RemainingCooldownSeconds > 0;
    private bool firing, standalone;
    private float deadline, cooldownUntil;
    private TrapControlPanel cooldownSettings;
    private readonly List<EnemyDeathRespawn> enemies = new List<EnemyDeathRespawn>();
    private readonly List<PlayerInfo> players = new List<PlayerInfo>();
    private readonly List<EnemyTarget> localPlayers = new List<EnemyTarget>();

    public void Configure(BoxCollider[] volumes, ParticleSystem[] effects) { regions = volumes; flames = effects; }
    public void SetCooldownSettings(TrapControlPanel settings) => cooldownSettings = settings;
    private void Awake() => StopEffects();
    private void OnDisable() => CancelBurst();
    [ContextMenu("Fire Burst (Play Mode)")]
    public void Fire()
    {
        var network = GetComponent<NetworkVentFire>();
        if (network != null && network.Object != null && network.Object.IsValid) { network.Fire(); return; }
        TryFire();
    }
    public bool TryFire()
    {
        var network = GetComponent<NetworkVentFire>();
        if (network != null && network.Object != null && network.Object.IsValid) return network.TryFire();
        if (!Application.isPlaying || !isActiveAndEnabled || firing || IsCoolingDown) return false;
        standalone = true; deadline = Time.time + BurnSeconds;
        cooldownUntil = deadline + CooldownSeconds;
        BeginEffects(0);
        return true;
    }
    public void Open() => Fire();
    public void SetOpen(bool value) { if (value) Fire(); }
    private void Update()
    {
        if (standalone && firing && Time.time >= deadline) FinishBurst(true);
    }
    internal void BeginNetworkBurst(float elapsed)
    {
        standalone = false;
        if (isActiveAndEnabled) BeginEffects(elapsed);
    }
    private void BeginEffects(float elapsed)
    {
        firing = true;
        if (flames != null) foreach (var effect in flames)
        {
            if (effect == null || !effect.gameObject.activeInHierarchy) continue;
            effect.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var box = effect.GetComponent<BoxCollider>();
            if (box != null)
            {
                var shape = effect.shape; shape.position = box.center; shape.scale = box.size;
            }
            if (elapsed > 0) effect.Simulate(Mathf.Min(elapsed, BurnSeconds), false, true, false);
            if (elapsed < BurnSeconds) effect.Play(false);
        }
        onStarted.Invoke();
    }
    internal void FinishBurst(bool includeNetworkPlayers)
    {
        if (!firing) return;
        firing = false; standalone = false;
        StopEffects();
        ResolveDamage(includeNetworkPlayers);
        onFinished.Invoke();
    }
    internal void CancelBurst() { firing = false; standalone = false; StopEffects(); }
    private void StopEffects()
    {
        if (flames != null) foreach (var effect in flames)
            if (effect != null) effect.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
    public bool Contains(Vector3 position)
    {
        if (regions == null) return false;
        foreach (var box in regions)
        {
            if (box == null || !box.gameObject.activeInHierarchy) continue;
            Vector3 point = box.transform.InverseTransformPoint(position) - box.center;
            Vector3 half = box.size * .5f;
            float verticalTolerance = .03f / Mathf.Max(.0001f, Mathf.Abs(box.transform.lossyScale.y));
            if (Mathf.Abs(point.x) <= half.x && Mathf.Abs(point.z) <= half.z && Mathf.Abs(point.y) <= half.y + verticalTolerance) return true;
        }
        return false;
    }
    private bool SameWorld(Component other) => other.gameObject.scene.GetPhysicsScene() == gameObject.scene.GetPhysicsScene();
    private void ResolveDamage(bool includeNetworkPlayers)
    {
        // Snapshot every victim before events/respawns can move any of the other victims.
        enemies.Clear(); players.Clear(); localPlayers.Clear();
        foreach (var brain in FindObjectsByType<EnemyPatrolBrain>(FindObjectsSortMode.None))
        {
            if (!brain.CanRespawn || !SameWorld(brain) || brain.GetComponentInParent<PlayerInfo>() != null) continue;
            var network = brain.GetComponentInParent<NetworkObject>();
            if (network != null && network.IsValid && !network.HasStateAuthority) continue;
            var agent = brain.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (Contains(brain.transform.position - Vector3.up * agent.baseOffset)) enemies.Add(brain.GetComponent<EnemyDeathRespawn>());
        }
        if (includeNetworkPlayers) foreach (var player in FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None))
        {
            if (player.Object == null || !player.Object.IsValid || !player.HasStateAuthority || player.EnemyCaptured || !SameWorld(player)) continue;
            var target = player.GetComponent<EnemyTarget>();
            if (Contains(target != null ? target.NavigationPosition : player.transform.position)) players.Add(player);
        }
        foreach (var target in EnemyTarget.Active)
        {
            if (target == null || !target.CanBeCaptured || !SameWorld(target) || target.GetComponentInParent<EnemyPatrolBrain>() != null) continue;
            var player = target.GetComponentInParent<PlayerInfo>();
            if (player != null && player.Object != null && player.Object.IsValid) continue;
            if (Contains(target.NavigationPosition)) localPlayers.Add(target);
        }
        foreach (var enemy in enemies) if (enemy != null) enemy.DieAndRespawn();
        var manager = GameManager.Instance;
        foreach (var player in players)
        {
            if (player == null || manager == null) continue;
            if (player.Device == DeviceType.PC) EnemyDeathRespawn.ForPlayer(player)?.DieAndRespawn();
            else manager.TryKillPlayerFromTrap(player);
        }
        foreach (var target in localPlayers)
        {
            if (target == null || !target.CanBeCaptured) continue;
            target.Capture();
            if (target != null) target.RespawnLocal();
        }
    }
    private void OnDrawGizmosSelected()
    {
        if (regions == null) return;
        Gizmos.color = new Color(1, .35f, .05f, .8f);
        foreach (var region in regions)
            if (region != null) { Gizmos.matrix = region.transform.localToWorldMatrix; Gizmos.DrawWireCube(region.center, region.size); }
    }
}
