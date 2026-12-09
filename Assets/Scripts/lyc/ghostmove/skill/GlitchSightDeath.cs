using System.Collections.Generic;
using Fusion;
using UnityEngine;

/// <summary>
/// Glitch（PC 玩家）被 VR 玩家「用監視器」看到，累計滿 deathSeconds 秒就死亡。
///  - 只在主機上判斷（GameManager 的 State Authority），結果透過既有的陷阱死亡流程處理：
///    GameManager.TryKillPlayerFromTrap → 傳送回 PC 出生點。
///  - 「看到」的條件：
///     1. 有 VR 玩家正在用監視器（MonitorManager.currentUser，且 isUsingMonitor），該監視器沒有損壞；
///     2. 監視器畫面 = 該台監視器的位置，方向 = VR 玩家的頭部方向（MonitorManager.Render 也是這樣轉監視器）；
///     3. Glitch 在視角範圍（viewAngle）和距離（maxDistance）內，而且中間沒有牆擋住（身體或頭任一點看得到就算）。
///  - 「總共」的意思：不需要連續，被看到的時間會累加；死亡後歸零，遊戲不在進行中（大廳 / 結束）也歸零。
///  - 死亡值（0～1）寫到 PlayerInfo.sightDeathPercent（網路同步），Glitch 玩家畫面上由 GlitchDeathEyeHUD 用 DeathEye 眼睛顯示。
/// 執行期自動建立，不需要放進場景。
/// </summary>
public class GlitchSightDeath : MonoBehaviour
{
    [Tooltip("被監視器看到累計多少秒會死亡")]
    [SerializeField] private float deathSeconds = 5f;
    [Tooltip("監視器畫面的視角（度，整個畫面的寬度）")]
    [SerializeField] private float viewAngle = 100f;
    [Tooltip("監視器看得到的最遠距離（公尺）")]
    [SerializeField] private float maxDistance = 40f;
    [Tooltip("擋住視線的圖層")]
    [SerializeField] private LayerMask obstructionMask = ~0;

    private readonly Dictionary<PlayerInfo, float> _seenSeconds = new Dictionary<PlayerInfo, float>();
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
            foreach (PlayerInfo p in players) Publish(p, 0f);
            return;
        }

        bool viewing = TryGetMonitorView(out Vector3 eye, out Vector3 forward, out PlayerInfo viewer);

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
            if (viewing && !p.EnemyCaptured && IsSeen(eye, forward, p, viewer))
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

    // 目前的監視器畫面：位置 = 監視器，方向 = 正在用的 VR 玩家的頭
    private static bool TryGetMonitorView(out Vector3 eye, out Vector3 forward, out PlayerInfo viewer)
    {
        eye = forward = Vector3.zero;
        viewer = null;

        MonitorManager mm = MonitorManager.Instance;
        if (mm == null || mm.Object == null || !mm.Object.IsValid || mm.monitors == null) return false;

        viewer = mm.currentUser;
        if (viewer == null || viewer.Object == null || !viewer.Object.IsValid || !viewer.isUsingMonitor) return false;

        int index = mm.currentMonitor;
        if (index < 0 || index >= mm.monitors.Length || mm.monitors[index] == null) return false;
        if (mm.IsMonitorBroken(index)) return false; // 壞掉的監視器看不到

        eye = mm.monitors[index].transform.position;
        forward = viewer.GetHeadRotation() * Vector3.forward;
        return true;
    }

    private bool IsSeen(Vector3 eye, Vector3 forward, PlayerInfo glitch, PlayerInfo viewer)
    {
        CharacterController cc = glitch.GetComponent<CharacterController>();
        float height = cc != null ? cc.height : 2f;
        Vector3 basePos = glitch.transform.position + (cc != null ? cc.center - Vector3.up * height * 0.5f : Vector3.zero);

        // 身體中間、頭部附近兩個點，任一點看得到就算被看到
        return CanSee(eye, forward, basePos + Vector3.up * height * 0.5f, glitch, viewer) ||
               CanSee(eye, forward, basePos + Vector3.up * height * 0.9f, glitch, viewer);
    }

    private bool CanSee(Vector3 eye, Vector3 forward, Vector3 target, PlayerInfo glitch, PlayerInfo viewer)
    {
        Vector3 delta = target - eye;
        float dist = delta.magnitude;
        if (dist > maxDistance || dist < 0.01f) return false;
        if (Vector3.Angle(forward, delta) > viewAngle * 0.5f) return false;

        // 視線上第一個擋住的東西（略過 Glitch 自己、看的人自己、觸發器）
        int n = Physics.RaycastNonAlloc(eye, delta / dist, _hits, dist, obstructionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Transform t = _hits[i].transform;
            if (t == null) continue;
            if (t.IsChildOf(glitch.transform)) continue;
            if (viewer != null && (t.IsChildOf(viewer.transform) ||
                (viewer.vrRig != null && t.IsChildOf(viewer.vrRig.transform)))) continue;
            return false; // 被牆或其他東西擋住
        }
        return true;
    }
}
