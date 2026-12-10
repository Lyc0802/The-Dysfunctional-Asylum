using Fusion;
using UnityEngine;
using Bombanana.Interaction;
using UnityEngine.InputSystem;

public enum PCPlayerCharacter : byte
{
    Unknown = 0,
    Commander = 1,
    Glitch = 2,
    Freddy = 3
}

public class PlayerInfo : NetworkBehaviour
{
    [Networked] public string playerName { get; set; }
    [Networked, OnChangedRender(nameof(OnDeviceChanged))] public DeviceType Device { get; set; }


    private RunnerPeerSettings rps;
    private bool _modelSpawned;
    private Asylum.Enemies.PlayerMovementNoise movementNoise;
    private Asylum.Enemies.EnemyTarget perceptionTarget;
    private bool hasEnemyRosterSelection, enemyRosterSubmitted;
    private Asylum.Enemies.EnemyRosterData pendingEnemyRoster;

    [Header("Movement")]
    [SerializeField] private NetworkCharacterController networkCharacterController;
    [SerializeField] private VehicleCharacterMotor characterMotor;

    [Header("PC Setting")]
    [Networked] public PCPlayerCharacter character { get; set; }
    public GameObject prefabPC;
    public Commander commander;
    public Glitch glitch;
    public Freddy freddy;
    [Header("PC Character UI")]
    [SerializeField] private Key characterUIKey = Key.Tab;
    private PCCharacterUI characterUI;

    [Header("VR Setting")]
    public GameObject prefabVR;
    public GameObject VRRigPrefab;
    public GameObject vrRig;

    public VRModel vrModel;

    public Transform headAnchor;
    public Transform leftHandAnchor;
    public Transform rightHandAnchor;

    public Wheelchair wheelchair;
    public MotorcycleController motorcycleController;

    [Networked] private float MotorcycleSpeed { get; set; }
    [Networked] public bool isUsingMonitor { get; set; }
    [Networked] public NetworkBool isUsingMapSkill { get; set; } // Commander 地圖技能開啟中（CommanderBookAnimator 翻書用）
    [Networked] private float LookYaw { get; set; } // Glitch / Freddy 身體的水平朝向（網路同步，客戶端重算時才不會重複轉）
    [Networked] public float sightDeathPercent { get; set; } // Glitch 被監視器看到的死亡值 0～1（主機 GlitchSightDeath 寫入，GlitchDeathEyeHUD 顯示）

    [Networked, OnChangedRender(nameof(OnEnemyCapturedChanged))]
    public NetworkBool EnemyCaptured { get; set; }

    public void SetEnemyCaptured(bool captured)
    {
        if (Object == null || !Object.IsValid || !HasStateAuthority) return;
        EnemyCaptured = captured;
        OnEnemyCapturedChanged();
    }

    private void OnEnemyCapturedChanged()
    {
        if (perceptionTarget != null) perceptionTarget.alive = !EnemyCaptured;
    }

    [Networked] private Vector2 WheelAngles { get; set; }
    [Networked] private Quaternion HandlebarRotation { get; set; }
    [Networked] private NetworkBool UsingMotor { get; set; }

    [Networked] private Vector3 HeadPosition { get; set; }
    [Networked] private Quaternion HeadRotation { get; set; }

    [Networked] private Vector3 LeftHandPosition { get; set; }
    [Networked] private Quaternion LeftHandRotation { get; set; }

    [Networked] private Vector3 RightHandPosition { get; set; }
    [Networked] private Quaternion RightHandRotation { get; set; }

    [Header("Remote Hand Visuals")]
    [SerializeField] private CustomHandVisual leftHandVisual;
    [SerializeField] private CustomHandVisual rightHandVisual;

    [Networked, Capacity(26)] private NetworkArray<uint> LeftBones => default;
    [Networked, Capacity(26)] private NetworkArray<uint> RightBones => default;

    [Networked] private NetworkBool LeftHandVisible { get; set; }
    [Networked] private NetworkBool RightHandVisible { get; set; }

    [Networked] private Vector3 LeftOrientPosition { get; set; }
    [Networked] private Vector3 RightOrientPosition { get; set; }

    [Networked] private Quaternion LeftOrientRotation { get; set; }
    [Networked] private Quaternion RightOrientRotation { get; set; }

    private void Awake()
    {
        movementNoise=GetComponent<Asylum.Enemies.PlayerMovementNoise>();
        if(movementNoise==null) movementNoise=gameObject.AddComponent<Asylum.Enemies.PlayerMovementNoise>();
        movementNoise.enabled=false;
        perceptionTarget=GetComponent<Asylum.Enemies.EnemyTarget>();
        if(perceptionTarget==null) perceptionTarget=gameObject.AddComponent<Asylum.Enemies.EnemyTarget>();
        perceptionTarget.enabled=false;
        movementNoise.owner=perceptionTarget;
        if (networkCharacterController == null)
            networkCharacterController = GetComponent<NetworkCharacterController>();

        if (characterMotor == null)
            characterMotor = GetComponent<VehicleCharacterMotor>();

        if (commander == null)
            commander = GetComponent<Commander>();

        if (glitch == null)
            glitch = GetComponent<Glitch>();

        if (freddy == null)
            freddy = GetComponent<Freddy>();

        if (wheelchair == null)
            wheelchair = GetComponent<Wheelchair>();

        if (motorcycleController == null)
            motorcycleController = GetComponent<MotorcycleController>();
    }

    public override void Spawned()
    {
        if (HasInputAuthority && Asylum.Enemies.EnemySpawnSession.HasSelection)
        {
            hasEnemyRosterSelection = true;
            pendingEnemyRoster = Asylum.Enemies.EnemySpawnSession.ToNetworkData();
        }
        if (HasInputAuthority)
        {
            if (GetComponent<Asylum.Audio.PlayerBackgroundMusic>() == null)
                gameObject.AddComponent<Asylum.Audio.PlayerBackgroundMusic>();
            rps = Runner.GetComponent<RunnerPeerSettings>();
            RPC_SetInitial(rps.Device, rps.PlayerName);

            if (rps.Device == DeviceType.PC)
            {
                GameObject cameraObj = new GameObject("PlayerCamera");
                cameraObj.transform.SetParent(transform, false);
                cameraObj.transform.localPosition = Vector3.zero;
                cameraObj.transform.localRotation = Quaternion.identity;
                cameraObj.tag = "MainCamera";

                cameraObj.AddComponent<Camera>();
                cameraObj.AddComponent<AudioListener>();

                if (commander != null)
                    commander.cameraPivot = cameraObj.transform;
                if (glitch != null)
                    glitch.cameraPivot = cameraObj.transform;
                if (freddy != null)
                    freddy.cameraPivot = cameraObj.transform;
            }
            else if (rps.Device == DeviceType.VR)
            {
                vrRig = Instantiate(
                    VRRigPrefab,
                    transform.position - new Vector3(0f, 0.6f, 0f),
                    transform.rotation
                );

                vrRig.GetComponent<VRCameraSeatFollower>().SetSeat(transform);

                rps.SetRigAnchor(vrRig.GetComponent<RigAnchor>());
                vrRig.GetComponent<Vehicle>().playerInfo = this;
            }
        }

        if (HasStateAuthority) LookYaw = transform.eulerAngles.y;

        SpawnModel();
    }

    private void Update()
    {
        DetectKeyOfCharacterUI();
    }

    void DetectKeyOfCharacterUI()
    {
        if (Object == null || !Object.IsValid || !HasInputAuthority || Device != DeviceType.PC) return;
        var game = GameManager.Instance;
        if (game == null || game.Object == null || !game.Object.IsValid) return;

        // 大廳 / 準備中可以換角色；遊戲中只有在 Room 01（roomId 1）裡面可以換
        bool inChangeRoom = game.State == GameState.InGame && Asylum.Enemies.EnemyRoomVolume.FindRoom(transform.position) == 1;
        bool canChange = game.State == GameState.Lobby || game.State == GameState.Preparation || inChangeRoom;

        if (characterUI == null)
            characterUI = FindFirstObjectByType<PCCharacterUI>(FindObjectsInactive.Include);

        // 遊戲中走出 Room 01：自動關掉換角色介面
        if (!canChange)
        {
            if (game.State == GameState.InGame && characterUI != null && characterUI.gameObject.activeSelf &&
                characterUI.playerInfo == this)
                characterUI.gameObject.SetActive(false);
            return;
        }
        if (Keyboard.current == null || !Keyboard.current[characterUIKey].wasPressedThisFrame) return;

        if (characterUI == null) return;

        characterUI.playerInfo = this;
        characterUI.gameObject.SetActive(!characterUI.gameObject.activeSelf);
    }

    private void OnDeviceChanged()
    {
        SpawnModel();
    }

    private void SpawnModel()
    {
        if (_modelSpawned || Device == DeviceType.Unknown) return;

        _modelSpawned = true;

        switch (Device)
        {
            case DeviceType.PC:
            {
                GameObject modelPC = Instantiate(prefabPC, transform);

                if (HasInputAuthority)
                {
                    foreach (Renderer renderer in modelPC.GetComponentsInChildren<Renderer>(true))
                        renderer.enabled = false;
                }

                break;
            }

            case DeviceType.VR:
            {
                GameObject modelVR = Instantiate(prefabVR, transform);
                vrModel = modelVR.GetComponent<VRModel>();
                vrModel.headAnchor = headAnchor;

                foreach (CustomHandVisual hand in modelVR.GetComponentsInChildren<CustomHandVisual>(true))
                {
                    hand.UpdateVisibilityAutomatically = false;
                    hand.enabled = false;

                    if (hand.Handedness == Oculus.Interaction.Input.Handedness.Left)
                        leftHandVisual = hand;
                    else
                        rightHandVisual = hand;
                }

                if (HasInputAuthority)
                {
                    foreach (Renderer renderer in modelVR.GetComponentsInChildren<Renderer>(true))
                        renderer.enabled = false;
                }

                break;
            }
        }
    }

    public void SetCharacter(PCPlayerCharacter character)
    {
        RPC_SetCharacter(character);
    }
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_SetCharacter(PCPlayerCharacter character)
    {
        this.character = character;
    }
    
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_SetInitial(DeviceType device, string name)
    {
        Device = device;
        playerName = name;

        Debug.Log($"Player {name} [{Object.InputAuthority}]: {Device}");
    }

    public void SendMonitor()
    {
        if (isUsingMonitor)
            MonitorManager.Instance.RPC_SendRelease(this);
        else
            MonitorManager.Instance.RPC_SendRequest(this);
    }

    public void AddMonitor(int amount)
    {
        MonitorManager.Instance.RPC_AddCurrentMonitor(amount, this);
    }

    public void SetIsUsingMonitor(bool b)
    {
        ChangeVisibilityOfVehicle(b);
        if (vrRig == null) return;
        var buttons = vrRig.GetComponentInChildren<VRButtonController>(true);
        if (buttons != null) buttons.SetMonitorMode(b);
    }

    public void ChangeVisibilityOfVehicle(bool b)
    {
        if (vrRig == null) return;

        vrRig.GetComponent<Vehicle>().ToggleVisibility(!b);
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        if (!HasStateAuthority) return;

        if (networkCharacterController != null)
            networkCharacterController.Teleport(position, rotation);
        else
            transform.SetPositionAndRotation(position, rotation);
        LookYaw = rotation.eulerAngles.y;

        RPC_TeleportLocalRig(position, rotation);
    }

    public void PlayVentTransitionAudio(Vector3 exteriorPosition)
    {
        if (Object == null || !Object.IsValid || !HasStateAuthority) return;
        int clip = Asylum.Enemies.VentTransitionAudio.ChooseClipIndex();
        if (clip >= 0) RPC_PlayVentTransitionAudio(clip, exteriorPosition);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_PlayVentTransitionAudio(int clip, Vector3 exteriorPosition)
    {
        Asylum.Enemies.VentTransitionAudio.Play(clip, exteriorPosition, HasInputAuthority);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
    private void RPC_TeleportLocalRig(Vector3 position, Quaternion rotation)
    {
        if (vrRig == null) return;

        vrRig.transform.SetPositionAndRotation(
            position - new Vector3(0f, 0.6f, 0f),
            rotation
        );
    }

    public override void FixedUpdateNetwork()
    {
        if (!GetInput(out PlayerInputData input)) return;
        if (!HasStateAuthority && !HasInputAuthority) return;

        switch (Device)
        {
            case DeviceType.PC:
                UpdatePC(input);
                break;

            case DeviceType.VR:
                UpdateVR(input);

                if (HasStateAuthority)
                    UpdateHandTracking(input);

                break;
        }
    }

    private void UpdatePC(PlayerInputData input)
    {
        // 客戶端預測時，同一個 tick 可能被重算好幾次（resimulation）。
        // 原本 Look 是「目前角度 + 滑鼠位移」，重算時會一直疊加 → 放開滑鼠後視角還會繼續轉。
        //  - 身體水平朝向改存在網路變數 LookYaw：重算時會回到正確的值再加，不會疊加。
        //  - 抬頭低頭（只有本機鏡頭）只在第一次算這個 tick 時套用。
        bool forward = Runner.IsForward;
        Vector2 pitchOnly = forward ? new Vector2(0f, input.Look.y) : Vector2.zero;

        switch (character)
        {
            case PCPlayerCharacter.Commander:
                if (commander == null) break;
                if (forward) commander.Look(input.Look, HasInputAuthority); // 指揮官只轉鏡頭（本機），身體靠輪椅
                commander.Drive(input.Move, Runner.DeltaTime);
                LookYaw = transform.eulerAngles.y; // 換成其他角色時從目前朝向接著轉
                break;
            case PCPlayerCharacter.Glitch:
                if (glitch == null) break;
                ApplyYaw(input.Look.x * glitch.mouseSensitivity);
                glitch.Look(pitchOnly, HasInputAuthority);
                glitch.Move(input.Move, Runner.DeltaTime);
                break;
            case PCPlayerCharacter.Freddy:
            case PCPlayerCharacter.Unknown:
            default:
                if (freddy == null) break;
                ApplyYaw(input.Look.x * freddy.mouseSensitivity);
                freddy.Look(pitchOnly, HasInputAuthority);
                freddy.Move(input.Move, Runner.DeltaTime);
                break;
        }
    }

    private void ApplyYaw(float deltaDegrees)
    {
        LookYaw = Mathf.Repeat(LookYaw + deltaDegrees, 360f);
        transform.rotation = Quaternion.Euler(0f, LookYaw, 0f);
    }

    private void UpdateVR(PlayerInputData input)
    {
        if (isUsingMonitor) return;

        if (HasStateAuthority)
        {
            HeadPosition = input.headPosition;
            HeadRotation = input.headRotation;
            Debug.Log(HeadPosition);

            LeftHandPosition = input.leftHandPosition;
            LeftHandRotation = input.leftHandRotation;

            RightHandPosition = input.rightHandPosition;
            RightHandRotation = input.rightHandRotation;

            UsingMotor = input.usingMotor;
            HandlebarRotation = input.handlebarLocalRotation;
        }


        if (input.usingMotor)
        {
            if (motorcycleController == null) return;
            if (!HasStateAuthority) return;
            if (GameManager.Instance.currentBattery > 0  || GameManager.Instance.State == GameState.Lobby)
            {
                 MotorcycleSpeed = motorcycleController.MoveMotorcycle(
                    Runner.DeltaTime,
                    input.handlebarLocalRotation,
                    MotorcycleSpeed
                );

                float motorPowerComsumptionCoef = -.05f;

                if (HasStateAuthority && Mathf.Abs(MotorcycleSpeed) > 0.01f && GameManager.Instance.State != GameState.Lobby)
                {
                    GameManager.Instance.AddBattery(Mathf.Abs(MotorcycleSpeed) * Runner.DeltaTime * motorPowerComsumptionCoef);
                }
            }
           
        }
        else
        {
            if (wheelchair == null) return;

            wheelchair.MoveWheelchair(input.wheelDistance, Runner.DeltaTime);
        }

        if (HasStateAuthority && !input.usingMotor)
        {
            VRModel wheelSettings = vrModel != null
                ? vrModel
                : prefabVR.GetComponent<VRModel>();

            if (wheelSettings != null)
            {
                WheelAngles += wheelSettings.DistanceToAngles(input.wheelDistance);
            }
        }
    }

    private unsafe void UpdateHandTracking(PlayerInputData input)
    {
        if (!HasStateAuthority) return;

        LeftHandVisible = input.leftHandVisible;
        RightHandVisible = input.rightHandVisible;

        LeftOrientPosition = input.leftOrientPosition;
        RightOrientPosition = input.rightOrientPosition;

        LeftOrientRotation = input.leftOrientRotation;
        RightOrientRotation = input.rightOrientRotation;

        for (int i = 0; i < PlayerInputData.MaxHandBones; i++)
        {
            LeftBones.Set(i, input.leftBones[i]);
            RightBones.Set(i, input.rightBones[i]);
        }
    }

    public override void Render()
    {
        if (HasInputAuthority && Device == DeviceType.VR && !hasEnemyRosterSelection && Asylum.Enemies.EnemySpawnSession.HasSelection)
            QueueEnemyRosterSelection();
        var game = GameManager.Instance;
        if (HasInputAuthority && Device == DeviceType.VR && hasEnemyRosterSelection && !enemyRosterSubmitted &&
            game != null && game.Object != null && game.Object.IsValid && game.Runner == Runner)
        {
            enemyRosterSubmitted = true;
            RPC_SubmitEnemyRoster(pendingEnemyRoster);
        }
        // The replicated vehicle mode is also available on observer instances.
        movementNoise.transport=UsingMotor ? Asylum.Enemies.PlayerTransport.ElectricScooter : Asylum.Enemies.PlayerTransport.Wheelchair;
        movementNoise.enabled=Device==DeviceType.VR && !isUsingMonitor;
        perceptionTarget.enabled=Device==DeviceType.VR;
        if (EnemyCaptured) perceptionTarget.alive=false;
        if(perceptionTarget.sightPoint==null && headAnchor!=null) perceptionTarget.sightPoint=headAnchor;
        if (HasInputAuthority || Device != DeviceType.VR) return;

        if (isUsingMonitor) return;

        if (headAnchor != null)
            headAnchor.SetPositionAndRotation(HeadPosition, HeadRotation);

        if (leftHandAnchor != null)
            leftHandAnchor.SetPositionAndRotation(LeftHandPosition, LeftHandRotation);

        if (rightHandAnchor != null)
            rightHandAnchor.SetPositionAndRotation(RightHandPosition, RightHandRotation);

        if (vrModel != null)
        {
            vrModel.SetModel(UsingMotor);

            if (UsingMotor)
                vrModel.UpdateMotor(HandlebarRotation);
            else
                vrModel.UpdateWheelchair(WheelAngles);
        }

        if (leftHandVisual != null)
            HandTrackingSync.Apply(leftHandVisual, LeftBones, LeftOrientPosition, LeftOrientRotation, LeftHandVisible);

        if (rightHandVisual != null)
            HandTrackingSync.Apply(rightHandVisual, RightBones, RightOrientPosition, RightOrientRotation, RightHandVisible);
    }

    public Quaternion GetHeadRotation()
    {
        return HeadRotation;
    }

    // ---- Glitch 背後擊殺（邏輯在 GlitchBackstabSkill.cs） ----

    // Glitch 端 → 主機：請求擊殺 victim（主機會重新檢查是否真的在背後）
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_RequestBackstab(PlayerInfo victim)
    {
        GlitchBackstabSkill.ServerHandleRequest(this, victim);
    }

    // 主機 → 所有人：在「被殺的人」身上呼叫，被殺的 VR 玩家那台會播放 jumpscare
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_PlayBackstab(PlayerInfo killer)
    {
        GlitchBackstabSkill.OnBackstab(this, killer);
    }

    // ---- Freddy 攻擊（邏輯在 FreddyAttackSkill.cs） ----

    // Freddy 端 → 主機：請求攻擊（主機檢查冷卻並做命中判定）
    // ---- Commander 彈射木偶（邏輯在 CommanderPuppetLaunchSkill.cs） ----

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_RequestPuppetLaunch(Vector3 dir)
    {
        CommanderPuppetLaunchSkill.ServerLaunch(this, dir);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_PlayPuppetLaunch(Vector3 endPoint, float duration)
    {
        CommanderPuppetLaunchSkill.PlayLaunch(this, endPoint, duration);
    }

    // 主機 → 所有人：在「被木偶打中的人」身上呼叫，那台 VR 播放木偶 jumpscare
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_PlayPuppetJumpscare(PlayerInfo commander)
    {
        CommanderPuppetLaunchSkill.OnPuppetJumpscare(this, commander);
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_RequestFreddyAttack()
    {
        if (FreddyAttackSkill.ServerTryAttack(this)) RPC_PlayFreddyAttack();
    }

    // 主機 → 所有人：播放這個 Freddy 的攻擊動畫
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_PlayFreddyAttack()
    {
        FreddyModelAnimator anim = GetComponentInChildren<FreddyModelAnimator>();
        if (anim != null) anim.PlayAttack();
    }

    // Commander 端 → 主機：地圖技能開 / 關（CommanderMapSkill 呼叫）
    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_SetMapSkill(NetworkBool on)
    {
        isUsingMapSkill = on;
    }

    // AI actors are local objects; transmit the attack pose instead of an invalid NetworkObject reference.
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_PlayAIGlitchBackstab(Vector3 position, Quaternion rotation)
    {
        GlitchBackstabSkill.OnAIBackstab(this, position, rotation);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_PlayAIFreddyCapture(Vector3 position, Quaternion rotation)
    {
        GlitchBackstabSkill.OnAIFreddyCapture(this, position, rotation);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_NotifyTrapDeath()
    {
        if (perceptionTarget == null) return;
        perceptionTarget.alive = false;
        try { perceptionTarget.onCaptured.Invoke(); }
        finally { if (perceptionTarget != null) perceptionTarget.alive = !EnemyCaptured; }
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    public void RPC_SubmitEnemyRoster(Asylum.Enemies.EnemyRosterData data)
    {
        var game = GameManager.Instance;
        if (Device == DeviceType.VR && game != null && game.Object != null && game.Object.IsValid && game.Runner == Runner)
            game.ConfigureEnemyRoster(data, Object.InputAuthority);
    }

    public void QueueEnemyRosterSelection()
    {
        if (Object == null || !Object.IsValid || !HasInputAuthority || Device != DeviceType.VR) return;
        pendingEnemyRoster = Asylum.Enemies.EnemySpawnSession.ToNetworkData();
        hasEnemyRosterSelection = true;
        enemyRosterSubmitted = false;
    }
}
