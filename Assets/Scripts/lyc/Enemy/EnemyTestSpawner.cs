using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.AI;

namespace Asylum.Enemies
{
    [Serializable]
    public class EnemyTestSettings
    {
        [Header("Movement")]
        [Min(.01f)] public float walkSpeed = 3;
        [Min(.01f)] public float ventSpeed = 3;
        [Min(0)] public float ventWeight = 1;
        [Header("Difficulty")]
        [Range(0, 20)] public int aiLevel = 1;
        [Tooltip("保留參數，目前 AI 尚未使用 aggression。")]
        public float aggression;
        [Min(.05f)] public float minimumWait = .25f;
        [Min(1)] public float maximumSpeedMultiplier = 2;
        [Header("Vision")]
        [Min(.1f)] public float sightDistance = 45;
        [Range(1, 360)] public float fieldOfView = 140;
        public LayerMask obstructionMask = 1;
        [Min(.05f)] public float visionInterval = .15f;
        [Min(.1f)] public float captureDistance = 1;
        [Header("Search")]
        [Min(0)] public float minimumSearchSeconds = 3;
        [Min(0)] public float maximumSearchSeconds = 5;
        [Range(0, 180)] public float searchTurnAngle = 60;
        [Min(0)] public float searchTurnSpeed = 90;
        [Header("Navigation")]
        [Min(.05f)] public float arrivalTolerance = .3f;
        [Min(.1f)] public float stuckSeconds = 5;
        [Min(.1f)] public float retrySeconds = 1;
        public bool disableOnDeparture = true;

        public void Apply(EnemyPatrolBrain brain)
        {
            brain.walkSpeed = Mathf.Max(.01f, walkSpeed);
            brain.ventSpeed = Mathf.Max(.01f, ventSpeed);
            brain.ventWeight = Mathf.Max(0, ventWeight);
            brain.aiLevel = Mathf.Clamp(aiLevel, 0, 20);
            brain.aggression = aggression;
            brain.minimumWait = Mathf.Max(.05f, minimumWait);
            brain.maximumSpeedMultiplier = Mathf.Max(1, maximumSpeedMultiplier);
            brain.sightDistance = Mathf.Max(.1f, sightDistance);
            brain.fieldOfView = Mathf.Clamp(fieldOfView, 1, 360);
            brain.obstructionMask = obstructionMask;
            brain.visionInterval = Mathf.Max(.05f, visionInterval);
            brain.captureDistance = Mathf.Max(.1f, captureDistance);
            brain.minimumSearchSeconds = Mathf.Max(0, minimumSearchSeconds);
            brain.maximumSearchSeconds = Mathf.Max(brain.minimumSearchSeconds, maximumSearchSeconds);
            brain.searchTurnAngle = Mathf.Clamp(searchTurnAngle, 0, 180);
            brain.searchTurnSpeed = Mathf.Max(0, searchTurnSpeed);
            brain.arrivalTolerance = Mathf.Max(.05f, arrivalTolerance);
            brain.stuckSeconds = Mathf.Max(.1f, stuckSeconds);
            brain.retrySeconds = Mathf.Max(.1f, retrySeconds);
            brain.disableOnDeparture = disableOnDeparture;
        }
    }

    [Serializable]
    public class EnemyTestSpawnGroup
    {
        public PCPlayerCharacter character;
        public bool enabled = true;
        [Tooltip("以 AI Prefab 選擇敵人種類；使用有 EnemyPatrolBrain 的自主 AI，勿使用玩家操控版。")]
        public EnemyPatrolBrain enemyPrefab;
        [Min(0)] public int count = 1;
        [Tooltip("指定這組敵人的出生點（1～9）。留空時使用路網的第 1 點。")]
        public EnemyPatrolPoint spawnPoint;
        [Tooltip("開啟時套用下方 Settings；關閉時沿用 Prefab 的 AI 參數。")]
        public bool overrideSettings = true;
        public EnemyTestSettings settings = new EnemyTestSettings();
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("Asylum/Temporary Enemy Test Spawner")]
    public class EnemyTestSpawner : MonoBehaviour
    {
        public EnemyPatrolNetwork network;
        public bool spawnOnPlay = true;
        [Tooltip("有 MainMenu-VR 設定時，套用該次遊戲的敵人種類、數量及 AI Level；其他參數沿用下方設定。")]
        public bool useMenuSettings = true;
        [Tooltip("每組可選不同的敵人 Prefab、數量、出生點與參數。修改後重新 Play，或使用元件選單的 Respawn Test Enemies。")]
        public List<EnemyTestSpawnGroup> groups = new List<EnemyTestSpawnGroup>();
        private readonly List<EnemyPatrolBrain> spawned = new List<EnemyPatrolBrain>();
        private GameObject generatedRoot;
        private bool started;
        private bool localInitialized, networkMode, networkSpawned;
        private NetworkRunner sessionRunner;
        private GameManager sceneGame;
        public IReadOnlyList<EnemyPatrolBrain> SpawnedEnemies => spawned;

        private GameManager SceneGame
        {
            get
            {
                if (sceneGame != null) return sceneGame;
                foreach (var game in FindObjectsByType<GameManager>(FindObjectsSortMode.None))
                    if (game.gameObject.scene == gameObject.scene) { sceneGame = game; break; }
                return sceneGame;
            }
        }
        private NetworkRunner ResolveRunner()
        {
            var game = SceneGame;
            if (game != null && game.Object != null && game.Object.IsValid) return game.Runner;
            var mapped = NetworkRunner.GetRunnerForGameObject(gameObject);
            if (mapped != null && mapped.IsRunning) return mapped;
            foreach (var runner in FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None))
                if (runner.IsRunning && runner.Config.PeerMode == NetworkProjectConfig.PeerModes.Single) return runner;
            return null;
        }
        public static EnemyTestSpawner FindFor(NetworkRunner runner)
        {
            foreach (var spawner in FindObjectsByType<EnemyTestSpawner>(FindObjectsSortMode.None))
                if (spawner.ResolveRunner() == runner) return spawner;
            return null;
        }

        private void Start()
        {
            started = true;
            Update();
        }

        private void Update()
        {
            if (!started) return;
            var runner = ResolveRunner();
            // Network scene startup can precede GameManager.Spawned. Never create local duplicates during that gap.
            if (runner != null || NetworkManager.Instance != null || networkMode)
            {
                if (!networkMode) { ClearTestEnemies(); networkMode = true; }
                sessionRunner = runner;
                var game = SceneGame;
                if (runner == null || !runner.IsRunning || !runner.IsServer || game == null ||
                    game.Object == null || !game.Object.IsValid || !game.HasStateAuthority) return;
                if (game.State == GameState.InGame)
                {
                    if (spawnOnPlay && !networkSpawned) RespawnTestEnemies();
                }
                else if (networkSpawned) ClearTestEnemies();
                return;
            }
            if (!localInitialized) { localInitialized = true; if (spawnOnPlay) RespawnTestEnemies(); }
        }

        private void OnEnable() => EnemySpawnSession.Changed += OnMenuSettingsChanged;
        private void OnMenuSettingsChanged()
        {
            if (started && spawnOnPlay && useMenuSettings) RespawnTestEnemies();
        }

        [ContextMenu("Respawn Test Enemies (Play Mode)")]
        public void RespawnTestEnemies()
        {
            if (!Application.isPlaying || !isActiveAndEnabled) return;
            sessionRunner = ResolveRunner();
            if (sessionRunner != null || networkMode || NetworkManager.Instance != null)
            {
                networkMode = true;
                var game = SceneGame;
                if (sessionRunner == null || !sessionRunner.IsRunning || !sessionRunner.IsServer || game == null ||
                    game.Object == null || !game.Object.IsValid || !game.HasStateAuthority || game.State != GameState.InGame) return;
            }
            if (network == null || network.points == null || network.points.Length == 0)
            {
                Debug.LogError("Test spawner needs a patrol network.", this);
                return;
            }
            ClearTestEnemies();
            networkSpawned = networkMode;
            if (!networkMode)
            {
                generatedRoot = new GameObject("Spawned Test Enemies");
                generatedRoot.transform.SetParent(transform, false);
                generatedRoot.SetActive(false);
            }
            bool fromMenu = useMenuSettings && EnemySpawnSession.HasSelection;
            if (groups != null) for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
            {
                var group = groups[groupIndex];
                if (group == null) continue;
                EnemySpawnSelection selection = default;
                if (fromMenu && !EnemySpawnSession.TryGet(group.character, out selection)) continue;
                int count = fromMenu ? selection.count : group.enabled ? group.count : 0;
                if (count <= 0) continue;
                var point = group.spawnPoint != null ? group.spawnPoint : network.points[0];
                if (group.enemyPrefab == null || point == null || point.IsVent || point.IsTerminal ||
                    Array.IndexOf(network.points, point) < 0)
                {
                    Debug.LogError("Test enemy group " + (groupIndex + 1) + " needs an AI prefab and a spawn point (1-9) from this network.", this);
                    continue;
                }
                var prefabAgent = group.enemyPrefab.GetComponent<NavMeshAgent>();
                var filter = new NavMeshQueryFilter { agentTypeID = prefabAgent.agentTypeID, areaMask = prefabAgent.areaMask };
                if (!NavMesh.SamplePosition(point.transform.position, out var hit, .75f, filter) ||
                    EnemyRoomVolume.FindRoom(hit.position) != point.id)
                {
                    Debug.LogError("Test enemy group " + (groupIndex + 1) + " spawn point is not on its room's NavMesh.", this);
                    continue;
                }
                for (int i = 0; i < count; i++)
                {
                    if (networkMode)
                    {
                        var prefab = group.enemyPrefab.GetComponent<NetworkObject>();
                        if (prefab == null || group.enemyPrefab.GetComponent<NetworkEnemy>() == null)
                        { Debug.LogError("AI prefab needs NetworkObject and NetworkEnemy: " + group.enemyPrefab.name, this); break; }
                        int groupId = groupIndex;
                        int level = fromMenu ? selection.aiLevel : group.overrideSettings && group.settings != null ? group.settings.aiLevel : group.enemyPrefab.aiLevel;
                        sessionRunner.Spawn(prefab, hit.position, point.transform.rotation, PlayerRef.None, (r, obj) =>
                        {
                            obj.GetComponent<NetworkEnemy>().Initialize(this, groupId, point, level);
                            ConfigureNetworkInstance(obj.GetComponent<EnemyPatrolBrain>(), groupId, point.id, level);
                        });
                        continue;
                    }
                    var brain = Instantiate(group.enemyPrefab, hit.position, point.transform.rotation, generatedRoot.transform);
                    brain.name = group.enemyPrefab.name + " [Group " + (groupIndex + 1) + " - " + (i + 1) + "]";
                    brain.points = network.points;
                    brain.spawnPoint = point;
                    if (group.overrideSettings && group.settings != null) group.settings.Apply(brain);
                    if (fromMenu) brain.aiLevel = selection.aiLevel;
                    brain.gameObject.SetActive(true);
                    brain.enabled = true;
                    brain.GetComponent<NavMeshAgent>().enabled = true;
                    spawned.Add(brain);
                }
            }
            if (generatedRoot != null) generatedRoot.SetActive(true);
        }

        internal bool ConfigureNetworkInstance(EnemyPatrolBrain brain, int groupIndex, int spawnId, int level)
        {
            if (brain == null || network == null || network.points == null || groups == null || groupIndex < 0 || groupIndex >= groups.Count) return false;
            var group = groups[groupIndex];
            EnemyPatrolPoint point = null;
            foreach (var candidate in network.points) if (candidate != null && candidate.id == spawnId) { point = candidate; break; }
            if (group == null || point == null) return false;
            brain.points = network.points; brain.spawnPoint = point;
            if (group.overrideSettings && group.settings != null) group.settings.Apply(brain);
            brain.aiLevel = Mathf.Clamp(level, 0, 20);
            return true;
        }
        internal void RegisterNetworkEnemy(EnemyPatrolBrain brain) { if (!spawned.Contains(brain)) spawned.Add(brain); }
        internal void UnregisterNetworkEnemy(EnemyPatrolBrain brain) => spawned.Remove(brain);

        [ContextMenu("Clear Test Enemies (Play Mode)")]
        public void ClearTestEnemies()
        {
            if (!Application.isPlaying) return;
            foreach (var brain in spawned.ToArray())
            {
                if (brain == null || brain.NetworkView == null || !brain.NetworkView.IsNetworked || !brain.NetworkView.HasStateAuthority) continue;
                var view = brain.NetworkView;
                if (view.Runner != null && view.Runner.IsRunning) view.Runner.Despawn(view.Object);
            }
            networkSpawned = false;
            if (generatedRoot != null)
            {
                generatedRoot.SetActive(false);
                Destroy(generatedRoot);
                generatedRoot = null;
            }
            spawned.Clear();
        }

        private void OnDisable()
        {
            EnemySpawnSession.Changed -= OnMenuSettingsChanged;
            ClearTestEnemies();
        }
    }
}
