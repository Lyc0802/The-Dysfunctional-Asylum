using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Freddy（PC 玩家）攻擊：網路版。
/// 原本的攻擊寫在 Freddy.cs 的 Update（滑鼠鎖定時按左鍵），但玩家物件上的 Freddy 元件是關閉的
/// （移動由 PlayerInfo 透過網路呼叫），所以多人時 Update 不會跑、攻擊也就沒有了。
///  - 流程：本機 Freddy 在滑鼠鎖定時按左鍵 → PlayerInfo.RPC_RequestFreddyAttack（送給主機）
///          → 主機檢查冷卻、做命中判定 → PlayerInfo.RPC_PlayFreddyAttack（所有人）→ 播攻擊動畫。
///  - 攻擊範圍、半徑、冷卻、可打到的 Layer 沿用玩家身上 Freddy 元件的設定（attackRange / attackRadius / attackCooldown / attackLayers）。
///  - 打中 VR 玩家 = 擊殺：跟 Glitch 背後擊殺同一套流程（GlitchBackstabSkill.ServerKill）：
///    被殺的人看 jumpscare → 在 VR 出生點復活，並扣除最大電量的 10%。遊戲開始（InGame）後才會殺；用監視器中的人不會被殺。
///  - 打到其他東西跟原本一樣送 "Die" 訊息。
/// 執行期自動建立，不需要放進場景。
/// </summary>
public class FreddyAttackSkill : MonoBehaviour
{
    private const string GameSceneName = "MainScene";

    private float _nextLocalAttack;
    private static readonly Dictionary<PlayerInfo, float> _serverNextAttack = new Dictionary<PlayerInfo, float>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<FreddyAttackSkill>() != null) return;

        var go = new GameObject("FreddyAttackSkill");
        DontDestroyOnLoad(go);
        go.AddComponent<FreddyAttackSkill>();
    }

    private void Update()
    {
        PlayerInfo freddy = FindLocalFreddy();
        if (freddy == null) return;

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
        if (Cursor.lockState != CursorLockMode.Locked) return; // 滑鼠沒鎖定時左鍵是點 UI，不攻擊
        if (Time.unscaledTime < _nextLocalAttack) return;

        _nextLocalAttack = Time.unscaledTime + Cooldown(freddy);
        freddy.RPC_RequestFreddyAttack();
    }

    // ================================================================ 主機端

    /// <summary>由 PlayerInfo.RPC_RequestFreddyAttack 在主機上呼叫。回傳 true = 這次攻擊成立（要播動畫）。</summary>
    public static bool ServerTryAttack(PlayerInfo attacker)
    {
        if (attacker == null || !attacker.HasStateAuthority) return false;
        if (attacker.Device != DeviceType.PC || attacker.character != PCPlayerCharacter.Freddy) return false;

        float now = Time.time;
        if (_serverNextAttack.TryGetValue(attacker, out float next) && now < next - 0.05f) return false; // 留一點網路誤差
        _serverNextAttack[attacker] = now + Cooldown(attacker);

        Freddy settings = attacker.freddy;
        float range = settings != null ? settings.attackRange : 1.5f;
        float radius = settings != null ? settings.attackRadius : 1f;
        LayerMask layers = settings != null ? settings.attackLayers : (LayerMask)~0;

        CharacterController cc = attacker.GetComponent<CharacterController>();
        Vector3 center = attacker.transform.position
                         + Vector3.up * (cc != null ? cc.height * 0.5f : 1f)
                         + attacker.transform.forward * range;

        var killed = new HashSet<PlayerInfo>();

        // 1) 範圍內的 VR 玩家：直接看距離（不依賴碰撞器有沒有設定好）
        foreach (PlayerInfo p in FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None))
        {
            if (p == null || p == attacker || p.Device != DeviceType.VR) continue;
            Vector3 body = p.transform.position + Vector3.up * 0.8f;
            if (Vector3.Distance(body, center) > radius + 0.5f) continue;
            if (GlitchBackstabSkill.ServerKill(attacker, p)) killed.Add(p);
        }

        // 2) 其他被打到的東西（碰撞器）
        foreach (Collider hit in Physics.OverlapSphere(center, radius, layers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(attacker.transform)) continue; // 不打到自己

            PlayerInfo victim = hit.GetComponentInParent<PlayerInfo>();
            if (victim != null)
            {
                if (victim != attacker && !killed.Contains(victim) && GlitchBackstabSkill.ServerKill(attacker, victim))
                    killed.Add(victim);
                continue;
            }

            hit.SendMessageUpwards("Die", SendMessageOptions.DontRequireReceiver);
        }

        foreach (PlayerInfo v in killed) Debug.Log($"Freddy 擊殺 {v.playerName}");
        return true;
    }

    private static float Cooldown(PlayerInfo p)
    {
        return p.freddy != null ? Mathf.Max(0.1f, p.freddy.attackCooldown) : 1f;
    }

    private static PlayerInfo FindLocalFreddy()
    {
        if (!SceneManager.GetSceneByName(GameSceneName).isLoaded) return null;

        NetworkManager nm = NetworkManager.Instance;
        if (nm == null || nm.LocalDeviceType != DeviceType.PC) return null;

        NetworkRunner runner = nm.Runner;
        if (runner == null || !runner.IsRunning) return null;

        if (!runner.TryGetPlayerObject(runner.LocalPlayer, out NetworkObject obj) || obj == null) return null;
        if (!obj.TryGetComponent(out PlayerInfo info)) return null;

        return info.character == PCPlayerCharacter.Freddy ? info : null;
    }
}
