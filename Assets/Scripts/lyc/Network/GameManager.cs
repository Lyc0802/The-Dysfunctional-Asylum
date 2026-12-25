
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;


public enum GameState
{
    Lobby = 0,
    InGame = 1,
    GameOver = 2,
    Preparation = 3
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
    [SerializeField, Min(0f)] private float preparationDuration = 60f;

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
    [Networked] private TickTimer PreparationTimer { get; set; }
    public float PreparationTimeRemaining => Object != null && Object.IsValid && State == GameState.Preparation
        ? Mathf.Max(0f, PreparationTimer.RemainingTime(Runner) ?? 0f)
        : 0f;
    [SerializeField] private float VRWinningTime = 600f;
    public float WinningTime => VRWinningTime; // 小地圖的遊戲時鐘（12AM→6AM）用
    [SerializeField] private TMP_Text winningText;
    private WinningTeam displayedWinner;
    private bool winningTextInitialized;
    private WinningTextEffect winningMarquee;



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
        PreparationTimer = TickTimer.None;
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
    public override void Render()
    {
        ApplyEnemyRoster();
        if (winningText == null || (winningTextInitialized && displayedWinner == LastWinning)) return;
        winningTextInitialized = true;
        displayedWinner = LastWinning;
        if (winningMarquee == null) winningMarquee = winningText.GetComponent<WinningTextEffect>();
        if (winningMarquee != null) winningMarquee.SetWinningTeam(LastWinning);
        else winningText.text = LastWinning == WinningTeam.None ? "Hotel? Trivago!" :
            (LastWinning == WinningTeam.PC ? "MONSTERS WIN!" : "GUARDS WIN!");
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority) return;

        if (State == GameState.Preparation)
        {
            if (PreparationTimer.Expired(Runner)) BeginMatch();
            return;
        }

        if (State != GameState.InGame) return;

        InGameTime += Runner.DeltaTime;
        if (InGameTime >= VRWinningTime)
        {
            EndGame(WinningTeam.VR);
        }
    }

    public void StartGame()
    {
        if (Object == null || !Object.IsValid) return;
        if (HasStateAuthority) StartRound();
        else RPC_RequestStartGame();
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority, HostMode = RpcHostMode.SourceIsHostPlayer)]
    private void RPC_RequestStartGame(RpcInfo info = default)
    {
        if (info.Source == PlayerRef.None || !Runner.TryGetPlayerObject(info.Source, out var player) ||
            player == null || !player.IsValid || player.InputAuthority != info.Source ||
            player.GetComponent<PlayerInfo>() == null) return;
        StartRound();
    }

    private void StartRound()
    {
        if (!HasStateAuthority || State != GameState.Lobby) return;

        ResetBearTrapsForRound();
        currentBattery = maxBattery;
        InGameTime = 0f;
        // Preserve the last completed round's result until the next round ends.
        State = GameState.Preparation;
        PreparationTimer = TickTimer.CreateFromSeconds(Runner, Mathf.Max(0f, preparationDuration));
        TeleportTeamToSpawn(DeviceType.VR);

        if (preparationDuration <= 0f) BeginMatch();
    }

    private void BeginMatch()
    {
        if (!HasStateAuthority || State != GameState.Preparation) return;

        PreparationTimer = TickTimer.None;
        InGameTime = 0f;
        State = GameState.InGame;
        // VR keeps the position reached during preparation; only PC leaves the lobby now.
        TeleportTeamToSpawn(DeviceType.PC);
    }

    private void TeleportTeamToSpawn(DeviceType team)
    {
        Transform spawnPoint = team == DeviceType.VR ? vrSpawnPoint : pcSpawnPoint;
        Vector3 spawnOffset = team == DeviceType.VR ? vrSpawnOffset : pcSpawnOffset;
        if (spawnPoint == null) return;
        int index = 0;

        foreach (PlayerRef playerRef in Runner.ActivePlayers)
        {
            if (!Runner.TryGetPlayerObject(playerRef, out NetworkObject obj)) continue;
            if (!obj.TryGetComponent(out PlayerInfo player)) continue;
            if (player.Device != team) continue;

            Vector3 position = spawnPoint.TransformPoint(spawnOffset * index++);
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
