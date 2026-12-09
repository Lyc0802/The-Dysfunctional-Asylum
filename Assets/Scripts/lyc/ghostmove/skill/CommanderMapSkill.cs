using System.Collections.Generic;
using Fusion;
using Asylum.Enemies;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 指揮官（Commander）專屬技能：戰術地圖。和所有角色共用的原本小地圖（MinimapController）完全分開。
///  - 平常：大家（包含指揮官）都用原本的 MinimapController 小地圖，這支腳本不顯示任何東西。
///  - 只有本機玩家是 PC、角色為 Commander、且在 MainScene 時才能發動。
///  - 按技能鍵（預設 Q）開啟 / 關閉。開啟期間：
///     * 玩家不能移動也不能轉視角（RunnerPeerSettings 讀取 CommanderMapSkill.BlocksMovement，把送出的輸入歸零）
///     * 暫時隱藏原本的小地圖，畫面中央改顯示技能大地圖：
///        - 場景俯視圖（進場時掃描牆壁 / 地板畫成貼圖）與自己的位置（黃色箭頭）
///        - 每台監視器：亮著（MonitorManager.isUsed() 且為 currentMonitor）= 綠色光圈；關著 = 灰；損壞 = 橘
///        - 正在被使用的監視器所在房間：半透明綠色閃爍色塊
///          房間判定順序：EnemyRoomVolume（只比對水平 x/z）→ 包含該監視器的最小地板 → 監視器周圍方形範圍
///        - 其他怪物：PC 玩家 Glitch / Freddy，以及場景中的 AI 敵人（EnemyPatrolBrain）
///  - 關閉技能後恢復原本小地圖；可設定冷卻時間。
///  - 畫面左上角有技能圖示（Resources/Skill/CommanderMapScroll.png 卷軸圖）：
///    可用 = 原色、開啟中 = 金色光暈脈動、冷卻中 = 變暗並顯示倒數。
/// 執行期自動建立，不需要放進場景。
/// </summary>
public class CommanderMapSkill : MonoBehaviour
{
    private const string GameSceneName = "MainScene";

    [Header("Layout (pixels)")]
    [SerializeField] private float size = 240f;
    [SerializeField] private float margin = 20f;
    [SerializeField] private float borderThickness = 4f;

    [Header("View")]
    [Tooltip("小地圖顯示的範圍邊長（公尺），遊戲中可用 - / + 鍵調整")]
    [SerializeField] private float viewSizeMeters = 50f;
    [SerializeField] private float minViewSizeMeters = 15f;
    [SerializeField] private float maxViewSizeMeters = 150f;
    [Tooltip("按住縮放鍵時，每秒縮放的倍率")]
    [SerializeField] private float zoomSpeed = 1.8f;

    [Header("Excluded Areas")]
    [Tooltip("不畫進地圖的場景根物件名稱（例如起始大廳 floor），地圖範圍也不會把它算進去")]
    [SerializeField] private string[] excludedRootNames = { "floor", "Vent" }; // Vent：通風管在地圖外，不畫進地圖

    [Header("Skill (Commander only)")]
    [Tooltip("開關地圖技能的按鍵（原本小地圖用 M，所以這裡避開）")]
    [SerializeField] private Key skillKey = Key.Q;
    [Tooltip("技能冷卻（秒），從關閉地圖時開始計算；0 = 無冷卻")]
    [SerializeField] private float skillCooldown = 0f;

    [Header("Skill Icon (top-left)")]
    [SerializeField] private float iconSize = 96f;
    [SerializeField] private float iconMargin = 20f;
    [Tooltip("Resources 底下的圖示路徑（不含副檔名）")]
    [SerializeField] private string iconResourcePath = "Skill/CommanderMapScroll";

    [Header("Monsters (big map)")]
    [Tooltip("重新搜尋怪物物件的間隔（秒）")]
    [SerializeField] private float monsterRefreshInterval = 0.5f;
    [SerializeField] private Color glitchColor = new Color(0.75f, 0.45f, 1f, 1f);
    [SerializeField] private Color freddyPlayerColor = new Color(1f, 0.4f, 0.65f, 1f);
    [SerializeField] private Color aiEnemyColor = new Color(1f, 0.25f, 0.2f, 1f);
    [SerializeField] private Color playerArrowColor = new Color(1f, 0.9f, 0.2f, 1f);

    [Header("Big Map")]
    [Tooltip("大地圖邊長 = 螢幕較短邊 × 此比例")]
    [SerializeField] private float bigScreenRatio = 0.8f;
    [Tooltip("大地圖顯示的範圍邊長（公尺）")]
    [SerializeField] private float bigViewSizeMeters = 120f;
    [SerializeField] private float minBigViewSizeMeters = 30f;
    [SerializeField] private float maxBigViewSizeMeters = 600f;
    [Tooltip("開啟大地圖時，以整張地圖的中心為畫面中心並縮放到完整顯示（玩家箭頭在圖上移動）；關閉則維持以玩家為中心")]
    [SerializeField] private bool bigMapCenteredOnWorld = true;

    [Header("Monitor Markers")]
    [Tooltip("小地圖（非大地圖）也顯示監視器")]
    [SerializeField] private bool showMonitorsOnSmallMap = true;
    [Tooltip("小地圖上標記的縮放（大地圖為 1）")]
    [SerializeField] private float smallMarkerScale = 0.7f;
    [Tooltip("亮著的監視器跑出範圍時，貼在邊緣的內縮距離（像素）")]
    [SerializeField] private float edgePadding = 12f;
    [SerializeField] private Color monitorOffColor = new Color(0.55f, 0.6f, 0.65f, 0.85f);
    [SerializeField] private Color monitorLitColor = new Color(0.3f, 1f, 0.45f, 1f);
    [SerializeField] private Color monitorBrokenColor = new Color(1f, 0.55f, 0.1f, 1f);
    [Tooltip("貼圖解析度上限（像素）")]
    [SerializeField] private int maxTextureSize = 1024;
    [SerializeField] private float maxPixelsPerMeter = 4f;

    [Header("Room Highlight")]
    [Tooltip("有人在用監視器時，標示該監視器所在的房間")]
    [SerializeField] private bool highlightUsedRoom = true;
    [SerializeField] private Color usedRoomColor = new Color(0.3f, 1f, 0.45f, 0.35f);
    [Tooltip("找不到房間時，以監視器為中心標示的方形邊長（公尺）")]
    [SerializeField] private float fallbackRoomSize = 8f;
    [Tooltip("地板面積超過整張地圖的此比例就不當成單一房間")]
    [Range(0.05f, 1f)]
    [SerializeField] private float maxFloorRoomRatio = 0.35f;

    [Header("Classification")]
    [Tooltip("高度大於此值視為牆壁")]
    [SerializeField] private float wallMinHeight = 2.5f;
    [Tooltip("低矮且水平範圍大於此值視為地板")]
    [SerializeField] private float floorMinExtent = 6f;

    [Header("Colors")]
    [SerializeField] private Color voidColor = new Color(0.03f, 0.03f, 0.04f, 1f);
    [SerializeField] private Color floorColor = new Color(0.22f, 0.26f, 0.32f, 1f);
    [SerializeField] private Color propColor = new Color(0.38f, 0.38f, 0.42f, 1f);
    [SerializeField] private Color wallColor = new Color(0.85f, 0.88f, 0.92f, 1f);

    [Header("Style")]
    [SerializeField] private Color panelColor = new Color(0.07f, 0.06f, 0.05f, 0.93f);
    [Tooltip("指揮官地圖的主題色（金色，和卷軸圖示一致）")]
    [SerializeField] private Color accentColor = new Color(1f, 0.8f, 0.35f, 1f);
    [SerializeField] private Color textColor = new Color(0.94f, 0.92f, 0.88f, 0.95f);
    [SerializeField] private Color hintColor = new Color(0.7f, 0.66f, 0.6f, 0.9f);
    [Tooltip("開地圖時背景變暗的程度")]
    [SerializeField] private float bigMapDim = 0.6f;
    [SerializeField] private float cornerRadius = 16f;
    [SerializeField] private float padding = 10f;
    [SerializeField] private float headerHeight = 34f;
    [SerializeField] private float footerHeight = 44f;
    [Tooltip("右側資訊欄寬度（監視器 / 怪物清單放這裡，不蓋到地圖）")]
    [SerializeField] private float sidebarWidth = 230f;

    /// <summary>地圖技能開啟中：RunnerPeerSettings 會把移動 / 視角輸入歸零。</summary>
    public static bool BlocksMovement { get; private set; }

    private bool _sentMapSkill; // 最後一次同步出去的技能狀態

    private Canvas _canvas;
    private RectTransform _frame;
    private RectTransform _mapRoot;
    private RawImage _mapImage;
    private RectTransform _arrow;      // 箭頭（白色描邊，位置 / 旋轉都設在這個）
    private RectTransform _arrowInner; // 箭頭本體（黃色）
    private Image _dim;
    private Text _titleLabel;
    private Text _hintLabel;
    private Text _northLabel;
    private RectTransform _statusCard;
    private Texture2D _roundTexture;
    private Sprite _roundSprite;
    private float _mapPx;              // 地圖本身（正方形）的像素邊長
    private Text _scaleLabel;
    private Text _statusLabel;
    private Texture2D _mapTexture;
    private RawImage _roomImage;
    private Texture2D _roomTexture;
    private Color32[] _roomPixels;
    private readonly List<Vector2[]> _floorHulls = new List<Vector2[]>();
    private int _roomMonitorIndex = -1;
    private string _usedRoomName;
    private Texture2D _arrowTexture;
    private Texture2D _circleTexture;
    private Sprite _circleSprite;

    private readonly List<MonitorMarker> _markers = new List<MonitorMarker>();
    private readonly List<MonitorMarker> _monsterMarkers = new List<MonitorMarker>();
    private readonly List<PlayerInfo> _pcMonsters = new List<PlayerInfo>();
    private readonly List<EnemyPatrolBrain> _aiEnemies = new List<EnemyPatrolBrain>();
    private float _nextMonsterRefresh;
    private float _cooldownEnd;
    private RectTransform _iconRoot;
    private RawImage _iconImage;
    private Image _iconGlow;
    private Text _iconKeyLabel;
    private Text _iconCooldownLabel;
    private bool _isBig;
    private bool _layoutBig;
    private float _layoutFrameSize;
    private float _frameSize;

    private Transform _player;
    private Rect _worldRect; // x/z 範圍（以 x,y = 最小角，width/height = x/z 長度）

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<CommanderMapSkill>() != null) return;

        var go = new GameObject("CommanderMapSkill");
        DontDestroyOnLoad(go);
        go.AddComponent<CommanderMapSkill>();
    }

    private void LateUpdate()
    {
        PlayerInfo commander = FindLocalCommander();

        if (commander == null)
        {
            if (_canvas != null) Teardown();
            BlocksMovement = false;
            return;
        }

        _player = commander.transform;
        if (_canvas == null) Build();

        HandleInput();
        BlocksMovement = _isBig;

        // 同步給其他玩家（木偶手上的書會翻開）
        if (_sentMapSkill != _isBig)
        {
            _sentMapSkill = _isBig;
            commander.RPC_SetMapSkill(_isBig);
        }

        bool visible = _isBig;
        _frame.gameObject.SetActive(visible);
        if (_dim != null) _dim.gameObject.SetActive(visible);
        SetOriginalMinimapHidden(visible);
        UpdateHint();

        if (visible) UpdateMinimap();
    }

    private void OnDisable()
    {
        BlocksMovement = false;
    }

    private void OnDestroy()
    {
        Teardown();
    }

    // 只在 MainScene 已載入、本機是 PC 玩家、角色是 Commander 且玩家物件已生成時回傳
    private static PlayerInfo FindLocalCommander()
    {
        if (!SceneManager.GetSceneByName(GameSceneName).isLoaded) return null;

        NetworkManager nm = NetworkManager.Instance;
        if (nm == null || nm.LocalDeviceType != DeviceType.PC) return null;

        NetworkRunner runner = nm.Runner;
        if (runner == null || !runner.IsRunning) return null;

        if (!runner.TryGetPlayerObject(runner.LocalPlayer, out NetworkObject obj) || obj == null) return null;
        if (!obj.TryGetComponent(out PlayerInfo info)) return null;
        if (info.character != PCPlayerCharacter.Commander) return null;

        return info;
    }

    // ------------------------------------------------------------------ UI

    private void Build()
    {
        BuildMapTexture(SceneManager.GetSceneByName(GameSceneName));

        var canvasGo = new GameObject("CommanderMapCanvas");
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 200; // 蓋在原本小地圖（100）之上

        _circleTexture = CreateCircleTexture(64);
        _roundTexture = CreateRoundedTexture(64, 16);
        _roundSprite = Sprite.Create(_roundTexture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, new Vector4(16, 16, 16, 16));

        // 開地圖時整個畫面變暗
        var dimGo = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dimGo.transform.SetParent(canvasGo.transform, false);
        StretchFull((RectTransform)dimGo.transform, Vector2.zero, Vector2.zero);
        _dim = dimGo.GetComponent<Image>();
        _dim.color = new Color(0f, 0f, 0f, bigMapDim);
        _dim.raycastTarget = false;

        // 外框：金色細邊 + 深色圓角面板 + 陰影（畫面中央）
        var frameGo = new GameObject("Frame", typeof(RectTransform), typeof(Image), typeof(Shadow));
        frameGo.transform.SetParent(canvasGo.transform, false);
        _frame = (RectTransform)frameGo.transform;
        var frameImg = frameGo.GetComponent<Image>();
        SetupRounded(frameImg, cornerRadius);
        frameImg.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.7f);
        var shadow = frameGo.GetComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
        shadow.effectDistance = new Vector2(4f, -6f);

        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(frameGo.transform, false);
        StretchFull((RectTransform)panelGo.transform, new Vector2(2f, 2f), new Vector2(-2f, -2f));
        var panelImg = panelGo.GetComponent<Image>();
        SetupRounded(panelImg, cornerRadius - 2f);
        panelImg.color = panelColor;

        // 標題列：左「戰術地圖」，右顯示範圍
        _titleLabel = CreateText(panelGo.transform, "Title", 20, TextAnchor.MiddleLeft);
        _titleLabel.fontStyle = FontStyle.Bold;
        _titleLabel.color = accentColor;
        _titleLabel.text = "戰術地圖";
        var titleRt = _titleLabel.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 1f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.offsetMin = new Vector2(padding + 4f, -headerHeight);
        titleRt.offsetMax = new Vector2(-padding, 0f);

        _scaleLabel = CreateText(panelGo.transform, "ScaleLabel", 15, TextAnchor.MiddleRight);
        _scaleLabel.color = textColor;
        var scaleRt = _scaleLabel.rectTransform;
        scaleRt.anchorMin = new Vector2(0f, 1f);
        scaleRt.anchorMax = new Vector2(1f, 1f);
        scaleRt.pivot = new Vector2(0.5f, 1f);
        scaleRt.offsetMin = new Vector2(padding, -headerHeight);
        scaleRt.offsetMax = new Vector2(-padding - 4f, 0f);

        // 標題下的分隔線
        var lineGo = new GameObject("HeaderLine", typeof(RectTransform), typeof(Image));
        lineGo.transform.SetParent(panelGo.transform, false);
        var lineRt = (RectTransform)lineGo.transform;
        lineRt.anchorMin = new Vector2(0f, 1f);
        lineRt.anchorMax = new Vector2(1f, 1f);
        lineRt.pivot = new Vector2(0.5f, 0.5f);
        lineRt.offsetMin = new Vector2(padding, -headerHeight - 0.5f);
        lineRt.offsetMax = new Vector2(-padding, -headerHeight + 0.5f);
        var lineImg = lineGo.GetComponent<Image>();
        lineImg.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.35f);
        lineImg.raycastTarget = false;

        // 地圖區：圓角遮罩（Mask）裡放地圖貼圖
        var maskGo = new GameObject("MapMask", typeof(RectTransform), typeof(Image), typeof(Mask));
        maskGo.transform.SetParent(panelGo.transform, false);
        StretchFull((RectTransform)maskGo.transform, new Vector2(padding, footerHeight), new Vector2(-padding * 2f - sidebarWidth, -headerHeight - 6f));
        SetupRounded(maskGo.GetComponent<Image>(), Mathf.Max(2f, cornerRadius - padding));
        maskGo.GetComponent<Mask>().showMaskGraphic = false;

        // 地圖畫面（RectMask2D 讓超出範圍的標記被裁掉）
        var mapGo = new GameObject("Map", typeof(RectTransform), typeof(RawImage), typeof(RectMask2D));
        mapGo.transform.SetParent(maskGo.transform, false);
        var mapRt = (RectTransform)mapGo.transform;
        StretchFull(mapRt, Vector2.zero, Vector2.zero);
        _mapImage = mapGo.GetComponent<RawImage>();
        _mapImage.texture = _mapTexture;
        _mapImage.raycastTarget = false;
        _mapRoot = mapRt;

        // 使用中房間的高亮層（疊在地圖上，與地圖使用相同 uvRect）
        var roomGo = new GameObject("UsedRoomHighlight", typeof(RectTransform), typeof(RawImage));
        roomGo.transform.SetParent(mapGo.transform, false);
        StretchFull((RectTransform)roomGo.transform, Vector2.zero, Vector2.zero);
        _roomImage = roomGo.GetComponent<RawImage>();
        _roomImage.texture = _roomTexture;
        _roomImage.raycastTarget = false;
        _roomImage.enabled = false;
        _roomMonitorIndex = -1;

        // 玩家箭頭（白色描邊 + 黃色箭頭；依輪椅車身朝向旋轉）
        _arrowTexture = CreateArrowTexture(64);
        var arrowGo = new GameObject("PlayerArrow", typeof(RectTransform), typeof(RawImage));
        arrowGo.transform.SetParent(mapGo.transform, false);
        _arrow = (RectTransform)arrowGo.transform;
        _arrow.anchorMin = _arrow.anchorMax = _arrow.pivot = new Vector2(0.5f, 0.5f);
        _arrow.anchoredPosition = Vector2.zero;
        var outlineImg = arrowGo.GetComponent<RawImage>();
        outlineImg.texture = _arrowTexture;
        outlineImg.color = Color.white;
        outlineImg.raycastTarget = false;

        var innerGo = new GameObject("Inner", typeof(RectTransform), typeof(RawImage));
        innerGo.transform.SetParent(arrowGo.transform, false);
        _arrowInner = (RectTransform)innerGo.transform;
        _arrowInner.anchorMin = _arrowInner.anchorMax = _arrowInner.pivot = new Vector2(0.5f, 0.5f);
        _arrowInner.anchoredPosition = new Vector2(0f, -1f);
        var arrowImg = innerGo.GetComponent<RawImage>();
        arrowImg.texture = _arrowTexture;
        arrowImg.color = playerArrowColor;
        arrowImg.raycastTarget = false;

        // 北方標示
        _northLabel = CreateText(maskGo.transform, "North", 15, TextAnchor.UpperCenter);
        _northLabel.fontStyle = FontStyle.Bold;
        _northLabel.color = new Color(textColor.r, textColor.g, textColor.b, 0.8f);
        _northLabel.text = "N";
        var northRt = _northLabel.rectTransform;
        northRt.anchorMin = northRt.anchorMax = northRt.pivot = new Vector2(0.5f, 1f);
        northRt.anchoredPosition = new Vector2(0f, -4f);
        northRt.sizeDelta = new Vector2(24f, 20f);

        // 右側資訊欄（監視器 / 怪物清單）：在地圖旁邊，不會蓋到地圖
        var cardGo = new GameObject("StatusCard", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        cardGo.transform.SetParent(panelGo.transform, false);
        _statusCard = (RectTransform)cardGo.transform;
        _statusCard.anchorMin = new Vector2(1f, 0f);
        _statusCard.anchorMax = new Vector2(1f, 1f);
        _statusCard.pivot = new Vector2(1f, 1f);
        _statusCard.offsetMin = new Vector2(-padding - sidebarWidth, footerHeight);
        _statusCard.offsetMax = new Vector2(-padding, -headerHeight - 6f);
        var cardImg = cardGo.GetComponent<Image>();
        SetupRounded(cardImg, Mathf.Max(2f, cornerRadius - padding));
        cardImg.color = new Color(1f, 1f, 1f, 0.04f);
        var layout = cardGo.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(14, 12, 12, 12);
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        _statusLabel = CreateText(cardGo.transform, "MonitorStatus", 15, TextAnchor.UpperLeft);
        _statusLabel.color = textColor;
        _statusLabel.lineSpacing = 1.2f;
        _statusLabel.horizontalOverflow = HorizontalWrapMode.Wrap; // 太長自動換行，不超出資訊欄

        // 下方：圖例 + 按鍵提示
        _hintLabel = CreateText(panelGo.transform, "Hint", 13, TextAnchor.MiddleCenter);
        _hintLabel.color = hintColor;
        var hintRt = _hintLabel.rectTransform;
        hintRt.anchorMin = new Vector2(0f, 0f);
        hintRt.anchorMax = new Vector2(1f, 0f);
        hintRt.pivot = new Vector2(0.5f, 0f);
        hintRt.offsetMin = new Vector2(padding, 0f);
        hintRt.offsetMax = new Vector2(-padding, footerHeight);

        BuildSkillIcon(canvasGo.transform);

        _layoutBig = !_isBig; // 強制第一次套用版面
        _layoutFrameSize = -1f; // 重建 UI 後一定要重新套用尺寸（否則外框停在預設 100×100）
    }

    // 左上角技能圖示：卷軸貼圖 + 按鍵 + 冷卻秒數；開啟中有金色光暈
    private void BuildSkillIcon(Transform canvas)
    {
        var iconGo = new GameObject("SkillIcon", typeof(RectTransform));
        iconGo.transform.SetParent(canvas, false);
        _iconRoot = (RectTransform)iconGo.transform;
        _iconRoot.anchorMin = _iconRoot.anchorMax = _iconRoot.pivot = new Vector2(0f, 1f);
        _iconRoot.anchoredPosition = new Vector2(iconMargin, -iconMargin);
        _iconRoot.sizeDelta = new Vector2(iconSize, iconSize);

        _iconGlow = CreateCircle(_iconRoot, "Glow", iconSize * 1.35f);
        _iconGlow.color = new Color(1f, 0.85f, 0.3f, 0.5f);
        _iconGlow.enabled = false;

        var imgGo = new GameObject("Scroll", typeof(RectTransform), typeof(RawImage));
        imgGo.transform.SetParent(_iconRoot, false);
        var irt = (RectTransform)imgGo.transform;
        irt.anchorMin = Vector2.zero;
        irt.anchorMax = Vector2.one;
        irt.offsetMin = Vector2.zero;
        irt.offsetMax = Vector2.zero;
        _iconImage = imgGo.GetComponent<RawImage>();
        _iconImage.raycastTarget = false;

        Texture2D icon = Resources.Load<Texture2D>(iconResourcePath);
        if (icon != null)
            _iconImage.texture = icon;
        else
            Debug.LogWarning($"CommanderMapSkill：找不到技能圖示 Resources/{iconResourcePath}.png");

        _iconKeyLabel = CreateText(_iconRoot, "Key", 22, TextAnchor.LowerRight);
        StretchFull(_iconKeyLabel.rectTransform, new Vector2(0f, -4f), new Vector2(2f, 0f));
        _iconKeyLabel.fontStyle = FontStyle.Bold;
        _iconKeyLabel.text = skillKey.ToString();
        _iconKeyLabel.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);

        _iconCooldownLabel = CreateText(_iconRoot, "Cooldown", 30, TextAnchor.MiddleCenter);
        StretchFull(_iconCooldownLabel.rectTransform, Vector2.zero, Vector2.zero);
        _iconCooldownLabel.fontStyle = FontStyle.Bold;
        _iconCooldownLabel.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
        _iconCooldownLabel.gameObject.SetActive(false);
    }

    // 圓角（九宮格）：圓角半徑 = radius 像素
    private void SetupRounded(Image img, float radius)
    {
        img.sprite = _roundSprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 16f / Mathf.Max(1f, radius);
        img.raycastTarget = false;
    }

    private static void StretchFull(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    private static Text CreateText(Transform parent, string name, int fontSize, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = fontSize;
        t.alignment = anchor;
        t.color = new Color(1f, 1f, 1f, 0.9f);
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private void HandleInput()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb[skillKey].wasPressedThisFrame)
        {
            if (_isBig)
            {
                // 關閉技能，開始冷卻
                _isBig = false;
                _cooldownEnd = Time.unscaledTime + skillCooldown;
            }
            else if (Time.unscaledTime >= _cooldownEnd)
            {
                _isBig = true;

                // 開啟大地圖：縮放到整張地圖剛好完整顯示在畫面中央
                if (bigMapCenteredOnWorld)
                {
                    float fit = Mathf.Max(_worldRect.width, _worldRect.height) * 1.05f;
                    bigViewSizeMeters = Mathf.Clamp(fit, minBigViewSizeMeters, maxBigViewSizeMeters);
                }

                _nextMonsterRefresh = 0f; // 開啟時立刻重新搜尋怪物
            }
        }

        float dir = 0f;
        if (kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed) dir -= 1f;   // 放大（範圍縮小）
        if (kb.minusKey.isPressed || kb.numpadMinusKey.isPressed) dir += 1f;   // 縮小（範圍變大）
        if (dir == 0f) return;

        float factor = Mathf.Pow(zoomSpeed, dir * Time.unscaledDeltaTime);
        if (_isBig)
            bigViewSizeMeters = Mathf.Clamp(bigViewSizeMeters * factor, minBigViewSizeMeters, maxBigViewSizeMeters);
        else
            viewSizeMeters = Mathf.Clamp(viewSizeMeters * factor, minViewSizeMeters, maxViewSizeMeters);
    }

    // 技能開啟時暫時隱藏原本的小地圖（不修改 MinimapController，只切換它建立的 Canvas）
    private bool _originalHidden;

    private void SetOriginalMinimapHidden(bool hidden)
    {
        if (_originalHidden == hidden && !hidden) return;

        MinimapController original = FindFirstObjectByType<MinimapController>();
        if (original != null)
        {
            foreach (Canvas c in original.GetComponentsInChildren<Canvas>(true))
                c.gameObject.SetActive(!hidden);
        }

        _originalHidden = hidden;
    }

    // 圖示狀態：可用 = 原色；開啟中 = 金色光暈 + 輕微脈動；冷卻中 = 變暗 + 倒數秒數
    private void UpdateHint()
    {
        float remain = _cooldownEnd - Time.unscaledTime;
        bool cooling = !_isBig && remain > 0f;

        _iconGlow.enabled = _isBig;
        float pulse = _isBig ? 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 5f) : 1f;
        _iconRoot.localScale = Vector3.one * pulse;

        _iconImage.color = cooling ? new Color(0.35f, 0.35f, 0.35f, 1f) : Color.white;

        _iconCooldownLabel.gameObject.SetActive(cooling);
        if (cooling) _iconCooldownLabel.text = remain >= 1f ? $"{Mathf.CeilToInt(remain)}" : $"{remain:0.0}";
    }

    private void ApplyLayout()
    {
        // frameSize = 地圖（正方形）邊長；外框再加上邊距、標題列、提示列
        float frameSize;
        if (_isBig)
            frameSize = Mathf.Min(Screen.width * bigScreenRatio - sidebarWidth - padding * 3f,
                                  Screen.height * bigScreenRatio - headerHeight - footerHeight);
        else
            frameSize = size;

        if (_layoutBig == _isBig && Mathf.Approximately(_layoutFrameSize, frameSize)) return;

        _layoutBig = _isBig;
        _layoutFrameSize = frameSize;
        _frameSize = frameSize;
        _mapPx = frameSize;

        if (_isBig)
        {
            _frame.anchorMin = _frame.anchorMax = _frame.pivot = new Vector2(0.5f, 0.5f);
            _frame.anchoredPosition = Vector2.zero;
        }
        else
        {
            _frame.anchorMin = _frame.anchorMax = _frame.pivot = new Vector2(1f, 1f);
            _frame.anchoredPosition = new Vector2(-margin, -margin);
        }

        _frame.sizeDelta = new Vector2(frameSize + padding * 3f + sidebarWidth + 4f, frameSize + headerHeight + 6f + footerHeight + 4f);
        float arrowSize = _isBig ? 28f : 18f;
        _arrow.sizeDelta = new Vector2(arrowSize + 7f, arrowSize + 7f);
        _arrowInner.sizeDelta = new Vector2(arrowSize, arrowSize);
        _dim.enabled = _isBig;
        _statusCard.gameObject.SetActive(_isBig);

        string g = ColorUtility.ToHtmlStringRGB(glitchColor);
        string f = ColorUtility.ToHtmlStringRGB(freddyPlayerColor);
        string a = ColorUtility.ToHtmlStringRGB(aiEnemyColor);
        string lit = ColorUtility.ToHtmlStringRGB(monitorLitColor);
        string me = ColorUtility.ToHtmlStringRGB(playerArrowColor);
        _hintLabel.text =
            $"<color=#{me}>▲ 自己</color>   <color=#{lit}>● 使用中監視器</color>   <color=#{g}>● Glitch</color>   " +
            $"<color=#{f}>● Freddy</color>   <color=#{a}>● AI</color>\n[ - ] [ + ] 縮放   [ {skillKey} ] 關閉（開啟時無法移動）";
    }

    private void UpdateMinimap()
    {
        ApplyLayout();

        float view = _isBig ? bigViewSizeMeters : viewSizeMeters;
        _scaleLabel.text = _isBig ? $"顯示範圍 {view:0} 公尺" : "";

        Vector3 p = _player.position;

        // 視圖中心：大地圖可固定在整張地圖中心，否則跟隨玩家
        Vector3 center = (_isBig && bigMapCenteredOnWorld)
            ? new Vector3(_worldRect.center.x, p.y, _worldRect.center.y)
            : p;

        float u = (center.x - _worldRect.xMin) / _worldRect.width;
        float v = (center.z - _worldRect.yMin) / _worldRect.height;
        float halfU = view * 0.5f / _worldRect.width;
        float halfV = view * 0.5f / _worldRect.height;

        _mapImage.uvRect = new Rect(u - halfU, v - halfV, halfU * 2f, halfV * 2f);
        _roomImage.uvRect = _mapImage.uvRect;

        // 箭頭位置（視圖中心 = 玩家時在正中央）與面向：輪椅車身朝向（按 W 前進的方向），不受滑鼠轉頭影響
        float mapPx = _mapPx;
        Vector2 arrowPos = new Vector2(p.x - center.x, p.z - center.z) * (mapPx / view);
        float limit = mapPx * 0.5f;
        _arrow.anchoredPosition = arrowPos;
        _arrow.gameObject.SetActive(Mathf.Abs(arrowPos.x) <= limit && Mathf.Abs(arrowPos.y) <= limit);

        float yaw = _player.eulerAngles.y;
        _arrow.localRotation = Quaternion.Euler(0f, 0f, -yaw);

        UpdateMonitorMarkers(center, view);

        string monsters = UpdateMonsterMarkers(center, view);
        if (_isBig) _statusLabel.text += "\n\n" + monsters;

        // 玩家箭頭與文字永遠在最上層
        _arrow.SetAsLastSibling();
    }

    // ---------------------------------------------------------- Monitors

    private class MonitorMarker
    {
        public RectTransform root;
        public Image halo;
        public Image dot;
        public Text label;
    }

    private MonitorMarker CreateMarker(string objectName, string labelText)
    {
        var m = new MonitorMarker();

        var rootGo = new GameObject(objectName, typeof(RectTransform));
        rootGo.transform.SetParent(_mapRoot, false);
        m.root = (RectTransform)rootGo.transform;
        m.root.anchorMin = m.root.anchorMax = m.root.pivot = new Vector2(0.5f, 0.5f);
        m.root.sizeDelta = Vector2.zero;

        m.halo = CreateCircle(m.root, "Halo", 34f);
        m.dot = CreateCircle(m.root, "Dot", 18f);

        m.label = CreateText(m.root, "Label", 14, TextAnchor.LowerCenter);
        m.label.text = labelText;
        var lrt = m.label.rectTransform;
        lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(0.5f, 0f);
        lrt.anchoredPosition = new Vector2(0f, 11f);
        lrt.sizeDelta = new Vector2(40f, 20f);

        return m;
    }

    private Image CreateCircle(Transform parent, string name, float diameter)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(diameter, diameter);

        var img = go.GetComponent<Image>();
        if (_circleSprite == null)
        {
            _circleSprite = Sprite.Create(_circleTexture, new Rect(0, 0, _circleTexture.width, _circleTexture.height),
                new Vector2(0.5f, 0.5f), 100f);
        }

        img.sprite = _circleSprite;
        img.raycastTarget = false;
        return img;
    }

    private void UpdateMonitorMarkers(Vector3 viewCenter, float view)
    {
        MonitorManager mm = MonitorManager.Instance;
        bool ready = mm != null && mm.Object != null && mm.Object.IsValid && mm.monitors != null;
        int count = ready ? mm.monitors.Length : 0;

        // 目前亮著的監視器：isUsed()（有人在用）且 currentMonitor 指到的那台
        int litIndex = -1;
        if (ready && mm.isUsed())
        {
            int cur = mm.currentMonitor;
            if (cur >= 0 && cur < count && mm.monitors[cur] != null) litIndex = cur;
        }

        UpdateRoomHighlight(litIndex >= 0 ? mm.monitors[litIndex] : null, litIndex);

        if (!ready || (!_isBig && !showMonitorsOnSmallMap))
        {
            foreach (MonitorMarker m in _markers) m.root.gameObject.SetActive(false);

            if (_isBig) _statusLabel.text = "<color=#999999>監視器：沒有資料</color>";
            return;
        }

        while (_markers.Count < count)
        {
            int n = _markers.Count + 1;
            _markers.Add(CreateMarker($"Monitor_{n}", n.ToString()));
        }

        float mapPx = _mapPx;
        float pxPerMeter = mapPx / view;
        float half = mapPx * 0.5f;
        float edge = Mathf.Max(0f, half - edgePadding);
        float pulse = 1f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
        float markerScale = _isBig ? 1f : smallMarkerScale;

        var sb = new System.Text.StringBuilder();

        for (int i = 0; i < _markers.Count; i++)
        {
            MonitorMarker marker = _markers[i];
            Monitor monitor = i < count ? mm.monitors[i] : null;

            if (monitor == null)
            {
                marker.root.gameObject.SetActive(false);
                continue;
            }

            bool lit = i == litIndex;
            bool broken = mm.IsMonitorBroken(i);
            Color color = broken ? monitorBrokenColor : (lit ? monitorLitColor : monitorOffColor);

            Vector3 mp = monitor.transform.position;
            Vector2 pos = new Vector2(mp.x - viewCenter.x, mp.z - viewCenter.z) * pxPerMeter;
            bool inside = Mathf.Abs(pos.x) <= half && Mathf.Abs(pos.y) <= half;

            if (!inside && lit)
            {
                // 亮著的那台跑出範圍：貼在邊緣，讓玩家知道方向
                pos.x = Mathf.Clamp(pos.x, -edge, edge);
                pos.y = Mathf.Clamp(pos.y, -edge, edge);
                inside = true;
            }

            marker.root.gameObject.SetActive(inside);
            marker.root.anchoredPosition = pos;
            marker.root.localScale = Vector3.one * (lit ? markerScale * 1.2f : markerScale);

            marker.dot.color = color;
            marker.halo.enabled = lit;
            marker.halo.color = new Color(color.r, color.g, color.b, 0.4f);
            marker.halo.rectTransform.localScale = Vector3.one * pulse;
            marker.label.color = color;

            string hex = ColorUtility.ToHtmlStringRGB(color);
            string state;
            if (lit && broken) state = $"使用中（損壞 {mm.GetMonitorRemainingTime(i):0} 秒）";
            else if (lit) state = "使用中";
            else if (broken) state = $"損壞 {mm.GetMonitorRemainingTime(i):0} 秒";
            else state = "關閉";
            sb.AppendLine($"<color=#{hex}>● CAM {i + 1}: {state}</color>");
        }

        // 亮著的標記畫在其他監視器上面，玩家箭頭與文字再蓋在最上層
        if (litIndex >= 0 && litIndex < _markers.Count) _markers[litIndex].root.SetAsLastSibling();
        _arrow.SetAsLastSibling();

        string head = $"<b><color=#{ColorUtility.ToHtmlStringRGB(accentColor)}>監視器</color></b>";
        if (litIndex >= 0)
        {
            string litHex = ColorUtility.ToHtmlStringRGB(mm.IsMonitorBroken(litIndex) ? monitorBrokenColor : monitorLitColor);
            string room = string.IsNullOrEmpty(_usedRoomName) ? "" : $"（{_usedRoomName}）";
            _statusLabel.text = $"{head}\n<color=#{litHex}>使用中：CAM {litIndex + 1}{room}</color>\n{sb.ToString().TrimEnd()}";
        }
        else
        {
            _statusLabel.text = $"{head}\n<color=#888888>使用中：無</color>\n{sb.ToString().TrimEnd()}";
        }
    }

    // ---------------------------------------------------------- Monsters

    private void RefreshMonsterLists()
    {
        if (Time.unscaledTime < _nextMonsterRefresh) return;
        _nextMonsterRefresh = Time.unscaledTime + monsterRefreshInterval;

        // PC 玩家怪物：Glitch / Freddy（不含自己）
        _pcMonsters.Clear();
        foreach (PlayerInfo pi in FindObjectsByType<PlayerInfo>(FindObjectsSortMode.None))
        {
            if (pi == null || pi.Object == null || !pi.Object.IsValid || pi.HasInputAuthority) continue;
            if (pi.Device != DeviceType.PC) continue;
            if (pi.character == PCPlayerCharacter.Glitch || pi.character == PCPlayerCharacter.Freddy)
                _pcMonsters.Add(pi);
        }

        // 場景中的 AI 敵人
        _aiEnemies.Clear();
        foreach (EnemyPatrolBrain e in FindObjectsByType<EnemyPatrolBrain>(FindObjectsSortMode.None))
        {
            if (e != null && e.isActiveAndEnabled) _aiEnemies.Add(e);
        }
    }

    // 只在大地圖顯示怪物；回傳狀態清單用的文字
    private string UpdateMonsterMarkers(Vector3 viewCenter, float view)
    {
        if (!_isBig)
        {
            foreach (MonitorMarker m in _monsterMarkers) m.root.gameObject.SetActive(false);
            return "";
        }

        RefreshMonsterLists();

        int total = _pcMonsters.Count + _aiEnemies.Count;
        while (_monsterMarkers.Count < total)
        {
            MonitorMarker m = CreateMarker($"Monster_{_monsterMarkers.Count + 1}", "");
            m.halo.enabled = false;
            _monsterMarkers.Add(m);
        }

        float mapPx = _mapPx;
        float pxPerMeter = mapPx / view;
        float half = mapPx * 0.5f;

        int glitchCount = 0, freddyCount = 0, aiCount = 0;

        for (int i = 0; i < _monsterMarkers.Count; i++)
        {
            MonitorMarker marker = _monsterMarkers[i];
            Transform target = null;
            string label = "";
            Color color = aiEnemyColor;

            if (i < _pcMonsters.Count)
            {
                PlayerInfo pi = _pcMonsters[i];
                if (pi != null && pi.Object != null && pi.Object.IsValid)
                {
                    target = pi.transform;
                    bool isGlitch = pi.character == PCPlayerCharacter.Glitch;
                    label = isGlitch ? "Glitch" : "Freddy";
                    color = isGlitch ? glitchColor : freddyPlayerColor;
                    if (isGlitch) glitchCount++; else freddyCount++;
                }
            }
            else if (i < total)
            {
                EnemyPatrolBrain e = _aiEnemies[i - _pcMonsters.Count];
                if (e != null && e.isActiveAndEnabled)
                {
                    target = e.transform;
                    label = "AI";
                    aiCount++;
                }
            }

            if (target == null)
            {
                marker.root.gameObject.SetActive(false);
                continue;
            }

            Vector3 tp = target.position;
            Vector2 pos = new Vector2(tp.x - viewCenter.x, tp.z - viewCenter.z) * pxPerMeter;

            marker.root.gameObject.SetActive(Mathf.Abs(pos.x) <= half && Mathf.Abs(pos.y) <= half);
            marker.root.anchoredPosition = pos;
            marker.root.localScale = Vector3.one * 0.8f;
            marker.dot.color = color;
            marker.label.text = label;
            marker.label.color = color;
        }

        string g = ColorUtility.ToHtmlStringRGB(glitchColor);
        string f = ColorUtility.ToHtmlStringRGB(freddyPlayerColor);
        string a = ColorUtility.ToHtmlStringRGB(aiEnemyColor);
        return $"<b><color=#{ColorUtility.ToHtmlStringRGB(accentColor)}>怪物</color></b>\n<color=#{g}>Glitch {glitchCount}</color>   <color=#{f}>Freddy {freddyCount}</color>   <color=#{a}>AI {aiCount}</color>";
    }

    private void Teardown()
    {
        if (_canvas != null) Destroy(_canvas.gameObject);
        if (_mapTexture != null) Destroy(_mapTexture);
        if (_arrowTexture != null) Destroy(_arrowTexture);
        if (_circleSprite != null) Destroy(_circleSprite);
        if (_circleTexture != null) Destroy(_circleTexture);
        if (_roomTexture != null) Destroy(_roomTexture);
        if (_roundSprite != null) Destroy(_roundSprite);
        if (_roundTexture != null) Destroy(_roundTexture);
        _roundSprite = null;
        _roundTexture = null;
        _arrowInner = null;
        _dim = null;
        _titleLabel = null;
        _hintLabel = null;
        _northLabel = null;
        _statusCard = null;

        _circleSprite = null;
        _canvas = null;
        _frame = null;
        _mapRoot = null;
        _mapImage = null;
        _arrow = null;
        _scaleLabel = null;
        _statusLabel = null;
        _mapTexture = null;
        _arrowTexture = null;
        _circleTexture = null;
        _markers.Clear();
        _monsterMarkers.Clear();
        _pcMonsters.Clear();
        _aiEnemies.Clear();
        _iconRoot = null;
        _iconImage = null;
        _iconGlow = null;
        _iconKeyLabel = null;
        _iconCooldownLabel = null;
        BlocksMovement = false;
        if (_originalHidden) SetOriginalMinimapHidden(false);
        _roomImage = null;
        _roomTexture = null;
        _roomPixels = null;
        _floorHulls.Clear();
        _roomMonitorIndex = -1;
        _usedRoomName = null;
        _player = null;
        _isBig = false;
    }

    // ------------------------------------------------------------ Map bake

    private enum Kind { Floor, Prop, Wall }

    private struct Shape
    {
        public Kind kind;
        public Vector2[] hull; // 世界座標 (x, z) 凸包
    }

    private void BuildMapTexture(Scene scene)
    {
        var shapes = new List<Shape>();
        _floorHulls.Clear();
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (System.Array.IndexOf(excludedRootNames, root.name) >= 0) continue; // 起始大廳等不畫進地圖

            foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!mr.enabled) continue;
                // 略過玩家 / 網路生成的動態物件
                if (mr.GetComponentInParent<NetworkObject>() != null) continue;

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                Bounds wb = mr.bounds;
                Kind kind;
                if (wb.size.y >= wallMinHeight) kind = Kind.Wall;
                else if (Mathf.Max(wb.size.x, wb.size.z) >= floorMinExtent) kind = Kind.Floor;
                else kind = Kind.Prop;

                Vector2[] hull = ProjectedHull(mf.sharedMesh.bounds, mr.transform.localToWorldMatrix);
                if (hull.Length < 3) continue;

                // 只用牆壁與地板決定地圖範圍
                if (kind != Kind.Prop)
                {
                    foreach (Vector2 h in hull)
                    {
                        min = Vector2.Min(min, h);
                        max = Vector2.Max(max, h);
                    }
                }

                shapes.Add(new Shape { kind = kind, hull = hull });
                if (kind == Kind.Floor) _floorHulls.Add(hull);
            }
        }

        if (min.x > max.x)
        {
            // 場景裡沒有任何可畫的東西，給一個空地圖避免除以零
            min = new Vector2(-50f, -50f);
            max = new Vector2(50f, 50f);
        }

        float w = Mathf.Max(max.x - min.x, 1f);
        float h2 = Mathf.Max(max.y - min.y, 1f);
        float ppm = Mathf.Min(maxPixelsPerMeter, maxTextureSize / Mathf.Max(w, h2));
        int texW = Mathf.Clamp(Mathf.CeilToInt(w * ppm), 16, maxTextureSize);
        int texH = Mathf.Clamp(Mathf.CeilToInt(h2 * ppm), 16, maxTextureSize);

        _worldRect = new Rect(min.x, min.y, w, h2);

        var pixels = new Color32[texW * texH];
        var voidC = (Color32)voidColor;
        for (int i = 0; i < pixels.Length; i++) pixels[i] = voidC;

        // 繪製順序：地板 → 擺設 → 牆壁
        Rasterize(shapes, Kind.Floor, floorColor, pixels, texW, texH);
        Rasterize(shapes, Kind.Prop, propColor, pixels, texW, texH);
        Rasterize(shapes, Kind.Wall, wallColor, pixels, texW, texH);

        _mapTexture = new Texture2D(texW, texH, TextureFormat.RGBA32, false)
        {
            name = "MinimapTexture",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        _mapTexture.SetPixels32(pixels);
        _mapTexture.Apply();

        // 房間高亮層：同尺寸、預設全透明
        _roomPixels = new Color32[texW * texH];
        _roomTexture = new Texture2D(texW, texH, TextureFormat.RGBA32, false)
        {
            name = "MinimapUsedRoom",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        _roomTexture.SetPixels32(_roomPixels);
        _roomTexture.Apply();
    }

    private void Rasterize(List<Shape> shapes, Kind kind, Color color, Color32[] pixels, int texW, int texH)
    {
        Color32 c = color;

        foreach (Shape s in shapes)
        {
            if (s.kind != kind) continue;
            FillHull(s.hull, c, pixels, texW, texH);
        }
    }

    // 把世界座標 (x, z) 凸包填進貼圖像素
    private void FillHull(Vector2[] hull, Color32 c, Color32[] pixels, int texW, int texH)
    {
        int n = hull.Length;
        var pts = new Vector2[n];
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < n; i++)
        {
            pts[i] = new Vector2(
                (hull[i].x - _worldRect.xMin) / _worldRect.width * texW,
                (hull[i].y - _worldRect.yMin) / _worldRect.height * texH);
            minX = Mathf.Min(minX, pts[i].x);
            maxX = Mathf.Max(maxX, pts[i].x);
            minY = Mathf.Min(minY, pts[i].y);
            maxY = Mathf.Max(maxY, pts[i].y);
        }

        int x0 = Mathf.Max(0, Mathf.FloorToInt(minX));
        int x1 = Mathf.Min(texW - 1, Mathf.CeilToInt(maxX));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(minY));
        int y1 = Mathf.Min(texH - 1, Mathf.CeilToInt(maxY));

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                if (InsideConvex(pts, new Vector2(x + 0.5f, y + 0.5f)))
                    pixels[y * texW + x] = c;
            }
        }
    }

    // ------------------------------------------------------- Used room

    private void UpdateRoomHighlight(Monitor monitor, int index)
    {
        if (!highlightUsedRoom || monitor == null || _roomTexture == null)
        {
            _roomImage.enabled = false;
            _roomMonitorIndex = -1;
            _usedRoomName = null;
            return;
        }

        // 監視器位置固定，只有換台時才重畫
        if (_roomMonitorIndex != index)
        {
            _roomMonitorIndex = index;
            Vector2[] hull = FindRoomHull(monitor.transform.position, out _usedRoomName);

            var clear = new Color32(0, 0, 0, 0);
            for (int i = 0; i < _roomPixels.Length; i++) _roomPixels[i] = clear;
            FillHull(hull, usedRoomColor, _roomPixels, _roomTexture.width, _roomTexture.height);
            _roomTexture.SetPixels32(_roomPixels);
            _roomTexture.Apply();
        }

        _roomImage.enabled = true;
        float a = 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 3f);
        _roomImage.color = new Color(1f, 1f, 1f, a);
    }

    private Vector2[] FindRoomHull(Vector3 position, out string roomName)
    {
        Vector2 q = new Vector2(position.x, position.z);

        // 1. 場景裡的 EnemyRoomVolume（監視器多半裝在天花板，所以只比對 x/z）
        foreach (EnemyRoomVolume room in EnemyRoomVolume.Active)
        {
            if (room == null || room.bounds == null || !room.bounds.enabled) continue;

            BoxCollider b = room.bounds;
            Vector3 local = b.transform.InverseTransformPoint(position) - b.center;
            Vector3 half = b.size * 0.5f;
            if (Mathf.Abs(local.x) > half.x || Mathf.Abs(local.z) > half.z) continue;

            roomName = $"Room {room.roomId}";
            return ProjectedHull(new Bounds(b.center, b.size), b.transform.localToWorldMatrix);
        }

        // 2. 包含監視器的最小地板（太大的地板視為整層，不採用）
        float maxArea = _worldRect.width * _worldRect.height * maxFloorRoomRatio;
        Vector2[] best = null;
        float bestArea = float.MaxValue;
        foreach (Vector2[] hull in _floorHulls)
        {
            if (!InsideConvex(hull, q)) continue;
            float area = PolygonArea(hull);
            if (area > maxArea || area >= bestArea) continue;
            best = hull;
            bestArea = area;
        }

        if (best != null)
        {
            roomName = "floor area";
            return best;
        }

        // 3. 都找不到：監視器周圍方形
        roomName = "near monitor";
        float h = fallbackRoomSize * 0.5f;
        return new[]
        {
            new Vector2(q.x - h, q.y - h),
            new Vector2(q.x + h, q.y - h),
            new Vector2(q.x + h, q.y + h),
            new Vector2(q.x - h, q.y + h)
        };
    }

    private static float PolygonArea(Vector2[] poly)
    {
        float sum = 0f;
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 a = poly[i];
            Vector2 b = poly[(i + 1) % poly.Length];
            sum += a.x * b.y - b.x * a.y;
        }

        return Mathf.Abs(sum) * 0.5f;
    }

    // 凸多邊形（逆時針）內部測試
    private static bool InsideConvex(Vector2[] poly, Vector2 p)
    {
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 a = poly[i];
            Vector2 b = poly[(i + 1) % poly.Length];
            if ((b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) < 0f) return false;
        }

        return true;
    }

    // mesh 的 local bounds 八個角落轉世界座標後，取 xz 平面的凸包（逆時針）
    private static Vector2[] ProjectedHull(Bounds local, Matrix4x4 localToWorld)
    {
        var pts = new List<Vector2>(8);
        Vector3 c = local.center, e = local.extents;

        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = c + new Vector3(
                (i & 1) == 0 ? -e.x : e.x,
                (i & 2) == 0 ? -e.y : e.y,
                (i & 4) == 0 ? -e.z : e.z);
            Vector3 w = localToWorld.MultiplyPoint3x4(corner);
            pts.Add(new Vector2(w.x, w.z));
        }

        return ConvexHull(pts);
    }

    // Andrew monotone chain，輸出逆時針
    private static Vector2[] ConvexHull(List<Vector2> pts)
    {
        pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));

        var hull = new List<Vector2>(pts.Count * 2);

        for (int i = 0; i < pts.Count; i++)
        {
            while (hull.Count >= 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], pts[i]) <= 0f)
                hull.RemoveAt(hull.Count - 1);
            hull.Add(pts[i]);
        }

        int lower = hull.Count + 1;
        for (int i = pts.Count - 2; i >= 0; i--)
        {
            while (hull.Count >= lower && Cross(hull[hull.Count - 2], hull[hull.Count - 1], pts[i]) <= 0f)
                hull.RemoveAt(hull.Count - 1);
            hull.Add(pts[i]);
        }

        if (hull.Count > 1) hull.RemoveAt(hull.Count - 1);
        return hull.ToArray();
    }

    private static float Cross(Vector2 o, Vector2 a, Vector2 b)
    {
        return (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
    }

    // 白色圓形（邊緣柔化），透過 color 上色
    private static Texture2D CreateCircleTexture(int res)
    {
        var tex = new Texture2D(res, res, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[res * res];
        float r = res * 0.5f;
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                byte a = (byte)(Mathf.Clamp01((r - d) / 1.5f) * 255f);
                pixels[y * res + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    // 向上的三角形箭頭（白色，透過 color 上色）
    // 白色圓角方塊（邊緣柔化），給九宮格用：四角半徑 radius 像素
    private static Texture2D CreateRoundedTexture(int res, int radius)
    {
        var tex = new Texture2D(res, res, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[res * res];
        for (int y = 0; y < res; y++)
        {
            for (int x = 0; x < res; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float cx = Mathf.Clamp(px, radius, res - radius);
                float cy = Mathf.Clamp(py, radius, res - radius);
                float d = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                pixels[y * res + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateArrowTexture(int res)
    {
        var tex = new Texture2D(res, res, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[res * res];
        for (int y = 0; y < res; y++)
        {
            // 由下到上，寬度從 100% 線性縮到 0%
            float t = y / (float)(res - 1);
            float halfWidth = (1f - t) * 0.5f * res;
            for (int x = 0; x < res; x++)
            {
                bool inside = Mathf.Abs(x + 0.5f - res * 0.5f) <= halfWidth;
                pixels[y * res + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }
}
