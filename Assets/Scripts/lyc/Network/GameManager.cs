
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState
{
    Lobby,
    InGame,
    GameOver
}

public enum WinningTeam
{
    None,
    PC,
    VR
}

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Game Settings")]
    [SerializeField] private float maxBattery = 100f;

    [Header("Spawn Points")]
    [SerializeField] private Transform pcSpawnPoint;
    [SerializeField] private Transform vrSpawnPoint;
    [SerializeField] private Vector3 lobbySpawnPoint = new Vector3(0, 1, 0);

    [Header("Spawn Offsets")]
    [SerializeField] private Vector3 pcSpawnOffset = new Vector3(2, 0, 0);
    [SerializeField] private Vector3 vrSpawnOffset = new Vector3(2, 0, 0);
    [SerializeField] private float lobbySpawnSpacing = 2f;

    [Networked, OnChangedRender(nameof(OnGameStateChanged))]
    public GameState State { get; set; }

    [Networked] public float currentBattery { get; set; }
    [Networked] public float InGameTime { get; set; }
    [SerializeField] private float VRWinningTime = 600f;

    [Networked] public WinningTeam LastWinning { get; set; }
    [Networked] public NetworkBool EnemyRosterReady { get; set; }
    [Networked] public PlayerRef EnemyRosterOwner { get; set; }
    [Networked] private Asylum.Enemies.EnemyRosterData EnemyRoster { get; set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public override void Spawned()
    {
        if (!HasStateAuthority) { ApplyEnemyRoster(); return; }

        State = GameState.Lobby;
        currentBattery = maxBattery;
        InGameTime = 0f;
        LastWinning = WinningTeam.None;
        EnemyRosterOwner = PlayerRef.None;
        if (Asylum.Enemies.EnemySpawnSession.HasSelection)
        {
            EnemyRoster = Asylum.Enemies.EnemySpawnSession.ToNetworkData();
            EnemyRosterReady = true;
        }
    }

    // The first VR player's pre-game menu controls this match, including when a PC hosts it.
    public bool ConfigureEnemyRoster(Asylum.Enemies.EnemyRosterData data, PlayerRef owner)
    {
        if (!HasStateAuthority || EnemyRosterOwner != PlayerRef.None && EnemyRosterOwner != owner) return false;
        EnemyRosterOwner = owner;
        Asylum.Enemies.EnemySpawnSession.ApplyNetworkData(data);
        EnemyRoster = Asylum.Enemies.EnemySpawnSession.ToNetworkData();
        EnemyRosterReady = true;
        return true;
    }
    private void ApplyEnemyRoster()
    {
        if (EnemyRosterReady) Asylum.Enemies.EnemySpawnSession.ApplyNetworkData(EnemyRoster);
    }
    public override void Render() => ApplyEnemyRoster();

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || State != GameState.InGame) return;

        InGameTime += Runner.DeltaTime;
        if (InGameTime >= VRWinningTime)
        {
            EndGame(WinningTeam.VR);
        }
    }

    public void StartGame()
    {
        if (!HasStateAuthority || State != GameState.Lobby) return;

        ResetBearTrapsForRound();
        currentBattery = maxBattery;
        InGameTime = 0f;
        State = GameState.InGame;

        int pcIndex = 0;
        int vrIndex = 0;

        foreach (PlayerRef playerRef in Runner.ActivePlayers)
        {
            if (!Runner.TryGetPlayerObject(playerRef, out NetworkObject obj)) continue;
            if (!obj.TryGetComponent(out PlayerInfo player)) continue;

            Transform spawnPoint;
            Vector3 offset;

            switch (player.Device)
            {
                case DeviceType.PC:
                    spawnPoint = pcSpawnPoint;
                    offset = pcSpawnOffset * pcIndex++;
                    break;

                case DeviceType.VR:
                    spawnPoint = vrSpawnPoint;
                    offset = vrSpawnOffset * vrIndex++;
                    break;

                default:
                    continue;
            }

            if (spawnPoint == null) continue;

            Vector3 position = spawnPoint.TransformPoint(offset);
            player.Teleport(position, spawnPoint.rotation);
        }
    }

    private void ResetBearTrapsForRound()
    {
        foreach (var trap in FindObjectsByType<NetworkBearTrapTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (trap.Object != null && trap.Object.IsValid && trap.Runner == Runner && trap.HasStateAuthority)
                trap.ResetForRound();
        foreach (var trap in FindObjectsByType<bear_trap_trigger>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (trap.gameObject.scene.GetPhysicsScene() != gameObject.scene.GetPhysicsScene()) continue;
            var network = trap.GetComponentInParent<NetworkObject>();
            if (network != null && network.IsValid && network.Runner != Runner) continue;
            trap.ResetForRound();
        }
    }

    public void EndGame(WinningTeam winner)
    {
        if (!HasStateAuthority || State != GameState.InGame) return;

        LastWinning = winner;
        State = GameState.GameOver;

        int index = 0;

        foreach (PlayerRef playerRef in Runner.ActivePlayers)
        {
            if (!Runner.TryGetPlayerObject(playerRef, out NetworkObject obj)) continue;
            if (!obj.TryGetComponent(out PlayerInfo player)) continue;

            Vector3 position = lobbySpawnPoint + Vector3.right * lobbySpawnSpacing * index++;
            player.Teleport(position, Quaternion.identity);
        }

        State = GameState.Lobby;
    }

    

    public float MaxBattery => maxBattery;

    public bool CanKillPlayerFromTrap(PlayerInfo player)
    {
        if (Object == null || !Object.IsValid || !HasStateAuthority || player == null ||
            player.Object == null || !player.Object.IsValid || !player.HasStateAuthority || player.Runner != Runner || player.EnemyCaptured) return false;
        return player.Device == DeviceType.VR ? vrSpawnPoint != null : player.Device == DeviceType.PC && pcSpawnPoint != null;
    }

    public bool TryKillPlayerFromTrap(PlayerInfo player)
    {
        if (!CanKillPlayerFromTrap(player)) return false;
        var spawn = player.Device == DeviceType.VR ? vrSpawnPoint : pcSpawnPoint;
        player.SetEnemyCaptured(true);
        try
        {
            player.RPC_NotifyTrapDeath();
            player.Teleport(spawn.position, spawn.rotation);
        }
        finally { if (player != null && player.Object != null && player.Object.IsValid) player.SetEnemyCaptured(false); }
        return true;
    }

    // 人類（VR）被擊殺後在 VR 出生點復活（GlitchBackstabSkill 使用）
    public void RespawnVR(PlayerInfo player)
    {
        if (!HasStateAuthority || player == null || vrSpawnPoint == null) return;

        player.Teleport(vrSpawnPoint.position, vrSpawnPoint.rotation);
        player.SetEnemyCaptured(false);
    }

    public void SetBattery(float value)
    {
        if (!HasStateAuthority) return;

        bool hadPower = currentBattery > 0f;
        currentBattery = Mathf.Clamp(value, 0f, maxBattery);
        if (hadPower && currentBattery <= 0f) RPC_PlayPowerDown();
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_PlayPowerDown() => Asylum.Enemies.GameEventAudio.PlayPowerDown();

    public void AddBattery(float amount)
    {
        if (!HasStateAuthority) return;

        SetBattery(currentBattery + amount);
        currentBattery = Mathf.Clamp(currentBattery, 0f, maxBattery);
    }

    private void OnGameStateChanged()
    {
        Debug.Log($"Game State: {State}");
    }
}
