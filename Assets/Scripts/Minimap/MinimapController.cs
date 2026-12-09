using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 小地圖：進入 MainScene 且本機 PC 玩家生成後，在畫面右上角顯示俯視小地圖。
/// 地圖是在進場時掃描場景中的 Renderer，把牆壁 / 地板的俯視輪廓畫成一張貼圖，
/// 之後只依玩家位置移動顯示範圍（不需要額外相機，也不受場景光照影響）。
/// 完全自給自足（執行期自動建立），不需要修改任何既有腳本或場景。
/// 外觀：深色圓角面板 + 細強調色邊 + 陰影；上方標題與顯示範圍、下方按鍵提示；地圖上方標 N；
/// 大地圖時背景變暗；在通風管裡顯示提示文字。顏色 / 圓角 / 邊距都在 Inspector 的 Style 區調整。
/// </summary>
public class MinimapController : MonoBehaviour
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

    [Header("Big Map (press M)")]
    [Tooltip("大地圖邊長 = 螢幕較短邊 × 此比例")]
    [SerializeField] private float bigScreenRatio = 0.8f;
    [Tooltip("大地圖顯示的範圍邊長（公尺）")]
    [SerializeField] private float bigViewSizeMeters = 120f;
    [SerializeField] private float minBigViewSizeMeters = 30f;
    [SerializeField] private float maxBigViewSizeMeters = 600f;
    [Tooltip("開啟大地圖時，以整張地圖的中心為畫面中心並縮放到完整顯示（玩家箭頭在圖上移動）；關閉則維持以玩家為中心")]
    [SerializeField] private bool bigMapCenteredOnWorld = true;

    [Header("Monitor Markers")]
    [SerializeField] private Color monitorIdleColor = new Color(0.35f, 0.85f, 0.95f, 1f);
    [Tooltip("大地圖上通風管出入口的顏色")]
    [SerializeField] private Color ventColor = new Color(1f, 0.6f, 0.2f, 1f);
    [Tooltip("貼圖解析度上限（像素）")]
    [SerializeField] private int maxTextureSize = 1024;
    [SerializeField] private float maxPixelsPerMeter = 4f;

    [Header("Classification")]
    [Tooltip("高度大於此值視為牆壁")]
    [SerializeField] private float wallMinHeight = 2.5f;
    [Tooltip("低矮且水平範圍大於此值視為地板")]
    [SerializeField] private float floorMinExtent = 6f;

    [Header("Style")]
    [SerializeField] private Color panelColor = new Color(0.06f, 0.07f, 0.09f, 0.9f);
    [SerializeField] private Color accentColor = new Color(0.35f, 0.85f, 0.95f, 1f);
    [SerializeField] private Color textColor = new Color(0.9f, 0.93f, 0.96f, 0.95f);
    [SerializeField] private Color hintColor = new Color(0.6f, 0.66f, 0.72f, 0.9f);
    [SerializeField] private Color playerColor = new Color(1f, 0.3f, 0.25f, 1f);
    [Tooltip("開大地圖時背景變暗的程度")]
    [SerializeField] private float bigMapDim = 0.55f;
    [SerializeField] private float cornerRadius = 14f;
    [SerializeField] private float padding = 8f;
    [SerializeField] private float headerHeight = 24f;
    [SerializeField] private float footerHeight = 20f;

    [Header("Colors")]
    [SerializeField] private Color voidColor = new Color(0.03f, 0.03f, 0.04f, 1f);
    [SerializeField] private Color floorColor = new Color(0.22f, 0.26f, 0.32f, 1f);
    [SerializeField] private Color propColor = new Color(0.38f, 0.38f, 0.42f, 1f);
    [SerializeField] private Color wallColor = new Color(0.85f, 0.88f, 0.92f, 1f);

    private Canvas _canvas;
    private RectTransform _frame;
    private RectTransform _mapRoot;
    private RawImage _mapImage;
    private RectTransform _arrow;
    private Text _scaleLabel;   // 右上角：顯示範圍（公尺）
    private Text _statusLabel;
    private Text _titleLabel;   // 左上角：標題
    private Text _clockLabel;   // 標題列中間：遊戲時鐘（12AM → 6AM）
    private Text _hintLabel;    // 下方：按鍵提示
    private Text _ventLabel;    // 在通風管裡時的提示
    private Text _northLabel;   // 地圖上方的 N
    private Image _dim;         // 大地圖時的背景變暗
    private RectTransform _arrowOutline;
    private Texture2D _roundTexture;
    private Sprite _roundSprite;
    private float _mapPx;       // 地圖本身的像素寬度（小地圖是正方形）
    private float _mapPxW, _mapPxH; // 地圖區的像素寬 / 高（大地圖依迷宮長寬比，不是正方形）
    private float _layoutMapH;
    private bool _fitBig;       // 剛打開大地圖：讓整個迷宮剛好塞滿地圖
    private readonly List<MonitorMarker> _ventMarkers = new List<MonitorMarker>();
    private readonly List<Asylum.Enemies.EnemyPatrolPoint> _vents = new List<Asylum.Enemies.EnemyPatrolPoint>();
    private float _nextVentRefresh;
    private Texture2D _mapTexture;
    private Texture2D _arrowTexture;
    private Texture2D _circleTexture;
    private Sprite _circleSprite;

    private readonly List<MonitorMarker> _markers = new List<MonitorMarker>();
    private readonly List<Bounds> _ventBounds = new List<Bounds>();
    private bool _isBig;
    private bool _layoutBig;
    private float _layoutFrameSize;
    private float _frameSize;

    private Transform _player;
    private Rect _worldRect; // x/z 範圍（以 x,y = 最小角，width/height = x/z 長度）

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<MinimapController>() != null) return;

        var go = new GameObject("MinimapController");
        DontDestroyOnLoad(go);
        go.AddComponent<MinimapController>();
    }

    private void LateUpdate()
    {
        Transform player = FindLocalPlayer();

        if (player == null)
        {
            if (_canvas != null) Teardown();
            return;
        }

        _player = player;
        if (_canvas == null) Build();

        UpdateMinimap();
    }

    private void OnDestroy()
    {
        Teardown();
    }

    // 只在 MainScene 已載入、本機是 PC 玩家且玩家物件已生成時回傳玩家
    private static Transform FindLocalPlayer()
    {
        if (!SceneManager.GetSceneByName(GameSceneName).isLoaded) return null;

        NetworkManager nm = NetworkManager.Instance;
        if (nm == null || nm.LocalDeviceType != DeviceType.PC) return null;

        NetworkRunner runner = nm.Runner;
        if (runner == null || !runner.IsRunning) return null;

        if (!runner.TryGetPlayerObject(runner.LocalPlayer, out NetworkObject obj) || obj == null) return null;

        return obj.transform;
    }

    // ------------------------------------------------------------------ UI

    private void Build()
    {
        Scene scene = SceneManager.GetSceneByName(GameSceneName);
        BuildMapTexture(scene);
        CacheVentBounds(scene);

        var canvasGo = new GameObject("MinimapCanvas");
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 100;

        _circleTexture = CreateCircleTexture(64);
        _roundTexture = CreateRoundedTexture(64, 16);
        _roundSprite = Sprite.Create(_roundTexture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, new Vector4(16, 16, 16, 16));

        // 大地圖時整個畫面變暗（小地圖時關閉）
        var dimGo = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dimGo.transform.SetParent(canvasGo.transform, false);
        var dimRt = (RectTransform)dimGo.transform;
        dimRt.anchorMin = Vector2.zero;
        dimRt.anchorMax = Vector2.one;
        dimRt.offsetMin = dimRt.offsetMax = Vector2.zero;
        _dim = dimGo.GetComponent<Image>();
        _dim.color = new Color(0f, 0f, 0f, bigMapDim);
        _dim.raycastTarget = false;

        // 外框：細的強調色邊 + 深色圓角面板 + 陰影（小地圖在右上角；按 M 後移到畫面中央並放大）
        var frameGo = new GameObject("Frame", typeof(RectTransform), typeof(Image), typeof(Shadow));
        frameGo.transform.SetParent(canvasGo.transform, false);
        _frame = (RectTransform)frameGo.transform;
        var frameImg = frameGo.GetComponent<Image>();
        SetupRounded(frameImg, cornerRadius);
        frameImg.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.55f);
        var shadow = frameGo.GetComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
        shadow.effectDistance = new Vector2(3f, -4f);

        var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(frameGo.transform, false);
        var panelRt = (RectTransform)panelGo.transform;
        panelRt.anchorMin = Vector2.zero;
        panelRt.anchorMax = Vector2.one;
        panelRt.offsetMin = new Vector2(1.5f, 1.5f);
        panelRt.offsetMax = new Vector2(-1.5f, -1.5f);
        var panelImg = panelGo.GetComponent<Image>();
        SetupRounded(panelImg, cornerRadius - 1.5f);
        panelImg.color = panelColor;

        // 標題列：左「地圖」、右顯示範圍
        _titleLabel = CreateText(panelGo.transform, "Title", 13, TextAnchor.MiddleLeft);
        _titleLabel.fontStyle = FontStyle.Bold;
        _titleLabel.color = accentColor;
        _titleLabel.text = "地圖";
        var titleRt = _titleLabel.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 1f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.anchoredPosition = new Vector2(0f, 0f);
        titleRt.offsetMin = new Vector2(padding + 2f, -headerHeight);
        titleRt.offsetMax = new Vector2(-padding, 0f);

        // 遊戲時鐘（標題列正中間）：遊戲開始到人類獲勝 = 半夜 12 點到早上 6 點
        _clockLabel = CreateText(panelGo.transform, "Clock", 13, TextAnchor.MiddleCenter);
        _clockLabel.fontStyle = FontStyle.Bold;
        _clockLabel.color = textColor;
        var clockRt = _clockLabel.rectTransform;
        clockRt.anchorMin = new Vector2(0f, 1f);
        clockRt.anchorMax = new Vector2(1f, 1f);
        clockRt.pivot = new Vector2(0.5f, 1f);
        clockRt.offsetMin = new Vector2(padding, -headerHeight);
        clockRt.offsetMax = new Vector2(-padding, 0f);

        _scaleLabel = CreateText(panelGo.transform, "ScaleLabel", 12, TextAnchor.MiddleRight);
        _scaleLabel.color = textColor;
        var scaleRt = _scaleLabel.rectTransform;
        scaleRt.anchorMin = new Vector2(0f, 1f);
        scaleRt.anchorMax = new Vector2(1f, 1f);
        scaleRt.pivot = new Vector2(0.5f, 1f);
        scaleRt.offsetMin = new Vector2(padding, -headerHeight);
        scaleRt.offsetMax = new Vector2(-padding - 2f, 0f);

        // 地圖區：圓角遮罩（Mask）裡放地圖貼圖
        var maskGo = new GameObject("MapMask", typeof(RectTransform), typeof(Image), typeof(Mask));
        maskGo.transform.SetParent(panelGo.transform, false);
        var maskRt = (RectTransform)maskGo.transform;
        maskRt.anchorMin = Vector2.zero;
        maskRt.anchorMax = Vector2.one;
        maskRt.offsetMin = new Vector2(padding, footerHeight);
        maskRt.offsetMax = new Vector2(-padding, -headerHeight);
        var maskImg = maskGo.GetComponent<Image>();
        SetupRounded(maskImg, Mathf.Max(2f, cornerRadius - padding));
        maskGo.GetComponent<Mask>().showMaskGraphic = false;

        var mapGo = new GameObject("Map", typeof(RectTransform), typeof(RawImage), typeof(RectMask2D));
        mapGo.transform.SetParent(maskGo.transform, false);
        var mapRt = (RectTransform)mapGo.transform;
        mapRt.anchorMin = Vector2.zero;
        mapRt.anchorMax = Vector2.one;
        mapRt.offsetMin = mapRt.offsetMax = Vector2.zero;
        _mapImage = mapGo.GetComponent<RawImage>();
        _mapImage.texture = _mapTexture;
        _mapImage.raycastTarget = false;
        _mapRoot = mapRt;

        // 北方標示
        _northLabel = CreateText(maskGo.transform, "North", 12, TextAnchor.UpperCenter);
        _northLabel.fontStyle = FontStyle.Bold;
        _northLabel.color = new Color(textColor.r, textColor.g, textColor.b, 0.75f);
        _northLabel.text = "N";
        var northRt = _northLabel.rectTransform;
        northRt.anchorMin = northRt.anchorMax = northRt.pivot = new Vector2(0.5f, 1f);
        northRt.anchoredPosition = new Vector2(0f, -3f);
        northRt.sizeDelta = new Vector2(20f, 16f);

        // 通風管裡的提示
        _ventLabel = CreateText(maskGo.transform, "VentLabel", 13, TextAnchor.MiddleCenter);
        _ventLabel.color = hintColor;
        _ventLabel.text = "通風管內\n無法顯示地圖";
        var ventRt = _ventLabel.rectTransform;
        ventRt.anchorMin = Vector2.zero;
        ventRt.anchorMax = Vector2.one;
        ventRt.offsetMin = ventRt.offsetMax = Vector2.zero;
        _ventLabel.gameObject.SetActive(false);

        // 玩家箭頭（白色描邊 + 紅色箭頭；依車身朝向旋轉）
        _arrowTexture = CreateArrowTexture(64);
        var outlineGo = new GameObject("PlayerArrowOutline", typeof(RectTransform), typeof(RawImage));
        outlineGo.transform.SetParent(mapGo.transform, false);
        _arrowOutline = (RectTransform)outlineGo.transform;
        _arrowOutline.anchorMin = _arrowOutline.anchorMax = _arrowOutline.pivot = new Vector2(0.5f, 0.5f);
        var outlineImg = outlineGo.GetComponent<RawImage>();
        outlineImg.texture = _arrowTexture;
        outlineImg.color = Color.white;
        outlineImg.raycastTarget = false;

        var arrowGo = new GameObject("PlayerArrow", typeof(RectTransform), typeof(RawImage));
        arrowGo.transform.SetParent(outlineGo.transform, false);
        _arrow = (RectTransform)arrowGo.transform;
        _arrow.anchorMin = _arrow.anchorMax = _arrow.pivot = new Vector2(0.5f, 0.5f);
        _arrow.anchoredPosition = new Vector2(0f, -1f);
        var arrowImg = arrowGo.GetComponent<RawImage>();
        arrowImg.texture = _arrowTexture;
        arrowImg.color = playerColor;
        arrowImg.raycastTarget = false;

        // 監視器狀態清單（目前不顯示，保留）
        _statusLabel = CreateText(mapGo.transform, "MonitorStatus", 15, TextAnchor.UpperLeft);
        var statusRt = _statusLabel.rectTransform;
        statusRt.anchorMin = new Vector2(0f, 1f);
        statusRt.anchorMax = new Vector2(0f, 1f);
        statusRt.pivot = new Vector2(0f, 1f);
        statusRt.anchoredPosition = new Vector2(10f, -8f);
        statusRt.sizeDelta = new Vector2(260f, 160f);

        // 下方按鍵提示
        _hintLabel = CreateText(panelGo.transform, "Hint", 11, TextAnchor.MiddleCenter);
        _hintLabel.color = hintColor;
        var hintRt = _hintLabel.rectTransform;
        hintRt.anchorMin = new Vector2(0f, 0f);
        hintRt.anchorMax = new Vector2(1f, 0f);
        hintRt.pivot = new Vector2(0.5f, 0f);
        hintRt.offsetMin = new Vector2(padding, 0f);
        hintRt.offsetMax = new Vector2(-padding, footerHeight);

        _layoutBig = !_isBig; // 強制第一次套用版面
    }

    // 圓角（九宮格）：圓角半徑 = radius 像素
    private void SetupRounded(Image img, float radius)
    {
        img.sprite = _roundSprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 16f / Mathf.Max(1f, radius);
        img.raycastTarget = false;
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

        if (kb.mKey.wasPressedThisFrame)
        {
            _isBig = !_isBig;

            // 開啟大地圖：整個迷宮剛好塞滿地圖（套完版面後在 UpdateMinimap 算）
            if (_isBig && bigMapCenteredOnWorld) _fitBig = true;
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

    private void ApplyLayout()
    {
        // 地圖區的像素寬 / 高；外框再加上邊距、標題列、提示列
        float mapW, mapH;
        if (_isBig)
        {
            // 大地圖：依迷宮的長寬比，盡量放大到畫面裡
            float aspect = _worldRect.height > 0.01f ? _worldRect.width / _worldRect.height : 1f;
            float availW = Screen.width * 0.94f - padding * 2f - 3f;
            float availH = Screen.height * bigScreenRatio - headerHeight - footerHeight - 3f;
            mapW = Mathf.Min(availW, availH * aspect);
            mapH = mapW / aspect;
        }
        else
        {
            mapW = mapH = size;
        }
        float frameSize = mapW;

        if (_layoutBig == _isBig && Mathf.Approximately(_layoutFrameSize, frameSize) && Mathf.Approximately(_layoutMapH, mapH)) return;

        _layoutBig = _isBig;
        _layoutFrameSize = frameSize;
        _layoutMapH = mapH;
        _frameSize = frameSize;
        _mapPxW = mapW;
        _mapPxH = mapH;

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

        _mapPx = mapW;
        _frame.sizeDelta = new Vector2(mapW + padding * 2f + 3f, mapH + headerHeight + footerHeight + 3f);
        float arrowSize = _isBig ? 26f : 18f;
        _arrowOutline.sizeDelta = new Vector2(arrowSize + 6f, arrowSize + 6f);
        _arrow.sizeDelta = new Vector2(arrowSize, arrowSize);
        _dim.enabled = _isBig;
        _titleLabel.fontSize = _isBig ? 16 : 13;
        _clockLabel.fontSize = _isBig ? 18 : 14;
        _scaleLabel.fontSize = _isBig ? 14 : 12;
        _hintLabel.fontSize = _isBig ? 13 : 11;
        _hintLabel.text = _isBig
            ? $"<color=#{ColorUtility.ToHtmlStringRGB(monitorIdleColor)}>● 監視器</color>   <color=#{ColorUtility.ToHtmlStringRGB(ventColor)}>■ 通風管（入 / 出）</color>      [ - ] [ + ] 縮放   [ M ] 關閉"
            : "[ - ] [ + ] 縮放   [ M ] 大地圖";
        _statusLabel.gameObject.SetActive(false); // 不顯示監視器狀態清單
    }

    private void UpdateMinimap()
    {
        HandleInput();
        ApplyLayout();

        if (_fitBig && _mapPxH > 1f)
        {
            // 整個迷宮剛好塞滿地圖（留一點邊）
            float fit = Mathf.Max(_worldRect.width, _worldRect.height * _mapPxW / _mapPxH) * 1.04f;
            bigViewSizeMeters = Mathf.Clamp(fit, minBigViewSizeMeters, maxBigViewSizeMeters);
            _fitBig = false;
        }

        float view = _isBig ? bigViewSizeMeters : viewSizeMeters;     // 地圖寬度方向顯示的公尺數
        float ppm = _mapPxW / Mathf.Max(0.01f, view);                   // 每公尺幾像素（寬高一樣）
        float viewH = _mapPxH / ppm;                                    // 高度方向顯示的公尺數
        _scaleLabel.text = $"{view:0} m";
        UpdateClock();

        Vector3 p = _player.position;
        bool inVent = false;
        foreach (var bounds in _ventBounds)
            if (bounds.Contains(p)) { inVent = true; break; }
        _mapImage.texture = inVent ? null : _mapTexture;
        _mapImage.color = inVent ? voidColor : Color.white;
        _scaleLabel.enabled = !inVent;
        _northLabel.enabled = !inVent;
        _ventLabel.gameObject.SetActive(inVent);
        if (inVent)
        {
            // Keep the frame/Canvas alive; neither map mode may reveal content in a vent.
            _arrowOutline.gameObject.SetActive(false);
            _statusLabel.gameObject.SetActive(false);
            foreach (var marker in _markers) marker.root.gameObject.SetActive(false);
            foreach (var marker in _ventMarkers) marker.root.gameObject.SetActive(false);
            return;
        }

        // 視圖中心：大地圖可固定在整張地圖中心，否則跟隨玩家
        Vector3 center = (_isBig && bigMapCenteredOnWorld)
            ? new Vector3(_worldRect.center.x, p.y, _worldRect.center.y)
            : p;

        float u = (center.x - _worldRect.xMin) / _worldRect.width;
        float v = (center.z - _worldRect.yMin) / _worldRect.height;
        float halfU = view * 0.5f / _worldRect.width;
        float halfV = viewH * 0.5f / _worldRect.height;

        _mapImage.uvRect = new Rect(u - halfU, v - halfV, halfU * 2f, halfV * 2f);

        // 箭頭位置（視圖中心 = 玩家時在正中央）與面向：輪椅車身朝向（按 W 前進的方向），不受滑鼠轉頭影響
        Vector2 arrowPos = new Vector2(p.x - center.x, p.z - center.z) * ppm;
        _arrowOutline.anchoredPosition = arrowPos;
        _arrowOutline.gameObject.SetActive(Mathf.Abs(arrowPos.x) <= _mapPxW * 0.5f && Mathf.Abs(arrowPos.y) <= _mapPxH * 0.5f);

        float yaw = _player.eulerAngles.y;
        _arrowOutline.localRotation = Quaternion.Euler(0f, 0f, -yaw);

        UpdateMonitorMarkers(center, ppm);
        UpdateVentMarkers(center, ppm);
        _arrowOutline.SetAsLastSibling();
    }

    // 遊戲時鐘：一局 6 分鐘，每過 1 分鐘直接跳 1 小時（12 AM → 1 AM → … → 6 AM），5 點以後變亮黃色
    private void UpdateClock()
    {
        if (_clockLabel == null) return;
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Object == null || !gm.Object.IsValid || gm.State != GameState.InGame)
        {
            _clockLabel.text = "";
            return;
        }

        int hour = Mathf.Clamp(Mathf.FloorToInt(gm.InGameTime / 60f), 0, 6);
        _clockLabel.text = $"{(hour == 0 ? 12 : hour)} AM";
        _clockLabel.color = hour >= 5 ? new Color(1f, 0.85f, 0.4f, 1f) : textColor;
    }

    private void CacheVentBounds(Scene scene)
    {
        _ventBounds.Clear();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name != "Vent") continue;
            foreach (Transform pipe in root.transform)
            {
                Bounds bounds = default;
                bool found = false;
                foreach (var box in pipe.GetComponentsInChildren<BoxCollider>())
                {
                    // Static pipe walls/floors include the lower shaft; omit portal and trap shapes.
                    if (!box.enabled || box.isTrigger || box.GetComponentInParent<NetworkObject>() != null) continue;
                    if (found) bounds.Encapsulate(box.bounds);
                    else { bounds = box.bounds; found = true; }
                }
                if (found) _ventBounds.Add(bounds);
            }
        }
    }

    // ---------------------------------------------------------- Monitors

    private class MonitorMarker
    {
        public RectTransform root;
        public Image halo;
        public Image dot;
        public Text label;
    }

    private MonitorMarker CreateMarker(int index)
    {
        var m = new MonitorMarker();

        var rootGo = new GameObject($"Monitor_{index + 1}", typeof(RectTransform));
        rootGo.transform.SetParent(_mapRoot, false);
        m.root = (RectTransform)rootGo.transform;
        m.root.anchorMin = m.root.anchorMax = m.root.pivot = new Vector2(0.5f, 0.5f);
        m.root.sizeDelta = Vector2.zero;

        m.halo = CreateCircle(m.root, "Halo", 34f);
        m.dot = CreateCircle(m.root, "Dot", 18f);

        m.label = CreateText(m.root, "Label", 14, TextAnchor.LowerCenter);
        m.label.text = (index + 1).ToString();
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

    private void UpdateMonitorMarkers(Vector3 playerPos, float pxPerMeter)
    {
        MonitorManager mm = MonitorManager.Instance;
        bool ready = mm != null && mm.Object != null && mm.Object.IsValid && mm.monitors != null;
        int count = ready ? mm.monitors.Length : 0;

        // 小地圖模式不顯示，只在大地圖顯示
        if (!_isBig || !ready)
        {
            foreach (MonitorMarker m in _markers) m.root.gameObject.SetActive(false);

            return;
        }

        while (_markers.Count < count)
        {
            _markers.Add(CreateMarker(_markers.Count));
            _arrowOutline.SetAsLastSibling();
        }

        float halfW = _mapPxW * 0.5f + 20f;
        float halfH = _mapPxH * 0.5f + 20f;

        for (int i = 0; i < _markers.Count; i++)
        {
            MonitorMarker marker = _markers[i];
            Monitor monitor = i < count ? mm.monitors[i] : null;

            if (monitor == null)
            {
                marker.root.gameObject.SetActive(false);
                continue;
            }

            // 只顯示監視器位置，不透露是否使用中 / 損壞（那是 Commander 技能 CommanderMapSkill 的功能）
            Color color = monitorIdleColor;

            Vector3 mp = monitor.transform.position;
            Vector2 pos = new Vector2(mp.x - playerPos.x, mp.z - playerPos.z) * pxPerMeter;

            marker.root.gameObject.SetActive(Mathf.Abs(pos.x) <= halfW && Mathf.Abs(pos.y) <= halfH);
            marker.root.anchoredPosition = pos;

            marker.dot.color = color;
            marker.halo.enabled = false;
            marker.label.color = color;
        }
    }

    // ---------------------------------------------------------- Vents（大地圖上的通風管出入口，有編號）

    // 通風管編號 = 巡路點 id - 10（Point 11～15 → 通風管 1～5）；入口 = 地圖上的進入點，出口 = 出來的位置
    private void UpdateVentMarkers(Vector3 center, float pxPerMeter)
    {
        if (!_isBig)
        {
            foreach (MonitorMarker m in _ventMarkers) m.root.gameObject.SetActive(false);
            return;
        }

        if (Time.unscaledTime >= _nextVentRefresh)
        {
            _nextVentRefresh = Time.unscaledTime + 2f;
            _vents.Clear();
            foreach (var point in FindObjectsByType<Asylum.Enemies.EnemyPatrolPoint>(FindObjectsSortMode.None))
            {
                if (point == null || !point.IsVent || point.entrancePortal == null || point.exitPortal == null ||
                    point.exitPortal.destination == null) continue;
                _vents.Add(point);
            }
            _vents.Sort((a, b) => a.id.CompareTo(b.id));
        }

        while (_ventMarkers.Count < _vents.Count * 2)
        {
            var m = CreateMarker(_ventMarkers.Count);
            m.root.name = $"Vent_{_ventMarkers.Count}";
            m.dot.sprite = _roundSprite;      // 圓角方塊，和監視器的圓點區分
            m.dot.type = Image.Type.Sliced;
            m.dot.pixelsPerUnitMultiplier = 16f / 4f;
            m.dot.rectTransform.sizeDelta = new Vector2(16f, 16f);
            m.halo.enabled = false;
            m.label.fontStyle = FontStyle.Bold;
            m.label.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
            _ventMarkers.Add(m);
        }

        float halfW = _mapPxW * 0.5f + 20f;
        float halfH = _mapPxH * 0.5f + 20f;
        for (int i = 0; i < _ventMarkers.Count; i++)
        {
            MonitorMarker marker = _ventMarkers[i];
            int v = i / 2;
            bool exit = (i % 2) == 1;
            if (v >= _vents.Count || _vents[v] == null)
            {
                marker.root.gameObject.SetActive(false);
                continue;
            }

            var point = _vents[v];
            int number = point.id - 10;
            Vector3 wp = exit ? point.exitPortal.destination.position : point.entrancePortal.transform.position;
            Vector2 pos = new Vector2(wp.x - center.x, wp.z - center.z) * pxPerMeter;

            marker.root.gameObject.SetActive(Mathf.Abs(pos.x) <= halfW && Mathf.Abs(pos.y) <= halfH);
            marker.root.anchoredPosition = pos;
            marker.dot.color = exit ? new Color(ventColor.r, ventColor.g, ventColor.b, 0.55f) : ventColor; // 出口顏色淡一點
            marker.label.text = exit ? $"通{number}出" : $"通{number}入";
            marker.label.color = ventColor;
        }
    }

    private void Teardown()
    {
        if (_canvas != null) Destroy(_canvas.gameObject);
        if (_mapTexture != null) Destroy(_mapTexture);
        if (_arrowTexture != null) Destroy(_arrowTexture);
        if (_circleSprite != null) Destroy(_circleSprite);
        if (_circleTexture != null) Destroy(_circleTexture);
        if (_roundSprite != null) Destroy(_roundSprite);
        if (_roundTexture != null) Destroy(_roundTexture);

        _circleSprite = null;
        _roundSprite = null;
        _roundTexture = null;
        _titleLabel = null;
        _clockLabel = null;
        _hintLabel = null;
        _ventLabel = null;
        _northLabel = null;
        _dim = null;
        _arrowOutline = null;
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
        _ventMarkers.Clear();
        _vents.Clear();
        _ventBounds.Clear();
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

                // 只用牆壁與地板決定地圖範圍（細小的東西不算，例如通風口格柵，避免地圖範圍被撐大）
                if (kind != Kind.Prop && Mathf.Max(wb.size.x, wb.size.z) >= 1.5f)
                {
                    foreach (Vector2 h in hull)
                    {
                        min = Vector2.Min(min, h);
                        max = Vector2.Max(max, h);
                    }
                }

                shapes.Add(new Shape { kind = kind, hull = hull });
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
    }

    private void Rasterize(List<Shape> shapes, Kind kind, Color color, Color32[] pixels, int texW, int texH)
    {
        Color32 c = color;

        foreach (Shape s in shapes)
        {
            if (s.kind != kind) continue;

            // 轉成貼圖像素座標
            int n = s.hull.Length;
            var pts = new Vector2[n];
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                pts[i] = new Vector2(
                    (s.hull[i].x - _worldRect.xMin) / _worldRect.width * texW,
                    (s.hull[i].y - _worldRect.yMin) / _worldRect.height * texH);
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

    // 向上的三角形箭頭（白色，透過 color 上色）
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
