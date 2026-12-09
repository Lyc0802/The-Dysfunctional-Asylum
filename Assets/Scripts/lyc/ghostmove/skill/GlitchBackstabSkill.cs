using System.Collections;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Glitchtrap（Glitch）技能：背後擊殺。
///  - Glitch（PC 玩家）在人類（VR 玩家）背後 backAngle 範圍內、maxDistance 公尺內時按 E 發動。
///  - 左上角技能圖示（Resources/Skill/GlitchBackstabClaw.png 染血爪子）：
///    可發動（在背後且不在冷卻）= 亮起 + 紅色光暈脈動；不在背後 = 變暗；冷卻中 = 變暗 + 倒數秒數。
///  - 流程：Glitch 端按 E → PlayerInfo.RPC_RequestBackstab（送給主機）→ 主機重新檢查條件
///          → 人類的 PlayerInfo.RPC_PlayBackstab（所有人）→ 人類那台播放 jumpscare
///          → 主機等 jumpscare 播完後：人類死亡 → 在 VR 出生點復活，並扣除最大電量的 10%（不會結束遊戲）。
///  - Jumpscare（只在被殺的 VR 玩家畫面）：
///     1. 強制把視角「慢慢」轉向背後的 Glitch（越轉越快），
///     2. Glitch 強制現形（平常只能在監視器看到），並貼到臉前，
///     3. 畫面抖動一下後結束。
///  - 人類在用監視器時不能被背後擊殺（身體不在原位）。
///  - 遊戲開始（GameManager.State == InGame）後才能擊殺；大廳階段圖示變暗、按 E 沒反應，主機也會擋掉。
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
    [Tooltip("貼臉時周圍變暗：只留下這個距離（公尺）以內看得到，也就是 Glitch 的臉；超過的全部變黑")]
    [SerializeField] private float darkRadius = 0.95f;
    [Tooltip("變暗的速度（秒）：黑色從遠處收攏到臉旁邊")]
    [SerializeField] private float darkCloseTime = 0.35f;
    [Header("Death Penalty")]
    [Tooltip("被擊殺後扣除的電量（最大電量的百分比）")]
    [SerializeField] private float batteryPenaltyPercent = 10f;
    [Tooltip("jumpscare 播完後把人類送回 VR 出生點復活")]
    [SerializeField] private bool respawnOnKill = true;

    [Header("Skill Icon (top-left)")]
    [SerializeField] private float iconSize = 96f;
    [SerializeField] private float iconMargin = 20f;
    [Tooltip("Resources 底下的圖示路徑（不含副檔名）")]
    [SerializeField] private string iconResourcePath = "Skill/GlitchBackstabClaw";

    public static GlitchBackstabSkill Instance { get; private set; }
    public static bool AIJumpscareActive { get; private set; }
    public float CaptureDuration => Mathf.Max(0, turnDuration) + Mathf.Max(0, holdDuration) + .2f;

    private float _cooldownEnd;
    private readonly HashSet<PlayerInfo> _serverVictims = new HashSet<PlayerInfo>();
    private readonly Dictionary<PlayerInfo, float> _penaltyOverride = new Dictionary<PlayerInfo, float>(); // 個別擊殺的扣電量
    private readonly HashSet<Asylum.Enemies.EnemyTarget> _localVictims = new HashSet<Asylum.Enemies.EnemyTarget>();
    private float _nextScan;
    private PlayerInfo _target;

    private Canvas _canvas;
    private RectTransform _iconRoot;
    private RawImage _iconImage;
    private Image _iconGlow;
    private Text _iconCooldown;
    private Texture2D _glowTexture;
    private Sprite _glowSprite;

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
            ShowIcon(false);
            _target = null;
            return;
        }

        if (!IsGameStarted())
        {
            _target = null; // 遊戲還沒開始（大廳）：不能擊殺，圖示維持變暗
        }
        else if (Time.unscaledTime >= _nextScan)
        {
            _nextScan = Time.unscaledTime + 0.1f;
            _target = FindBackstabTarget(glitch, maxDistance, backAngle);
        }

        float remain = _cooldownEnd - Time.unscaledTime;
        bool cooling = remain > 0f;
        bool ready = _target != null && !cooling;

        ShowIcon(true);
        UpdateIcon(ready, cooling, remain);

        if (!ready) return;

        Keyboard kb = Keyboard.current;
        if (kb != null && kb[skillKey].wasPressedThisFrame)
        {
            _cooldownEnd = Time.unscaledTime + cooldown;
            glitch.RPC_RequestBackstab(_target);
        }
    }

    // 遊戲開始後（GameManager.State == InGame）才能背後擊殺；大廳階段不行
    private static bool IsGameStarted()
    {
        GameManager gm = GameManager.Instance;
        return gm != null && gm.Object != null && gm.Object.IsValid && gm.State == GameState.InGame;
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
            if (pi.Device != DeviceType.VR || pi.isUsingMonitor || pi.EnemyCaptured) continue;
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
        if (!killer.HasStateAuthority || self._serverVictims.Contains(victim) || victim.EnemyCaptured) return;

        if (!IsGameStarted()) return; // 遊戲開始（InGame）後才能擊殺
        if (killer.Device != DeviceType.PC || killer.character != PCPlayerCharacter.Glitch) return;
        if (victim.Device != DeviceType.VR || victim.isUsingMonitor) return;

        if (!IsBehind(killer.transform.position, victim,
                self.maxDistance + self.serverDistanceTolerance,
                self.backAngle + self.serverAngleTolerance * 2f, out _))
            return;

        self._serverVictims.Add(victim);
        victim.SetEnemyCaptured(true);
        victim.RPC_PlayBackstab(killer);
        self.StartCoroutine(self.ServerFinishKill(victim));
    }

    /// <summary>
    /// 其他怪物（例如 Freddy 攻擊）在主機上直接擊殺 VR 玩家：跟背後擊殺同一套流程
    /// （所有人播動畫、被殺的人看 jumpscare → 復活 + 扣電量），只是不檢查「在背後」。回傳 true = 擊殺成立。
    /// </summary>
    public static bool ServerKill(PlayerInfo killer, PlayerInfo victim) => ServerKill(killer, victim, true);

    /// <summary>playDefaultJumpscare = false：只處理擊殺流程（復活、扣電量），jumpscare 由呼叫的人自己播（例如 Commander 木偶）。</summary>
    public static bool ServerKill(PlayerInfo killer, PlayerInfo victim, bool playDefaultJumpscare) =>
        ServerKill(killer, victim, playDefaultJumpscare, -1f);

    /// <summary>batteryPercent ≥ 0：這次擊殺改扣這麼多電量（最大電量的百分比），例如 Commander 木偶扣 50%。</summary>
    public static bool ServerKill(PlayerInfo killer, PlayerInfo victim, bool playDefaultJumpscare, float batteryPercent)
    {
        if (Instance == null) Bootstrap();
        GlitchBackstabSkill self = Instance;
        if (self == null || killer == null || victim == null || killer == victim) return false;
        if (!killer.HasStateAuthority || self._serverVictims.Contains(victim) || victim.EnemyCaptured) return false;
        if (!IsGameStarted()) return false; // 遊戲開始後才能擊殺
        if (victim.Device != DeviceType.VR || victim.isUsingMonitor) return false;

        self._serverVictims.Add(victim);
        victim.SetEnemyCaptured(true);
        if (batteryPercent >= 0f) self._penaltyOverride[victim] = batteryPercent;
        if (playDefaultJumpscare) victim.RPC_PlayBackstab(killer);
        self.StartCoroutine(self.ServerFinishKill(victim));
        return true;
    }

    public static float BeginAICapture(Asylum.Enemies.EnemyTarget target, Transform killer,
        PCPlayerCharacter character = PCPlayerCharacter.Glitch)
    {
        if (Instance == null) Bootstrap();
        var self = Instance;
        float duration = self.CaptureDuration;
        if (target == null || killer == null) return duration;
        var player = target.GetComponentInParent<PlayerInfo>();
        if (player != null && player.Object != null && player.Object.IsValid)
        {
            if (!player.HasStateAuthority || player.Device != DeviceType.VR || player.isUsingMonitor ||
                player.EnemyCaptured || !self._serverVictims.Add(player)) return duration;
            player.SetEnemyCaptured(true);
            if (character == PCPlayerCharacter.Freddy) player.RPC_PlayAIFreddyCapture(killer.position, killer.rotation);
            else player.RPC_PlayAIGlitchBackstab(killer.position, killer.rotation);
            self.StartCoroutine(self.ServerFinishKill(player));
        }
        else if (self._localVictims.Add(target))
        {
            var camera = target.GetComponentInChildren<Camera>();
            if (camera != null)
                self.StartCoroutine(self.AIJumpscare(target.gameObject, camera.transform, killer.position, killer.rotation, character));
            self.StartCoroutine(self.FinishLocalCapture(target, duration));
        }
        return duration;
    }

    private IEnumerator FinishLocalCapture(Asylum.Enemies.EnemyTarget target, float duration)
    {
        try { yield return new WaitForSeconds(duration); }
        finally
        {
            _localVictims.Remove(target);
            if (target != null) target.RespawnLocal();
        }
    }

    // jumpscare 播完後：扣電量 + 在出生點復活（不結束遊戲）
    private IEnumerator ServerFinishKill(PlayerInfo victim)
    {
        try
        {
            yield return new WaitForSeconds(CaptureDuration);
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.Object != null && gm.Object.IsValid && gm.HasStateAuthority)
            {
                float percent = batteryPenaltyPercent;
                if (victim != null && _penaltyOverride.TryGetValue(victim, out float custom)) percent = custom;
                gm.AddBattery(-gm.MaxBattery * percent / 100f);

                if (respawnOnKill && victim != null && victim.Object != null && victim.Object.IsValid)
                    gm.RespawnVR(victim);
            }
        }
        finally
        {
            _serverVictims.Remove(victim);
            if (victim != null) _penaltyOverride.Remove(victim);
            if (victim != null && victim.Object != null && victim.Object.IsValid) victim.SetEnemyCaptured(false);
        }
    }

    // ================================================================ 所有人（播放）

    /// <summary>由 PlayerInfo.RPC_PlayBackstab 在每台電腦上呼叫；只有被殺的 VR 玩家那台會播 jumpscare。</summary>
    public static void OnBackstab(PlayerInfo victim, PlayerInfo killer)
    {
        GlitchBackstabSkill self = Instance;
        if (self == null || victim == null || killer == null) return;

        // 所有人：Glitch 模型播放撲抓動畫
        GlitchAnimator anim = killer.GetComponentInChildren<GlitchAnimator>();
        if (anim != null) anim.PlayAttack();

        if (!victim.HasInputAuthority || victim.vrRig == null) return;

        self.StartCoroutine(self.Jumpscare(victim, killer));
    }

    public static void OnAIBackstab(PlayerInfo victim, Vector3 position, Quaternion rotation)
    {
        if (Instance == null || victim == null || !victim.HasInputAuthority || victim.vrRig == null) return;
        Instance.StartCoroutine(Instance.AIJumpscare(victim.vrRig, FindHead(victim.vrRig), position, rotation));
    }

    public static void OnAIFreddyCapture(PlayerInfo victim, Vector3 position, Quaternion rotation)
    {
        if (Instance == null || victim == null || !victim.HasInputAuthority || victim.vrRig == null) return;
        Instance.StartCoroutine(Instance.AIJumpscare(victim.vrRig, FindHead(victim.vrRig), position, rotation, PCPlayerCharacter.Freddy));
    }

    public static Transform FindHead(GameObject rig)
    {
        var anchor = rig.GetComponent<RigAnchor>();
        if (anchor != null && anchor.headAnchor != null) return anchor.headAnchor;
        var camera = rig.GetComponentInChildren<Camera>();
        return camera != null ? camera.transform : null;
    }

    private IEnumerator AIJumpscare(GameObject rig, Transform head, Vector3 position, Quaternion rotation,
        PCPlayerCharacter character = PCPlayerCharacter.Glitch)
    {
        if (rig == null || head == null) yield break;
        var proxy = new GameObject("AI " + character + " Jumpscare");
        proxy.layer = 2;
        proxy.transform.SetPositionAndRotation(position, rotation);
        try
        {
            var model = Asylum.Enemies.GlitchModelUtility.Create(proxy.transform, character);
            if (character == PCPlayerCharacter.Glitch) AIJumpscareActive = true;
            yield return Jumpscare(rig, head, proxy.transform, model.transform, false);
        }
        finally
        {
            if (character == PCPlayerCharacter.Glitch) AIJumpscareActive = false;
            if (proxy != null) Destroy(proxy);
        }
    }

    private IEnumerator Jumpscare(PlayerInfo victim, PlayerInfo killer) =>
        Jumpscare(victim.vrRig, FindHead(victim.vrRig), killer.transform, FindModelRoot(killer), true);

    private IEnumerator Jumpscare(GameObject rig, Transform head, Transform killer, Transform model, bool revealGlitches)
    {
        if (rig == null || head == null || killer == null) yield break;

        VRCameraSeatFollower follower = rig.GetComponent<VRCameraSeatFollower>();
        bool followerWasEnabled = follower != null && follower.enabled;
        if (follower != null) follower.enabled = false; // 不讓座位跟隨把視角拉回去

        bool wasForceVisible = GlitchMonitorVisibility.ForceVisible;
        if (revealGlitches) GlitchMonitorVisibility.ForceVisible = true;
        Vector3 modelLocalPos = model != null ? model.localPosition : Vector3.zero;
        Quaternion modelLocalRot = model != null ? model.localRotation : Quaternion.identity;
        Transform faceBone = FindFaceBone(model); // Glitch 的頭，用來讓臉對準人類的眼睛
        FindEyes(model, out Transform eyeL, out Transform eyeR); // 有眼睛骨架時，用兩眼中間當臉的中心
        GameObject darkness = null;
        try
        {

            // 1. 慢慢把頭轉到背後（ease-in：一開始很慢，最後猛地轉過去）
            Vector3 fwd = head.forward;
            fwd.y = 0f;
            Vector3 toKiller = killer.position - head.position;
            toKiller.y = 0f;
            float total = Vector3.SignedAngle(fwd, toKiller, Vector3.up);
            float applied = 0f;

            for (float t = 0f; t < turnDuration; t += Time.deltaTime)
            {
                if (rig == null || head == null || killer == null) yield break;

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
            // This coroutine runs only on the victim's input-authority peer (or a local test camera).
            Asylum.Enemies.GameEventAudio.PlayJumpscare();
            darkness = CreateDarkness(head);
            for (float t = 0f; t < holdDuration; t += Time.deltaTime)
            {
                if (rig == null || head == null) yield break;

                // 視角變暗：黑色球從遠處收攏，最後只剩 Glitch 的臉看得到
                if (darkness != null)
                {
                    float k = darkCloseTime > 0f ? Mathf.Clamp01(t / darkCloseTime) : 1f;
                    float r = Mathf.Lerp(8f, darkRadius, 1f - (1f - k) * (1f - k));
                    darkness.transform.localScale = Vector3.one * r * 2f;
                }

                if (model != null)
                {
                    // 臉置中：Glitch 的臉放在人類視線正前方（包含抬頭 / 低頭），並轉向人類
                    Vector3 look = head.forward;
                    Vector3 face = look;
                    face.y = 0f;
                    face.Normalize();
                    Vector3 facing = Mathf.Abs(look.y) < 0.95f ? look : face; // 幾乎垂直看時只用水平方向，避免翻轉

                    // 用「Glitch 本體朝 -facing」再套回模型原本相對本體的旋轉，不管模型檔朝向怎麼設，看到的都是正面
                    model.rotation = Quaternion.LookRotation(-facing, Vector3.up) * modelLocalRot;

                    Vector3 facePoint = head.position + look * faceDistance; // 畫面正中央、眼前 faceDistance 公尺
                    if (eyeL != null && eyeR != null)
                    {
                        // 兩眼中間對準畫面中央
                        model.position += facePoint - (eyeL.position + eyeR.position) * 0.5f;
                    }
                    else if (faceBone != null)
                    {
                        // 沒有眼睛骨架：把頭對到畫面中央
                        model.position += facePoint - faceBone.position;
                    }
                    else
                    {
                        Vector3 pos = facePoint;
                        pos.y = model.position.y;
                        model.position = pos;
                    }
                }

                float shake = Random.Range(-shakeDegrees, shakeDegrees);
                rig.transform.RotateAround(head.position, Vector3.up, shake);
                yield return null;
                if (rig != null) rig.transform.RotateAround(head.position, Vector3.up, -shake);
            }

        }
        finally
        {
            if (darkness != null) Destroy(darkness);
            // Also restore camera following if the rig disappears or playback is interrupted.
            if (model != null)
            {
                model.localPosition = modelLocalPos;
                model.localRotation = modelLocalRot;
            }

            if (revealGlitches) GlitchMonitorVisibility.ForceVisible = wasForceVisible;
            if (follower != null) follower.enabled = followerWasEnabled;
        }
    }

    // 包住人類頭部的黑色球（內面朝內）：球外的東西全部看不到，球內（Glitch 的臉）照常顯示
    private static Mesh _darkMesh;
    private static Material _darkMaterial;

    public static GameObject CreateDarkness(Transform head)
    {
        if (head == null) return null;

        if (_darkMesh == null)
        {
            var temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh src = temp.GetComponent<MeshFilter>().sharedMesh;
            _darkMesh = Instantiate(src);
            int[] tris = _darkMesh.triangles;
            for (int i = 0; i < tris.Length; i += 3) { int a = tris[i]; tris[i] = tris[i + 1]; tris[i + 1] = a; } // 翻面：從裡面看得到
            _darkMesh.triangles = tris;
            _darkMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f); // 不要被視錐剔除
            Destroy(temp);
        }

        if (_darkMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            _darkMaterial = new Material(shader);
            _darkMaterial.color = Color.black;
            if (_darkMaterial.HasProperty("_BaseColor")) _darkMaterial.SetColor("_BaseColor", Color.black);
        }

        var go = new GameObject("Jumpscare Darkness", typeof(MeshFilter), typeof(MeshRenderer));
        go.layer = head.gameObject.layer;
        go.transform.SetParent(head, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localScale = Vector3.one * 16f;
        go.GetComponent<MeshFilter>().sharedMesh = _darkMesh;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = _darkMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }

    // 模型裡左右眼的骨架（Glitch 是 eye.L / eye.R）
    private static void FindEyes(Transform model, out Transform left, out Transform right)
    {
        left = right = null;
        if (model == null) return;
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n == "eye.l" || n == "lefteye" || n == "mixamorig:lefteye") left = t;
            else if (n == "eye.r" || n == "righteye" || n == "mixamorig:righteye") right = t;
        }
    }

    // 模型裡的頭部骨架（Glitch 模型是 DEF-head）；找不到就回傳 null，維持原本只對水平位置
    private static Transform FindFaceBone(Transform model)
    {
        if (model == null) return null;
        Transform best = null;
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n == "def-head" || n == "mixamorig:head") return t;
            if (best == null && n.EndsWith("head") && !n.Contains("top") && !n.Contains("end")) best = t;
        }
        return best;
    }

    // Glitch 玩家底下的模型（PlayerInfo.SpawnModel 生成的那個子物件）
    private static Transform FindModelRoot(PlayerInfo player)
    {
        // 只找啟用中的物件：換模型後原本的膠囊會被停用（CharacterModelSwitcher）
        Renderer r = player.GetComponentInChildren<Renderer>(false);
        if (r == null) return null;

        Transform t = r.transform;
        while (t.parent != null && t.parent != player.transform) t = t.parent;
        return t.parent == player.transform ? t : null;
    }

    // ================================================================ UI（左上角技能圖示）

    private void ShowIcon(bool show)
    {
        if (!show)
        {
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            return;
        }

        if (_canvas == null) BuildIcon();
        _canvas.gameObject.SetActive(true);
    }

    private void UpdateIcon(bool ready, bool cooling, float remain)
    {
        // 可發動：亮起 + 紅色光暈脈動；否則變暗
        _iconImage.color = ready ? Color.white : new Color(0.3f, 0.3f, 0.3f, 1f);

        _iconGlow.enabled = ready;
        float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 7f);
        _iconGlow.rectTransform.localScale = Vector3.one * pulse;
        _iconRoot.localScale = ready ? Vector3.one * (1f + 0.04f * Mathf.Sin(Time.unscaledTime * 7f)) : Vector3.one;

        _iconCooldown.gameObject.SetActive(cooling);
        if (cooling) _iconCooldown.text = Mathf.CeilToInt(remain).ToString();
    }

    private void BuildIcon()
    {
        var canvasGo = new GameObject("GlitchBackstabCanvas");
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 150;

        var rootGo = new GameObject("SkillIcon", typeof(RectTransform));
        rootGo.transform.SetParent(canvasGo.transform, false);
        _iconRoot = (RectTransform)rootGo.transform;
        _iconRoot.anchorMin = _iconRoot.anchorMax = _iconRoot.pivot = new Vector2(0f, 1f);
        _iconRoot.anchoredPosition = new Vector2(iconMargin, -iconMargin);
        _iconRoot.sizeDelta = new Vector2(iconSize, iconSize);

        // 紅色光暈（柔邊圓形）
        _glowTexture = CreateSoftCircle(64);
        _glowSprite = Sprite.Create(_glowTexture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
        var glowGo = new GameObject("Glow", typeof(RectTransform), typeof(Image));
        glowGo.transform.SetParent(_iconRoot, false);
        var grt = (RectTransform)glowGo.transform;
        grt.anchorMin = grt.anchorMax = grt.pivot = new Vector2(0.5f, 0.5f);
        grt.sizeDelta = new Vector2(iconSize * 1.5f, iconSize * 1.5f);
        _iconGlow = glowGo.GetComponent<Image>();
        _iconGlow.sprite = _glowSprite;
        _iconGlow.color = new Color(1f, 0.1f, 0.05f, 0.75f);
        _iconGlow.raycastTarget = false;
        _iconGlow.enabled = false;

        // 爪子貼圖
        var imgGo = new GameObject("Claw", typeof(RectTransform), typeof(RawImage));
        imgGo.transform.SetParent(_iconRoot, false);
        StretchFull((RectTransform)imgGo.transform);
        _iconImage = imgGo.GetComponent<RawImage>();
        _iconImage.raycastTarget = false;
        Texture2D icon = Resources.Load<Texture2D>(iconResourcePath);
        if (icon != null)
            _iconImage.texture = icon;
        else
            Debug.LogWarning($"GlitchBackstabSkill：找不到技能圖示 Resources/{iconResourcePath}.png");

        // 按鍵（右下角）
        Text key = CreateText(_iconRoot, "Key", 22, TextAnchor.LowerRight);
        StretchFull(key.rectTransform);
        key.rectTransform.offsetMin = new Vector2(0f, -4f);
        key.rectTransform.offsetMax = new Vector2(2f, 0f);
        key.text = skillKey.ToString();

        // 冷卻倒數（中央）
        _iconCooldown = CreateText(_iconRoot, "Cooldown", 32, TextAnchor.MiddleCenter);
        StretchFull(_iconCooldown.rectTransform);
        _iconCooldown.gameObject.SetActive(false);
    }

    private static Text CreateText(Transform parent, string name, int size, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.alignment = anchor;
        t.color = Color.white;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        go.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
        return t;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static Texture2D CreateSoftCircle(int res)
    {
        var tex = new Texture2D(res, res, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[res * res];
        float c = (res - 1) * 0.5f;
        for (int y = 0; y < res; y++)
        for (int x = 0; x < res; x++)
        {
            float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
            byte a = (byte)(Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d) * 255f);
            px[y * res + x] = new Color32(255, 255, 255, a);
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private void OnDestroy()
    {
        if (_glowSprite != null) Destroy(_glowSprite);
        if (_glowTexture != null) Destroy(_glowTexture);
    }
}
