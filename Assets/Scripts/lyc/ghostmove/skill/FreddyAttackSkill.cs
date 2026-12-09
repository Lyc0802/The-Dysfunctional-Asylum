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
///  - 命中判定（扇形）：目標跟 Freddy 的「水平距離」在 attackRange + attackRadius 以內、在 Freddy 面向的 ±hitHalfAngle 度內，
///    而且中間沒有牆擋住才算打中。高度不影響（VR 玩家坐著、Freddy 比較高也打得到），背後和隔牆打不到。
///    冷卻、可打到的 Layer 沿用玩家身上 Freddy 元件的設定（attackCooldown / attackLayers）。
///  - 打中 VR 玩家 = 擊殺：跟 Glitch 背後擊殺同一套流程（GlitchBackstabSkill.ServerKill）：
///    被殺的人看 jumpscare → 在 VR 出生點復活，並扣除最大電量的 10%。遊戲開始（InGame）後才會殺；用監視器中的人不會被殺。
///  - 打到其他東西跟原本一樣送 "Die" 訊息。
/// 執行期自動建立，不需要放進場景。
/// </summary>
public class FreddyAttackSkill : MonoBehaviour
{
    private const string GameSceneName = "MainScene";

    /// <summary>攻擊扇形的半角（度）：面向左右各幾度內算打中</summary>
    public const float HitHalfAngle = 50f;

    private float _nextLocalAttack;
    private static readonly RaycastHit[] _losHits = new RaycastHit[16];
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
        float reach = settings != null ? settings.attackRange + settings.attackRadius : 2.5f;
        LayerMask layers = settings != null ? settings.attackLayers : (LayerMask)~0;

        CharacterController cc = attacker.GetComponent<CharacterController>();
        float height = cc != null ? cc.height : 2f;
        Vector3 origin = attacker.transform.position + Vector3.up * (height * 0.5f);
        Vector3 forward = attacker.transform.forward;
        forward.y = 0f;
        forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;

        var killed = new HashSet<PlayerInfo>();

        // 1) VR 玩家：扇形 + 沒被擋住（不依賴 VR 玩家碰撞器有沒有設定好）
        foreach (PlayerInfo p in FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None))
        {
            if (p == null || p == attacker || p.Object == null || !p.Object.IsValid || p.Device != DeviceType.VR) continue;
            Vector3 body = p.transform.position + Vector3.up * 0.8f;
            if (!InFan(origin, forward, body, reach)) continue;
            if (!HasLineOfSight(origin, body, attacker, p)) continue;
            if (GlitchBackstabSkill.ServerKill(attacker, p)) killed.Add(p);
        }

        // 2) 其他東西（碰撞器）：同一個扇形
        foreach (Collider hit in Physics.OverlapSphere(origin, reach + 0.5f, layers, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(attacker.transform)) continue; // 不打到自己

            PlayerInfo victim = hit.GetComponentInParent<PlayerInfo>();
            if (victim != null) continue; // 玩家在上面處理過了（PC 怪物隊友不會被打）

            Vector3 point = hit.bounds.ClosestPoint(origin); // 用 bounds，非凸 MeshCollider 也能用
            if (!InFan(origin, forward, point, reach)) continue;
            if (!HasLineOfSight(origin, point, attacker, null, hit)) continue;

            hit.SendMessageUpwards("Die", SendMessageOptions.DontRequireReceiver);
        }

        foreach (PlayerInfo v in killed) Debug.Log($"Freddy 擊殺 {v.playerName}");
        return true;
    }

    // 水平距離在 reach 內，而且在面向的 ±HitHalfAngle 度內（太近的直接算中）
    private static bool InFan(Vector3 origin, Vector3 forward, Vector3 target, float reach)
    {
        Vector3 flat = target - origin;
        flat.y = 0f;
        float dist = flat.magnitude;
        if (dist > reach) return false;
        if (dist < 0.4f) return true;
        return Vector3.Angle(forward, flat) <= HitHalfAngle;
    }

    // 中間有沒有牆（略過攻擊者、目標自己和觸發器）
    private static bool HasLineOfSight(Vector3 from, Vector3 to, PlayerInfo attacker, PlayerInfo target, Collider targetCollider = null)
    {
        Vector3 d = to - from;
        float dist = d.magnitude;
        if (dist < 0.05f) return true;

        int n = Physics.RaycastNonAlloc(from, d / dist, _losHits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = _losHits[i].collider;
            if (c == null || c == targetCollider) continue;
            if (targetCollider != null && SameObject(c, targetCollider)) continue;
            Transform t = c.transform;
            if (t.IsChildOf(attacker.transform)) continue;
            if (target != null && (t.IsChildOf(target.transform) ||
                (target.vrRig != null && t.IsChildOf(target.vrRig.transform)))) continue;
            if (c.GetComponentInParent<PlayerInfo>() != null) continue; // 其他玩家不算牆
            return false;
        }
        return true;
    }

    // 兩個碰撞器是不是同一個東西（同一個 NetworkObject，或同一個 Rigidbody）
    private static bool SameObject(Collider a, Collider b)
    {
        NetworkObject na = a.GetComponentInParent<NetworkObject>();
        if (na != null && na == b.GetComponentInParent<NetworkObject>()) return true;
        return a.attachedRigidbody != null && a.attachedRigidbody == b.attachedRigidbody;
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
