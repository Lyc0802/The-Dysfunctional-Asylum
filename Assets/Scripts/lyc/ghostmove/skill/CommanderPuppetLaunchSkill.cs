using System.Collections;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Commander（PC 玩家）技能：彈射木偶。
///  - 本機 Commander 在遊戲開始後（InGame）、滑鼠鎖定時按 E：木偶朝鏡頭看的方向直線彈射出去。
///  - 直線飛行，不限距離，直到撞到牆（或其他擋住的東西）為止；路上碰到 VR 人類就直接擊殺
///    （和 Glitch / Freddy 擊殺同一套流程：jumpscare → 在 VR 出生點復活、扣電量）。
///    其他怪物（PC 玩家、AI 敵人）不會擋住木偶。
///  - 打中監視器：正在用這台監視器的人類也會被打死（強制離開監視器後擊殺）。
///  - 這個技能殺死人類時，電力扣最大電量的 50%（一般擊殺是 10%）。
///  - 左上角技能圖示放在地圖技能（Q）右邊。
///  - 使用後 Commander 死亡（木偶飛到終點時），回到 PC 出生點。
///  - 被打中的人類看到木偶專屬 jumpscare：木偶大字撲到臉上 → 四周變暗只剩木偶、頭被線扯動 → 線斷掉手腳垂下 → 全黑，手把震動。
///  - 流程：本機按 E → PlayerInfo.RPC_RequestPuppetLaunch（送給主機）→ 主機算出終點 / 打到誰
///          → PlayerInfo.RPC_PlayPuppetLaunch（所有人播木偶飛出去的畫面）→ 飛到終點後主機處理擊殺與 Commander 死亡。
/// 執行期自動建立，不需要放進場景。
/// </summary>
[DefaultExecutionOrder(10000)] // 鏡頭跟隨要在其他腳本（FirstPersonBody 等）之後
public class CommanderPuppetLaunchSkill : MonoBehaviour
{
    private const string GameSceneName = "MainScene";

    [SerializeField] private Key launchKey = Key.E;
    [Tooltip("木偶飛行速度（公尺 / 秒）")]
    [SerializeField] private float flySpeed = 30f;
    [Tooltip("最遠判定距離（公尺）；實際上會先撞到牆")]
    [SerializeField] private float maxDistance = 500f;
    [Tooltip("木偶的粗細：人類身體離飛行直線這麼近就算打中（公尺）")]
    [SerializeField] private float hitRadius = 0.9f;
    [Tooltip("撞牆後木偶停留多久才消失（秒）")]
    [SerializeField] private float lingerSeconds = 0.6f;
    [Tooltip("監視器離飛行直線這麼近就算打中（公尺）")]
    [SerializeField] private float monitorHitRadius = 1.0f;
    [Tooltip("這個技能殺死人類時扣的電量（最大電量的百分比）")]
    [SerializeField] private float killBatteryPercent = 50f;

    [Header("技能圖示（左上角，在地圖技能 Q 右邊）")]
    [SerializeField] private float iconSize = 96f;
    [SerializeField] private float iconMargin = 20f;
    [SerializeField] private float iconGap = 16f;
    [SerializeField] private string iconResourcePath = "Skill/CommanderPuppetLaunch";
    private GameObject _iconCanvas;
    private RectTransform _iconRoot;
    private UnityEngine.UI.RawImage _iconImage;
    [Header("Jumpscare（被打中的人類）")]
    [Tooltip("木偶的頭貼在眼前多遠（公尺）")]
    [SerializeField] private float scareDistance = 0.4f;
    [Tooltip("木偶貼臉、頭被扯動的時間（秒）")]
    [SerializeField] private float scareHold = 1.0f;
    [Tooltip("線斷掉、手腳垂下的時間（秒）")]
    [SerializeField] private float scareCollapse = 0.5f;
    [Tooltip("手把震動強度 0～1 / 時間（秒）")]
    [SerializeField] private float hapticAmplitude = 1f;
    [SerializeField] private float hapticSeconds = 0.25f;

    [Tooltip("自己的鏡頭跟在飛行木偶後方的距離 / 高度（公尺）")]
    [SerializeField] private float chaseBack = 1.6f;
    [SerializeField] private float chaseUp = 0.45f;

    // 本機 Commander 的鏡頭跟著木偶
    private Transform _chaseCam, _chaseTarget;
    private Vector3 _chaseDir;

    private static CommanderPuppetLaunchSkill _instance;
    private float _nextLocalRequest;
    private readonly HashSet<PlayerInfo> _serverBusy = new HashSet<PlayerInfo>();
    private readonly RaycastHit[] _hits = new RaycastHit[64];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<CommanderPuppetLaunchSkill>() != null) return;
        var go = new GameObject("CommanderPuppetLaunchSkill");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<CommanderPuppetLaunchSkill>();
    }

    private static CommanderPuppetLaunchSkill Instance
    {
        get
        {
            if (_instance == null) _instance = FindFirstObjectByType<CommanderPuppetLaunchSkill>();
            if (_instance == null) Bootstrap();
            return _instance;
        }
    }

    // ================================================================ 本機

    private void Update()
    {
        PlayerInfo commander = FindLocalCommander();
        UpdateIcon(commander);
        if (commander == null) return;

        Keyboard kb = Keyboard.current;
        if (kb == null || !kb[launchKey].wasPressedThisFrame) return;
        if (Cursor.lockState != CursorLockMode.Locked) return;          // 滑鼠沒鎖定（在點 UI）
        if (CommanderMapSkill.BlocksMovement) return;                   // 地圖技能開著
        if (!IsGameStarted() || commander.EnemyCaptured) return;
        if (Time.unscaledTime < _nextLocalRequest) return;
        _nextLocalRequest = Time.unscaledTime + 1f;

        Vector3 dir = commander.commander != null && commander.commander.cameraPivot != null
            ? commander.commander.cameraPivot.forward
            : commander.transform.forward;
        commander.RPC_RequestPuppetLaunch(dir);
    }

    private static PlayerInfo FindLocalCommander()
    {
        if (!SceneManager.GetSceneByName(GameSceneName).isLoaded) return null;
        NetworkManager nm = NetworkManager.Instance;
        if (nm == null || nm.LocalDeviceType != DeviceType.PC) return null;
        NetworkRunner runner = nm.Runner;
        if (runner == null || !runner.IsRunning) return null;
        if (!runner.TryGetPlayerObject(runner.LocalPlayer, out NetworkObject obj) || obj == null) return null;
        if (!obj.TryGetComponent(out PlayerInfo info)) return null;
        return info.character == PCPlayerCharacter.Commander ? info : null;
    }

    private static bool IsGameStarted()
    {
        GameManager gm = GameManager.Instance;
        return gm != null && gm.Object != null && gm.Object.IsValid && gm.State == GameState.InGame;
    }

    // ================================================================ 主機

    /// <summary>由 PlayerInfo.RPC_RequestPuppetLaunch 在主機上呼叫。</summary>
    public static void ServerLaunch(PlayerInfo commander, Vector3 dir)
    {
        var self = Instance;
        if (self == null || commander == null || !commander.HasStateAuthority) return;
        if (commander.Device != DeviceType.PC || commander.character != PCPlayerCharacter.Commander) return;
        if (!IsGameStarted() || commander.EnemyCaptured || self._serverBusy.Contains(commander)) return;

        if (dir.sqrMagnitude < 0.0001f || float.IsNaN(dir.x)) dir = commander.transform.forward;
        dir.Normalize();

        Vector3 origin = commander.transform.position + Vector3.up * 1.2f;
        float end = self.maxDistance;
        float wall = self.maxDistance; // 撞牆的實際距離（監視器常常貼在牆上，判定時要用這個）
        PlayerInfo victim = null;
        MonitorManager mm = MonitorManager.Instance;
        bool mmReady = mm != null && mm.Object != null && mm.Object.IsValid && mm.monitors != null;
        int monitorHit = -1;

        // 1) 直線上第一個擋住的東西（略過 Commander 自己、其他怪物、觸發器）
        int n = Physics.RaycastNonAlloc(origin, dir, self._hits, self.maxDistance, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(self._hits, 0, n, Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance)));
        PlayerInfo[] players = FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None);
        for (int i = 0; i < n; i++)
        {
            Transform t = self._hits[i].transform;
            if (t == null || t.IsChildOf(commander.transform)) continue;

            // 打到監視器本體
            if (mmReady)
            {
                int mi = MonitorIndexOf(mm, t);
                if (mi >= 0)
                {
                    monitorHit = mi;
                    end = self._hits[i].distance;
                    wall = end;
                    victim = null;
                    break;
                }
            }

            PlayerInfo owner = t.GetComponentInParent<PlayerInfo>();
            if (owner == null)
                foreach (PlayerInfo p in players)
                    if (p != null && p.vrRig != null && t.IsChildOf(p.vrRig.transform)) { owner = p; break; }

            if (owner != null)
            {
                if (owner.Device == DeviceType.VR && !owner.isUsingMonitor && !owner.EnemyCaptured)
                {
                    victim = owner;
                    end = self._hits[i].distance;
                    break;
                }
                continue; // 其他玩家（PC 怪物）不擋
            }
            if (t.GetComponentInParent<Asylum.Enemies.EnemyPatrolBrain>() != null) continue; // AI 怪物不擋

            wall = self._hits[i].distance;
            end = Mathf.Max(0f, wall - 0.3f); // 撞牆
            break;
        }

        // 1.5) 監視器沒有碰撞器 / 貼在牆上：看監視器離飛行直線多近（牆後 1 公尺內也算，因為監視器通常嵌在牆上）
        if (mmReady && monitorHit < 0)
        {
            for (int i = 0; i < mm.monitors.Length; i++)
            {
                if (mm.monitors[i] == null) continue;
                Vector3 mp = mm.monitors[i].transform.position;
                float along = Vector3.Dot(mp - origin, dir);
                if (along <= 0f || along >= Mathf.Min(end, wall + 1f) + 0.31f) continue;
                if (Vector3.Distance(origin + dir * along, mp) > self.monitorHitRadius) continue;
                monitorHit = i;
                end = Mathf.Min(along, end);
                victim = null;
            }
        }

        // 2) 沒有碰撞器的人類：看身體離飛行直線多近（在撞牆之前）
        foreach (PlayerInfo p in players)
        {
            if (p == null || p == commander || p.Object == null || !p.Object.IsValid) continue;
            if (p.Device != DeviceType.VR || p.isUsingMonitor || p.EnemyCaptured) continue;
            Vector3 body = p.transform.position + Vector3.up * 0.8f;
            float along = Vector3.Dot(body - origin, dir);
            if (along <= 0f || along >= end) continue;
            if (Vector3.Distance(origin + dir * along, body) > self.hitRadius) continue;
            victim = p;
            end = along;
        }

        // 打中監視器：正在用這台監視器的人類就是目標
        PlayerInfo monitorUser = null;
        if (monitorHit >= 0 && mmReady && mm.isUsed() && mm.currentMonitor == monitorHit)
        {
            PlayerInfo u = mm.currentUser;
            if (u != null && u.Object != null && u.Object.IsValid && u.Device == DeviceType.VR && !u.EnemyCaptured) monitorUser = u;
        }

        float duration = Mathf.Max(0.15f, end / Mathf.Max(1f, self.flySpeed));
        Vector3 endPoint = origin + dir * end;

        self._serverBusy.Add(commander);
        commander.RPC_PlayPuppetLaunch(endPoint, duration);
        self.StartCoroutine(self.ServerFinish(commander, victim, monitorUser, duration));
    }

    // Transform 屬於第幾台監視器（-1 = 不是）
    private static int MonitorIndexOf(MonitorManager mm, Transform t)
    {
        for (int i = 0; i < mm.monitors.Length; i++)
            if (mm.monitors[i] != null && t.IsChildOf(mm.monitors[i].transform)) return i;
        return -1;
    }

    private IEnumerator ServerFinish(PlayerInfo commander, PlayerInfo victim, PlayerInfo monitorUser, float duration)
    {
        yield return new WaitForSeconds(duration);
        try
        {
            if (commander != null && commander.Object != null && commander.Object.IsValid)
            {
                // 打中監視器：先讓正在用監視器的人類離開，再當成被打中的人
                if (victim == null && monitorUser != null && monitorUser.Object != null && monitorUser.Object.IsValid)
                {
                    MonitorManager mm = MonitorManager.Instance;
                    if (mm != null && mm.currentUser == monitorUser) mm.ForceReleaseMonitor();
                    if (!monitorUser.isUsingMonitor) victim = monitorUser;
                }

                // 擊殺流程（復活、扣電量 50%）沿用 Glitch 的，jumpscare 改播木偶專屬的
                if (victim != null && victim.Object != null && victim.Object.IsValid)
                {
                    if (GlitchBackstabSkill.ServerKill(commander, victim, false, killBatteryPercent))
                    {
                        victim.RPC_PlayPuppetJumpscare(commander);
                        Debug.Log($"Commander 木偶擊殺 {victim.playerName}");
                    }
                }

                // 使用後 Commander 死亡
                GameManager gm = GameManager.Instance;
                if (gm != null) gm.TryKillPlayerFromTrap(commander);
            }
        }
        finally { _serverBusy.Remove(commander); }
    }

    // ================================================================ 所有人：畫面

    /// <summary>由 PlayerInfo.RPC_PlayPuppetLaunch 在每台電腦上呼叫：木偶從輪椅飛到 endPoint。</summary>
    public static void PlayLaunch(PlayerInfo commander, Vector3 endPoint, float duration)
    {
        var self = Instance;
        if (self == null || commander == null) return;
        self.StartCoroutine(self.Fly(commander, endPoint, duration));
    }

    private IEnumerator Fly(PlayerInfo commander, Vector3 endPoint, float duration)
    {
        Transform torso = FindPuppet(commander);
        if (torso == null) yield break;

        // 複製一隻木偶來飛（身體 + 頭 + 手，再加上兩條腿；原本的先藏起來）
        var originals = new List<Transform> { torso };
        Transform legL = FindPart(commander, "Puppet_LegL"), legR = FindPart(commander, "Puppet_LegR");
        if (legL != null) originals.Add(legL);
        if (legR != null) originals.Add(legR);

        GameObject clone = Instantiate(torso.gameObject, torso.position, torso.rotation);
        clone.name = "Flying Puppet";
        clone.transform.localScale = torso.lossyScale; // 沒有父物件了，要補回原本的整體縮放（不然會變小）
        var cloneLegs = new List<Transform>();
        foreach (Transform leg in new[] { legL, legR })
        {
            if (leg == null) continue;
            GameObject c = Instantiate(leg.gameObject, leg.position, leg.rotation);
            c.transform.localScale = leg.lossyScale;
            c.transform.SetParent(clone.transform, true);
            cloneLegs.Add(c.transform);
        }
        foreach (MonoBehaviour mb in clone.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
        foreach (Collider c in clone.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (Renderer r in clone.GetComponentsInChildren<Renderer>(true)) r.enabled = true;

        var hidden = new List<Renderer>();
        foreach (Transform o in originals)
            foreach (Renderer r in o.GetComponentsInChildren<Renderer>(true))
                if (r.enabled) { r.enabled = false; hidden.Add(r); }

        Vector3 start = torso.position;
        Vector3 dir = endPoint - start;
        if (dir.sqrMagnitude < 0.0001f) dir = commander.transform.forward;
        dir.Normalize();

        // 大字往前撲：頭朝飛行方向、身體打平、胸口朝下（朝向前方地面）
        Vector3 belly = Vector3.ProjectOnPlane(Vector3.down, dir);
        if (belly.sqrMagnitude < 0.01f) belly = Vector3.ProjectOnPlane(-commander.transform.forward, dir);
        Quaternion fly = Quaternion.LookRotation(belly.normalized, dir);
        clone.transform.rotation = fly;

        // 手腳張開成「大」字
        Transform armL = FindChild(clone.transform, "Puppet_ArmL"), armR = FindChild(clone.transform, "Puppet_ArmR");
        Spread(clone.transform, armL, 0.55f, 0.85f);   // 手：往斜上方張開
        Spread(clone.transform, armR, 0.55f, 0.85f);
        foreach (Transform leg in cloneLegs) Spread(clone.transform, leg, -0.9f, 0.45f); // 腳：往斜下方岔開

        // 自己是這隻 Commander：鏡頭跟著木偶飛（暫停第一人稱鏡頭控制，結束後放回原位）
        Camera cam = null;
        FirstPersonBody fpb = null;
        Vector3 camLocalPos = Vector3.zero;
        Quaternion camLocalRot = Quaternion.identity;
        if (commander.HasInputAuthority && commander.commander != null && commander.commander.cameraPivot != null)
        {
            cam = commander.commander.cameraPivot.GetComponent<Camera>();
            Transform ct = commander.commander.cameraPivot;
            camLocalPos = ct.localPosition;
            camLocalRot = ct.localRotation;
            fpb = commander.GetComponentInChildren<FirstPersonBody>(true);
            if (fpb != null) fpb.enabled = false;
            _chaseCam = ct;
            _chaseTarget = clone.transform;
            _chaseDir = dir;
        }

        try
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (clone == null) yield break;
                float k = t / duration;
                clone.transform.position = Vector3.Lerp(start, endPoint, k);
                clone.transform.rotation = fly * Quaternion.Euler(0f, Mathf.Sin(t * 9f) * 6f, 0f); // 飛行時微微晃動
                yield return null;
            }
            if (clone != null) clone.transform.position = endPoint;
            yield return new WaitForSeconds(lingerSeconds);
        }
        finally
        {
            if (cam != null)
            {
                _chaseCam = null;
                _chaseTarget = null;
                cam.transform.localPosition = camLocalPos;   // 放回原本位置，第一人稱鏡頭接著用
                cam.transform.localRotation = camLocalRot;
            }
            if (fpb != null) fpb.enabled = true;
            if (clone != null) Destroy(clone);
            foreach (Renderer r in hidden) if (r != null) r.enabled = true;
        }
    }

    // ================================================================ 被打中的人類：木偶 jumpscare

    /// <summary>由 PlayerInfo.RPC_PlayPuppetJumpscare 在每台電腦上呼叫；只有被打中的 VR 玩家那台會播。</summary>
    public static void OnPuppetJumpscare(PlayerInfo victim, PlayerInfo commander)
    {
        var self = Instance;
        if (self == null || victim == null || commander == null) return;
        if (!victim.HasInputAuthority || victim.vrRig == null) return;
        self.StartCoroutine(self.PuppetJumpscare(victim, commander));
    }

    private IEnumerator PuppetJumpscare(PlayerInfo victim, PlayerInfo commander)
    {
        GameObject rig = victim.vrRig;
        Transform head = GlitchBackstabSkill.FindHead(rig);
        Transform torso = FindPuppet(commander);
        if (head == null || torso == null) yield break;

        // 木偶複製品（大小照原本）
        Transform legL = FindPart(commander, "Puppet_LegL"), legR = FindPart(commander, "Puppet_LegR");
        Transform modelRoot = torso;
        var anim = commander.GetComponentInChildren<CommanderPuppetAnimator>(true);
        if (anim != null) modelRoot = anim.transform;
        Quaternion rel = Quaternion.Inverse(modelRoot.rotation) * torso.rotation; // 身體相對模型（模型正面 = +z）

        GameObject puppet = Instantiate(torso.gameObject, torso.position, torso.rotation);
        puppet.name = "Puppet Jumpscare";
        puppet.transform.localScale = torso.lossyScale;
        var legs = new List<Transform>();
        foreach (Transform leg in new[] { legL, legR })
        {
            if (leg == null) continue;
            GameObject c = Instantiate(leg.gameObject, leg.position, leg.rotation);
            c.transform.localScale = leg.lossyScale;
            c.transform.SetParent(puppet.transform, true);
            legs.Add(c.transform);
        }
        foreach (MonoBehaviour mb in puppet.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
        foreach (Collider c in puppet.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (Renderer r in puppet.GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = true;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        foreach (Transform t in puppet.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = head.gameObject.layer;

        Transform pHead = FindChild(puppet.transform, "Puppet_Head");
        Transform armL = FindChild(puppet.transform, "Puppet_ArmL"), armR = FindChild(puppet.transform, "Puppet_ArmR");
        Renderer headRenderer = pHead != null ? pHead.GetComponentInChildren<Renderer>(true) : null;
        Quaternion headRest = pHead != null ? pHead.localRotation : Quaternion.identity;

        // 擺到臉前：木偶正面朝著人類、手腳張開成大字，頭對準眼睛
        void Place(float pull)
        {
            Vector3 look = head.forward;
            Vector3 flat = Vector3.ProjectOnPlane(look, Vector3.up);
            if (flat.sqrMagnitude < 0.01f) flat = Vector3.ProjectOnPlane(head.up, Vector3.up);
            Quaternion frame = Quaternion.LookRotation(-flat.normalized, Vector3.up); // 模型正面朝人類
            puppet.transform.rotation = frame * rel;
            Vector3 target = head.position + look * (scareDistance + pull);
            Vector3 current = headRenderer != null ? headRenderer.bounds.center : puppet.transform.position;
            puppet.transform.position += target - current;
        }

        GameObject darkness = null;
        try
        {
            // 撞臉：瞬間貼上 + 音效 + 手把震動
            Place(0f);
            Spread(puppet.transform, armL, 0.55f, 0.85f);
            Spread(puppet.transform, armR, 0.55f, 0.85f);
            foreach (Transform leg in legs) Spread(puppet.transform, leg, -0.9f, 0.45f);
            Asylum.Enemies.GameEventAudio.PlayJumpscare();
            Haptics(hapticAmplitude, hapticSeconds);
            darkness = GlitchBackstabSkill.CreateDarkness(head);

            // 定格 + 變暗（黑色很快收攏，只剩木偶），頭像被線扯動
            for (float t = 0f; t < scareHold; t += Time.deltaTime)
            {
                if (head == null || puppet == null) yield break;
                if (darkness != null)
                {
                    float k = Mathf.Clamp01(t / 0.2f);
                    darkness.transform.localScale = Vector3.one * Mathf.Lerp(8f, 0.9f, 1f - (1f - k) * (1f - k)) * 2f;
                }
                Place(0f);
                if (pHead != null)
                {
                    // 兩次猛扯（0.3、0.65 秒），其他時間小小抽動
                    float jerk = Mathf.Exp(-Mathf.Pow((t - 0.3f) * 18f, 2f)) * 35f - Mathf.Exp(-Mathf.Pow((t - 0.65f) * 18f, 2f)) * 28f;
                    float twitch = Mathf.Sin(t * 47f) * 3f;
                    pHead.localRotation = headRest * Quaternion.Euler(jerk * 0.4f + twitch, 0f, jerk + twitch);
                }
                yield return null;
            }

            // 線斷掉：手腳垂下、身體往下掉
            Haptics(hapticAmplitude * 0.5f, 0.12f);
            for (float t = 0f; t < scareCollapse; t += Time.deltaTime)
            {
                if (head == null || puppet == null) yield break;
                float k = t / scareCollapse;
                Place(0f);
                puppet.transform.position += Vector3.down * (k * k * 0.6f);
                Spread(puppet.transform, armL, Mathf.Lerp(0.55f, -1f, k), Mathf.Lerp(0.85f, 0.15f, k));
                Spread(puppet.transform, armR, Mathf.Lerp(0.55f, -1f, k), Mathf.Lerp(0.85f, 0.15f, k));
                if (pHead != null) pHead.localRotation = headRest * Quaternion.Euler(35f * k, 0f, 20f * k);
                if (darkness != null) darkness.transform.localScale = Vector3.one * Mathf.Lerp(0.9f, 0.6f, k) * 2f;
                yield return null;
            }

            // 全黑，一直到復活
            if (puppet != null) puppet.SetActive(false);
            float black = 0.8f;
            if (GlitchBackstabSkill.Instance != null)
                black = Mathf.Max(0.3f, GlitchBackstabSkill.Instance.CaptureDuration - scareHold - scareCollapse - 0.15f);
            if (darkness != null) darkness.transform.localScale = Vector3.one * 0.6f; // 半徑 0.3 公尺：比鏡頭近裁切面遠，整個畫面全黑
            yield return new WaitForSeconds(black);
        }
        finally
        {
            if (darkness != null) Destroy(darkness);
            if (puppet != null) Destroy(puppet);
        }
    }

    // 兩支手把震動
    private void Haptics(float amplitude, float seconds)
    {
        foreach (var node in new[] { UnityEngine.XR.XRNode.LeftHand, UnityEngine.XR.XRNode.RightHand })
        {
            var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid && device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), seconds);
        }
    }

    // 鏡頭跟在飛行木偶後上方，看著飛行方向
    private void LateUpdate()
    {
        if (_chaseCam == null || _chaseTarget == null) return;
        _chaseCam.position = _chaseTarget.position - _chaseDir * chaseBack + Vector3.up * chaseUp;
        _chaseCam.rotation = Quaternion.LookRotation(_chaseDir, Vector3.up);
    }

    // 把手 / 腳轉到指定方向：up = 沿身體往頭的比例，side = 往外張開的比例（依零件在身體的哪一側決定左右）
    private static void Spread(Transform body, Transform limb, float up, float side)
    {
        if (limb == null) return;
        Renderer r = limb.GetComponentInChildren<Renderer>(true);
        if (r == null) return;
        Vector3 current = r.bounds.center - limb.position;              // 支點 → 零件中間
        if (current.sqrMagnitude < 0.0001f) return;
        float s = Mathf.Sign(Vector3.Dot(current, body.right));
        if (s == 0f) s = 1f;
        Vector3 want = body.up * up + body.right * s * side;
        limb.rotation = Quaternion.FromToRotation(current, want) * limb.rotation;
    }

    private static Transform FindChild(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name || t.name == name + "(Clone)") return t;
        return null;
    }

    private static Transform FindPart(PlayerInfo commander, string name)
    {
        var anim = commander.GetComponentInChildren<CommanderPuppetAnimator>(true);
        return FindChild(anim != null ? anim.transform : commander.transform, name);
    }

    // ================================================================ 技能圖示（左上角，Q 地圖技能的右邊）

    private void UpdateIcon(PlayerInfo commander)
    {
        if (commander == null)
        {
            if (_iconCanvas != null) _iconCanvas.SetActive(false);
            return;
        }
        if (_iconCanvas == null) BuildIcon();
        _iconCanvas.SetActive(true);

        // 可以用（遊戲開始後、沒在開地圖）= 原色並輕微脈動；不能用 = 變暗
        bool ready = IsGameStarted() && !commander.EnemyCaptured && !CommanderMapSkill.BlocksMovement;
        _iconImage.color = ready ? Color.white : new Color(0.32f, 0.32f, 0.32f, 1f);
        _iconRoot.localScale = Vector3.one * (ready ? 1f + 0.04f * Mathf.Sin(Time.unscaledTime * 6f) : 1f);
    }

    private void BuildIcon()
    {
        _iconCanvas = new GameObject("CommanderPuppetLaunchCanvas", typeof(Canvas));
        _iconCanvas.transform.SetParent(transform, false);
        var canvas = _iconCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200; // 和地圖技能圖示同層

        var rootGo = new GameObject("SkillIcon", typeof(RectTransform));
        rootGo.transform.SetParent(_iconCanvas.transform, false);
        _iconRoot = (RectTransform)rootGo.transform;
        _iconRoot.anchorMin = _iconRoot.anchorMax = _iconRoot.pivot = new Vector2(0f, 1f);
        _iconRoot.anchoredPosition = new Vector2(iconMargin + iconSize + iconGap, -iconMargin); // Q 圖示的右邊
        _iconRoot.sizeDelta = new Vector2(iconSize, iconSize);

        var imgGo = new GameObject("Puppet", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
        imgGo.transform.SetParent(_iconRoot, false);
        var irt = (RectTransform)imgGo.transform;
        irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one; irt.offsetMin = irt.offsetMax = Vector2.zero;
        _iconImage = imgGo.GetComponent<UnityEngine.UI.RawImage>();
        _iconImage.raycastTarget = false;
        Texture2D icon = Resources.Load<Texture2D>(iconResourcePath);
        if (icon != null) _iconImage.texture = icon;
        else Debug.LogWarning($"CommanderPuppetLaunchSkill：找不到技能圖示 Resources/{iconResourcePath}.png");

        var keyGo = new GameObject("Key", typeof(RectTransform), typeof(UnityEngine.UI.Text));
        keyGo.transform.SetParent(_iconRoot, false);
        var krt = (RectTransform)keyGo.transform;
        krt.anchorMin = Vector2.zero; krt.anchorMax = Vector2.one;
        krt.offsetMin = new Vector2(0f, -4f); krt.offsetMax = new Vector2(2f, 0f);
        var key = keyGo.GetComponent<UnityEngine.UI.Text>();
        key.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        key.fontSize = 22;
        key.fontStyle = FontStyle.Bold;
        key.alignment = TextAnchor.LowerRight;
        key.color = new Color(1f, 1f, 1f, 0.9f);
        key.raycastTarget = false;
        key.text = launchKey.ToString();
        keyGo.AddComponent<UnityEngine.UI.Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
    }

    // Commander 模型裡的木偶身體（Puppet，底下有頭和手）
    private static Transform FindPuppet(PlayerInfo commander)
    {
        var anim = commander.GetComponentInChildren<CommanderPuppetAnimator>(true);
        Transform root = anim != null ? anim.transform : commander.transform;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == "Puppet") return t;
        return null;
    }
}
