using System.Collections.Generic;
using Fusion;
using UnityEngine;

/// <summary>
/// Glitch（PC 玩家，以及 AI Glitch）被 VR 玩家「用監視器」看到，累計滿 deathSeconds 秒就死亡。
///  - AI Glitch（有 GlitchEnemyVisibility 的敵人）同樣判定，死亡走 EnemyDeathRespawn（死亡後重生）。
///  - 只在主機上判斷（GameManager 的 State Authority），結果透過既有的陷阱死亡流程處理：
///    GameManager.TryKillPlayerFromTrap → 傳送回 PC 出生點。
///  - 「看到」的條件：
///     1. 有 VR 玩家正在用監視器（MonitorManager.currentUser，且 isUsingMonitor），該監視器沒有損壞；
///     2. 監視器畫面 = VR 玩家「實際的鏡頭」：用 VR 玩家每個 tick 送上來的頭部位置和方向（用監視器時 VR Rig 會被移到監視器那裡），
///        所以判定範圍會跟著鏡頭一起移動、轉動；
///     3. 只要畫面上看得到就算：Glitch 在鏡頭的水平 / 垂直視角內，而且腳、身體、頭任一點沒有被牆擋住。
///  - 「總共」的意思：不需要連續，被看到的時間會累加；死亡後歸零，遊戲不在進行中（大廳 / 結束）也歸零。
///  - 死亡值（0～1）寫到 PlayerInfo.sightDeathPercent（網路同步），Glitch 玩家畫面上由 GlitchDeathEyeHUD 用 DeathEye 眼睛顯示。
/// 執行期自動建立，不需要放進場景。
/// </summary>
public class GlitchSightDeath : MonoBehaviour
{
    [Tooltip("被監視器看到累計多少秒會死亡")]
    [SerializeField] private float deathSeconds = 5f;
    [Tooltip("鏡頭的水平視角（度，整個畫面的寬度）")]
    [SerializeField] private float horizontalFov = 110f;
    [Tooltip("鏡頭的垂直視角（度，整個畫面的高度）")]
    [SerializeField] private float verticalFov = 100f;
    [Tooltip("看得到的最遠距離（公尺）")]
    [SerializeField] private float maxDistance = 100f;
    [Tooltip("擋住視線的圖層")]
    [SerializeField] private LayerMask obstructionMask = ~0;

    private readonly Dictionary<PlayerInfo, float> _seenSeconds = new Dictionary<PlayerInfo, float>();
    private readonly Dictionary<Asylum.Enemies.GlitchEnemyVisibility, float> _aiSeen = new Dictionary<Asylum.Enemies.GlitchEnemyVisibility, float>(); // AI Glitch
    private readonly List<Asylum.Enemies.GlitchEnemyVisibility> _aiDead = new List<Asylum.Enemies.GlitchEnemyVisibility>();
    private readonly List<PlayerInfo> _dead = new List<PlayerInfo>();
    private readonly RaycastHit[] _hits = new RaycastHit[16];

    /// <summary>主機上，這個 Glitch 目前累計被看到幾秒（給之後做提示 UI 用）。</summary>
    public static float SeenSeconds(PlayerInfo glitch)
    {
        return _instance != null && glitch != null && _instance._seenSeconds.TryGetValue(glitch, out float s) ? s : 0f;
    }

    private static GlitchSightDeath _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<GlitchSightDeath>() != null) return;

        var go = new GameObject("GlitchSightDeath");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<GlitchSightDeath>();
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Object == null || !gm.Object.IsValid || !gm.HasStateAuthority) return; // 只有主機判斷

        PlayerInfo[] players = FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None);

        if (gm.State != GameState.InGame)
        {
            _seenSeconds.Clear();
            _aiSeen.Clear();
            foreach (PlayerInfo p in players) Publish(p, 0f);
            return;
        }

        bool viewing = TryGetMonitorView(gm.Runner, out Vector3 eye, out Quaternion view, out PlayerInfo viewer, out Transform monitor);

        float dt = Time.deltaTime;
        foreach (PlayerInfo p in players)
        {
            if (p == null || p.Object == null || !p.Object.IsValid) continue;
            if (p.Device != DeviceType.PC || p.character != PCPlayerCharacter.Glitch)
            {
                _seenSeconds.Remove(p);
                Publish(p, 0f); // 換成別的角色就歸零
                continue;
            }

            _seenSeconds.TryGetValue(p, out float s);
            if (viewing && !p.EnemyCaptured && IsSeen(eye, view, p, viewer, monitor))
            {
                s += dt;
                if (s >= deathSeconds && gm.TryKillPlayerFromTrap(p))
                {
                    s = 0f;
                    Debug.Log($"Glitch {p.playerName} 被監視器看到 {deathSeconds:0} 秒，死亡");
                }
            }
            _seenSeconds[p] = s;
            Publish(p, s / Mathf.Max(0.01f, deathSeconds));
        }

        // AI Glitch：同樣的判定，累計滿 deathSeconds 秒就死亡並重生（EnemyDeathRespawn）
        foreach (var ai in FindObjectsByType<Asylum.Enemies.GlitchEnemyVisibility>(FindObjectsSortMode.None))
        {
            if (ai == null || !ai.isActiveAndEnabled) continue;
            var brain = ai.GetComponent<Asylum.Enemies.EnemyPatrolBrain>();
            if (brain == null || !brain.isActiveAndEnabled) { _aiSeen.Remove(ai); continue; }

            _aiSeen.TryGetValue(ai, out float s);
            if (viewing && IsSeenAI(eye, view, ai.transform, viewer, monitor))
            {
                s += dt;
                if (s >= deathSeconds)
                {
                    if (!ai.TryGetComponent(out Asylum.Enemies.EnemyDeathRespawn life))
                        life = ai.gameObject.AddComponent<Asylum.Enemies.EnemyDeathRespawn>();
                    if (life.DieAndRespawn())
                    {
                        s = 0f;
                        Debug.Log($"AI Glitch {ai.name} 被監視器看到 {deathSeconds:0} 秒，死亡");
                    }
                    else s = deathSeconds; // 現在不能死（例如正在處理別的事），下一幀再試
                }
            }
            _aiSeen[ai] = s;
        }
        _aiDead.Clear();
        foreach (var ai in _aiSeen.Keys) if (ai == null) _aiDead.Add(ai);
        foreach (var ai in _aiDead) _aiSeen.Remove(ai);

        // 離開的玩家
        _dead.Clear();
        foreach (PlayerInfo p in _seenSeconds.Keys) if (p == null) _dead.Add(p);
        foreach (PlayerInfo p in _dead) _seenSeconds.Remove(p);
    }

    // 寫進 PlayerInfo（網路同步），Glitch 玩家那台的 GlitchDeathEyeHUD 會顯示
    private static void Publish(PlayerInfo p, float percent)
    {
        if (p == null || p.Object == null || !p.Object.IsValid || !p.HasStateAuthority) return;
        percent = Mathf.Clamp01(percent);
        if (!Mathf.Approximately(p.sightDeathPercent, percent)) p.sightDeathPercent = percent;
    }

    // 目前的監視器畫面 = 正在用監視器的 VR 玩家實際的鏡頭（頭部位置和方向）
    private static bool TryGetMonitorView(NetworkRunner runner, out Vector3 eye, out Quaternion view, out PlayerInfo viewer, out Transform monitor)
    {
        eye = Vector3.zero;
        view = Quaternion.identity;
        viewer = null;
        monitor = null;

        MonitorManager mm = MonitorManager.Instance;
        if (mm == null || mm.Object == null || !mm.Object.IsValid || mm.monitors == null) return false;

        viewer = mm.currentUser;
        if (viewer == null || viewer.Object == null || !viewer.Object.IsValid || !viewer.isUsingMonitor) return false;

        int index = mm.currentMonitor;
        if (index < 0 || index >= mm.monitors.Length || mm.monitors[index] == null) return false;
        if (mm.IsMonitorBroken(index)) return false; // 壞掉的監視器看不到

        monitor = mm.monitors[index].transform;

        // VR 玩家每個 tick 都會送頭部位置 / 方向（用監視器時 PlayerInfo 不會把它存進網路變數，所以直接讀輸入）
        if (runner != null && runner.TryGetInputForPlayer(viewer.Object.InputAuthority, out PlayerInputData input) &&
            IsValidRotation(input.headRotation))
        {
            eye = input.headPosition;
            view = input.headRotation;
            if (eye == Vector3.zero) eye = monitor.position;
        }
        else
        {
            // 拿不到輸入時退回：監視器位置 + 監視器方向
            eye = monitor.position;
            view = monitor.rotation;
        }
        return true;
    }

    private static bool IsValidRotation(Quaternion q)
    {
        float m = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
        return m > 0.5f && !float.IsNaN(m);
    }

    private bool IsSeen(Vector3 eye, Quaternion view, PlayerInfo glitch, PlayerInfo viewer, Transform monitor)
    {
        CharacterController cc = glitch.GetComponent<CharacterController>();
        float height = cc != null ? cc.height : 2f;
        Vector3 basePos = glitch.transform.position + (cc != null ? cc.center - Vector3.up * height * 0.5f : Vector3.zero);

        // 腳、身體、頭任一點看得到就算
        return CanSee(eye, view, basePos + Vector3.up * height * 0.15f, glitch.transform, viewer, monitor) ||
               CanSee(eye, view, basePos + Vector3.up * height * 0.5f, glitch.transform, viewer, monitor) ||
               CanSee(eye, view, basePos + Vector3.up * height * 0.9f, glitch.transform, viewer, monitor);
    }

    // AI Glitch：腳底 = NavMeshAgent 位置減掉 baseOffset，高度用 agent.height
    private bool IsSeenAI(Vector3 eye, Quaternion view, Transform ai, PlayerInfo viewer, Transform monitor)
    {
        var agent = ai.GetComponent<UnityEngine.AI.NavMeshAgent>();
        float height = agent != null ? Mathf.Max(0.5f, agent.height) : 2f;
        Vector3 basePos = ai.position - Vector3.up * (agent != null ? agent.baseOffset : 0f);

        return CanSee(eye, view, basePos + Vector3.up * height * 0.15f, ai, viewer, monitor) ||
               CanSee(eye, view, basePos + Vector3.up * height * 0.5f, ai, viewer, monitor) ||
               CanSee(eye, view, basePos + Vector3.up * height * 0.9f, ai, viewer, monitor);
    }

    private bool CanSee(Vector3 eye, Quaternion view, Vector3 target, Transform glitch, PlayerInfo viewer, Transform monitor)
    {
        Vector3 delta = target - eye;
        float dist = delta.magnitude;
        if (dist > maxDistance || dist < 0.01f) return false;

        // 在鏡頭畫面裡（水平、垂直視角分開算，跟畫面的長方形一樣）
        Vector3 local = Quaternion.Inverse(view) * delta;
        if (local.z <= 0f) return false;
        float h = Mathf.Atan2(Mathf.Abs(local.x), local.z) * Mathf.Rad2Deg;
        float v = Mathf.Atan2(Mathf.Abs(local.y), local.z) * Mathf.Rad2Deg;
        if (h > horizontalFov * 0.5f || v > verticalFov * 0.5f) return false;

        // 視線上有沒有東西擋住（略過 Glitch 自己、看的人自己、監視器本身、觸發器）
        int n = Physics.RaycastNonAlloc(eye, delta / dist, _hits, dist, obstructionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Transform t = _hits[i].transform;
            if (t == null) continue;
            if (t.IsChildOf(glitch)) continue;
            if (monitor != null && t.IsChildOf(monitor)) continue;
            if (viewer != null && (t.IsChildOf(viewer.transform) ||
                (viewer.vrRig != null && t.IsChildOf(viewer.vrRig.transform)))) continue;
            return false; // 被牆或其他東西擋住
        }
        return true;
    }
}
