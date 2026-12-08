using System.Collections.Generic;
using Fusion;
using UnityEngine;

/// <summary>
/// Glitchtrap（Glitch）的能力：人類（VR 玩家）只能透過監視器看到他。
///  - 只在本機是 VR 玩家的那台電腦上作用；PC 玩家（Commander / Glitch / Freddy）看 Glitch 一切正常。
///  - VR 玩家「沒在用監視器」時：所有角色為 Glitch 的 PC 玩家模型的 Renderer 被關掉（連影子也看不到）。
///  - VR 玩家「正在用監視器」（PlayerInfo.isUsingMonitor）時：恢復顯示，所以只會出現在監視器畫面裡。
///  - 只會重新開啟自己關掉的 Renderer，不影響其他腳本原本就關掉的。
///  - 不改圖層、不動碰撞，只切換 Renderer.enabled。
///  - ForceVisible = true 時強制現形（GlitchBackstabSkill 的 jumpscare 會用到）。
/// 執行期自動建立，不需要放進場景。
/// </summary>
public class GlitchMonitorVisibility : MonoBehaviour
{
    /// <summary>強制讓 Glitch 現形（例如背後擊殺的 jumpscare 期間）。</summary>
    public static bool ForceVisible { get; set; }
    public static bool HidesGlitchFromLocalViewer()
    {
        var viewer = FindLocalVRPlayer();
        return viewer != null && !viewer.isUsingMonitor && !ForceVisible;
    }

    [Tooltip("重新搜尋玩家與模型 Renderer 的間隔（秒）")]
    [SerializeField] private float refreshInterval = 0.25f;

    private readonly List<PlayerInfo> _players = new List<PlayerInfo>();
    private readonly Dictionary<PlayerInfo, List<Renderer>> _hiddenByUs = new Dictionary<PlayerInfo, List<Renderer>>();
    private readonly List<PlayerInfo> _toRestore = new List<PlayerInfo>();
    private float _nextRefresh;
    private bool _lastViewingMonitor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<GlitchMonitorVisibility>() != null) return;

        var go = new GameObject("GlitchMonitorVisibility");
        DontDestroyOnLoad(go);
        go.AddComponent<GlitchMonitorVisibility>();
    }

    private void LateUpdate()
    {
        PlayerInfo localVR = FindLocalVRPlayer();
        if (localVR == null)
        {
            RestoreAll();
            return;
        }

        bool viewingMonitor = localVR.isUsingMonitor || ForceVisible;

        // 監視器狀態改變時立刻更新，其餘時間定期更新（模型可能晚一點才生成）
        bool force = viewingMonitor != _lastViewingMonitor;
        _lastViewingMonitor = viewingMonitor;
        if (!force && Time.unscaledTime < _nextRefresh) return;
        _nextRefresh = Time.unscaledTime + refreshInterval;

        _players.Clear();
        foreach (PlayerInfo pi in FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None))
        {
            if (pi != null && pi != localVR) _players.Add(pi);
        }

        foreach (PlayerInfo pi in _players)
        {
            bool isGlitch = pi.Object != null && pi.Object.IsValid &&
                            pi.Device == DeviceType.PC &&
                            pi.character == PCPlayerCharacter.Glitch;

            if (isGlitch && !viewingMonitor)
                Hide(pi);
            else
                Restore(pi);
        }

        // 已經消失的玩家：清掉紀錄
        _toRestore.Clear();
        foreach (PlayerInfo pi in _hiddenByUs.Keys)
        {
            if (pi == null) _toRestore.Add(pi);
        }
        foreach (PlayerInfo pi in _toRestore) _hiddenByUs.Remove(pi);
    }

    private void OnDisable()
    {
        RestoreAll();
    }

    // 本機是 VR、MainScene 中、玩家物件已生成時回傳本機 VR 玩家
    private static PlayerInfo FindLocalVRPlayer()
    {
        NetworkManager nm = NetworkManager.Instance;
        if (nm == null || nm.LocalDeviceType != DeviceType.VR) return null;

        NetworkRunner runner = nm.Runner;
        if (runner == null || !runner.IsRunning) return null;

        if (!runner.TryGetPlayerObject(runner.LocalPlayer, out NetworkObject obj) || obj == null) return null;
        return obj.TryGetComponent(out PlayerInfo info) ? info : null;
    }

    private void Hide(PlayerInfo pi)
    {
        if (!_hiddenByUs.TryGetValue(pi, out List<Renderer> hidden))
        {
            hidden = new List<Renderer>();
            _hiddenByUs[pi] = hidden;
        }

        // 每次都重新掃，模型晚生成或換裝時也會被關掉
        foreach (Renderer r in pi.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || !r.enabled) continue;
            r.enabled = false;
            hidden.Add(r);
        }
    }

    private void Restore(PlayerInfo pi)
    {
        if (!_hiddenByUs.TryGetValue(pi, out List<Renderer> hidden)) return;

        foreach (Renderer r in hidden)
        {
            if (r != null) r.enabled = true;
        }

        _hiddenByUs.Remove(pi);
    }

    private void RestoreAll()
    {
        if (_hiddenByUs.Count == 0) return;

        foreach (KeyValuePair<PlayerInfo, List<Renderer>> kv in _hiddenByUs)
        {
            foreach (Renderer r in kv.Value)
            {
                if (r != null) r.enabled = true;
            }
        }

        _hiddenByUs.Clear();
    }
}
