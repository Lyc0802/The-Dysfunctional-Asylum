using System.Collections;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Glitchtrap（Glitch）技能：背後擊殺。
///  - Glitch（PC 玩家）在人類（VR 玩家）背後 backAngle 範圍內、maxDistance 公尺內時，畫面下方出現提示，按 E 發動。
///  - 流程：Glitch 端按 E → PlayerInfo.RPC_RequestBackstab（送給主機）→ 主機重新檢查條件
///          → 人類的 PlayerInfo.RPC_PlayBackstab（所有人）→ 人類那台播放 jumpscare
///          → 主機等 jumpscare 播完後 GameManager.EndGame(WinningTeam.PC)（人類死亡 = PC 隊獲勝）。
///  - Jumpscare（只在被殺的 VR 玩家畫面）：
///     1. 強制把視角「慢慢」轉向背後的 Glitch（越轉越快），
///     2. Glitch 強制現形（平常只能在監視器看到），並貼到臉前，
///     3. 畫面抖動一下後結束。
///  - 人類在用監視器時不能被背後擊殺（身體不在原位）。
/// 執行期自動建立，不需要放進場景。
/// </summary>
[DefaultExecutionOrder(2000)] // 在 VRCameraSeatFollower(1000) 之後
public class GlitchBackstabSkill : MonoBehaviour
{
    private const string GameSceneName = "MainScene";

    [Header("Trigger")]
    [SerializeField] private Key skillKey = Key.E;
    [Tooltip("人類背後的判定角度（總角度），例如 120 = 身後左右各 60°")]
    [SerializeField] private float backAngle = 120f;
    [Tooltip("最遠距離（公尺）")]
    [SerializeField] private float maxDistance = 3f;
    [Tooltip("發動後的冷卻（秒）")]
    [SerializeField] private float cooldown = 10f;
    [Tooltip("主機驗證時額外放寬的距離 / 角度，避免網路延遲造成誤判")]
    [SerializeField] private float serverDistanceTolerance = 1f;
    [SerializeField] private float serverAngleTolerance = 15f;

    [Header("Jumpscare")]
    [Tooltip("把頭轉到背後所花的時間（秒）")]
    [SerializeField] private float turnDuration = 2.2f;
    [Tooltip("轉完後 Glitch 貼臉停留的時間（秒）")]
    [SerializeField] private float holdDuration = 1.2f;
    [Tooltip("Glitch 貼臉時離頭的距離（公尺）")]
    [SerializeField] private float faceDistance = 0.6f;
    [SerializeField] private float shakeDegrees = 2.5f;
    [Tooltip("jumpscare 播完後結束遊戲（PC 隊獲勝）")]
    [SerializeField] private bool endGameOnKill = true;

    public static GlitchBackstabSkill Instance { get; private set; }

    private float _cooldownEnd;
    private bool _serverKillInProgress;
    private float _nextScan;
    private PlayerInfo _target;

    private Canvas _canvas;
    private Text _hint;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<GlitchBackstabSkill>() != null) return;

        var go = new GameObject("GlitchBackstabSkill");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<GlitchBackstabSkill>();
    }

    private void Awake()
    {
        if (Instance == null) Instance = this;
    }

    // ================================================================ Glitch 端（發動）

    private void Update()
    {
        PlayerInfo glitch = FindLocalGlitch();
        if (glitch == null)
        {
            SetHint(null);
            _target = null;
            return;
        }

        if (Time.unscaledTime >= _nextScan)
        {
            _nextScan = Time.unscaledTime + 0.1f;
            _target = FindBackstabTarget(glitch, maxDistance, backAngle);
        }

        float remain = _cooldownEnd - Time.unscaledTime;
        if (_target == null)
        {
            SetHint(null);
            return;
        }

        if (remain > 0f)
        {
            SetHint($"<color=#888888>Backstab ready in {Mathf.CeilToInt(remain)}s</color>");
            return;
        }

        SetHint($"<color=#ff3030>[{skillKey}] Backstab</color>");

        Keyboard kb = Keyboard.current;
        if (kb != null && kb[skillKey].wasPressedThisFrame)
        {
            _cooldownEnd = Time.unscaledTime + cooldown;
            glitch.RPC_RequestBackstab(_target);
        }
    }

    private static PlayerInfo FindLocalGlitch()
    {
        if (!SceneManager.GetSceneByName(GameSceneName).isLoaded) return null;

        NetworkManager nm = NetworkManager.Instance;
        if (nm == null || nm.LocalDeviceType != DeviceType.PC) return null;

        NetworkRunner runner = nm.Runner;
        if (runner == null || !runner.IsRunning) return null;

        if (!runner.TryGetPlayerObject(runner.LocalPlayer, out NetworkObject obj) || obj == null) return null;
        if (!obj.TryGetComponent(out PlayerInfo info)) return null;
        return info.character == PCPlayerCharacter.Glitch ? info : null;
    }

    private static PlayerInfo FindBackstabTarget(PlayerInfo glitch, float distance, float angle)
    {
        PlayerInfo best = null;
        float bestDist = float.MaxValue;

        foreach (PlayerInfo pi in FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None))
        {
            if (pi == null || pi == glitch || pi.Object == null || !pi.Object.IsValid) continue;
            if (pi.Device != DeviceType.VR || pi.isUsingMonitor) continue;
            if (!IsBehind(glitch.transform.position, pi, distance, angle, out float d)) continue;

            if (d < bestDist)
            {
                bestDist = d;
                best = pi;
            }
        }

        return best;
    }

    // killerPos 是否在 victim 背後 angle 範圍、distance 公尺內（只看水平面）
    private static bool IsBehind(Vector3 killerPos, PlayerInfo victim, float distance, float angle, out float dist)
    {
        Vector3 forward = victim.GetHeadRotation() * Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f)
        {
            forward = victim.transform.forward;
            forward.y = 0f;
        }

        Vector3 toKiller = killerPos - victim.transform.position;
        toKiller.y = 0f;
        dist = toKiller.magnitude;
        if (dist > distance || dist < 0.01f) return false;

        // 與人類面向的夾角 >= 180 - angle/2 即為背後
        return Vector3.Angle(forward, toKiller) >= 180f - angle * 0.5f;
    }

    // ================================================================ 主機端（驗證 + 結束遊戲）

    /// <summary>由 PlayerInfo.RPC_RequestBackstab 在主機上呼叫。</summary>
    public static void ServerHandleRequest(PlayerInfo killer, PlayerInfo victim)
    {
        GlitchBackstabSkill self = Instance;
        if (self == null || killer == null || victim == null) return;
        if (!killer.HasStateAuthority || self._serverKillInProgress) return;

        if (killer.Device != DeviceType.PC || killer.character != PCPlayerCharacter.Glitch) return;
        if (victim.Device != DeviceType.VR || victim.isUsingMonitor) return;

        if (!IsBehind(killer.transform.position, victim,
                self.maxDistance + self.serverDistanceTolerance,
                self.backAngle + self.serverAngleTolerance * 2f, out _))
            return;

        self._serverKillInProgress = true;
        victim.RPC_PlayBackstab(killer);
        self.StartCoroutine(self.ServerFinishKill());
    }

    private IEnumerator ServerFinishKill()
    {
        yield return new WaitForSeconds(turnDuration + holdDuration + 0.2f);

        if (endGameOnKill && GameManager.Instance != null)
            GameManager.Instance.EndGame(WinningTeam.PC);

        _serverKillInProgress = false;
    }

    // ================================================================ 所有人（播放）

    /// <summary>由 PlayerInfo.RPC_PlayBackstab 在每台電腦上呼叫；只有被殺的 VR 玩家那台會播 jumpscare。</summary>
    public static void OnBackstab(PlayerInfo victim, PlayerInfo killer)
    {
        GlitchBackstabSkill self = Instance;
        if (self == null || victim == null || killer == null) return;
        if (!victim.HasInputAuthority || victim.vrRig == null) return;

        self.StartCoroutine(self.Jumpscare(victim, killer));
    }

    private IEnumerator Jumpscare(PlayerInfo victim, PlayerInfo killer)
    {
        GameObject rig = victim.vrRig;
        RigAnchor anchor = rig.GetComponent<RigAnchor>();
        Transform head = anchor != null && anchor.headAnchor != null ? anchor.headAnchor : Camera.main.transform;

        VRCameraSeatFollower follower = rig.GetComponent<VRCameraSeatFollower>();
        bool followerWasEnabled = follower != null && follower.enabled;
        if (follower != null) follower.enabled = false; // 不讓座位跟隨把視角拉回去

        GlitchMonitorVisibility.ForceVisible = true;    // 平常只有監視器看得到，現在強制現形

        // 1. 慢慢把頭轉到背後（ease-in：一開始很慢，最後猛地轉過去）
        Vector3 fwd = head.forward;
        fwd.y = 0f;
        Vector3 toKiller = killer.transform.position - head.position;
        toKiller.y = 0f;
        float total = Vector3.SignedAngle(fwd, toKiller, Vector3.up);
        float applied = 0f;

        for (float t = 0f; t < turnDuration; t += Time.deltaTime)
        {
            if (rig == null || killer == null) break;

            float p = Mathf.Clamp01(t / turnDuration);
            float target = total * p * p * p;
            rig.transform.RotateAround(head.position, Vector3.up, target - applied);
            applied = target;
            yield return null;
        }

        if (rig != null)
        {
            rig.transform.RotateAround(head.position, Vector3.up, total - applied);
        }

        // 2. Glitch 貼到臉前 + 畫面抖動
        Transform model = FindModelRoot(killer);
        Vector3 modelLocalPos = model != null ? model.localPosition : Vector3.zero;
        Quaternion modelLocalRot = model != null ? model.localRotation : Quaternion.identity;

        for (float t = 0f; t < holdDuration; t += Time.deltaTime)
        {
            if (rig == null) break;

            if (model != null)
            {
                Vector3 face = head.forward;
                face.y = 0f;
                face.Normalize();
                Vector3 pos = head.position + face * faceDistance;
                pos.y = model.position.y;
                model.position = pos;
                model.rotation = Quaternion.LookRotation(-face, Vector3.up);
            }

            float shake = Random.Range(-shakeDegrees, shakeDegrees);
            rig.transform.RotateAround(head.position, Vector3.up, shake);
            yield return null;
            if (rig != null) rig.transform.RotateAround(head.position, Vector3.up, -shake);
        }

        // 3. 還原
        if (model != null)
        {
            model.localPosition = modelLocalPos;
            model.localRotation = modelLocalRot;
        }

        GlitchMonitorVisibility.ForceVisible = false;
        if (follower != null) follower.enabled = followerWasEnabled;
    }

    // Glitch 玩家底下的模型（PlayerInfo.SpawnModel 生成的那個子物件）
    private static Transform FindModelRoot(PlayerInfo player)
    {
        Renderer r = player.GetComponentInChildren<Renderer>(true);
        if (r == null) return null;

        Transform t = r.transform;
        while (t.parent != null && t.parent != player.transform) t = t.parent;
        return t.parent == player.transform ? t : null;
    }

    // ================================================================ UI

    private void SetHint(string text)
    {
        if (text == null)
        {
            if (_hint != null) _hint.gameObject.SetActive(false);
            return;
        }

        if (_canvas == null)
        {
            var canvasGo = new GameObject("GlitchBackstabCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 150;

            var go = new GameObject("Hint", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(canvasGo.transform, false);
            _hint = go.GetComponent<Text>();
            _hint.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _hint.fontSize = 28;
            _hint.fontStyle = FontStyle.Bold;
            _hint.alignment = TextAnchor.LowerCenter;
            _hint.supportRichText = true;
            _hint.horizontalOverflow = HorizontalWrapMode.Overflow;
            _hint.raycastTarget = false;
            _hint.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);

            var rt = _hint.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 120f);
            rt.sizeDelta = new Vector2(600f, 40f);
        }

        _hint.gameObject.SetActive(true);
        _hint.text = text;
    }
}
