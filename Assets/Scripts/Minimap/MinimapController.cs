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
    [SerializeField] private string[] excludedRootNames = { "floor" };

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
    [Tooltip("貼圖解析度上限（像素）")]
    [SerializeField] private int maxTextureSize = 1024;
    [SerializeField] private float maxPixelsPerMeter = 4f;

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

    private Canvas _canvas;
    private RectTransform _frame;
    private RectTransform _mapRoot;
    private RawImage _mapImage;
    private RectTransform _arrow;
    private Text _scaleLabel;
    private Text _statusLabel;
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

        // 外框（小地圖在右上角；按 M 後移到畫面中央並放大）
        var frameGo = new GameObject("Frame", typeof(RectTransform), typeof(Image));
        frameGo.transform.SetParent(canvasGo.transform, false);
        _frame = (RectTransform)frameGo.transform;
        var frameImg = frameGo.GetComponent<Image>();
        frameImg.color = new Color(1f, 1f, 1f, 0.9f);
        frameImg.raycastTarget = false;

        // 地圖畫面（RectMask2D 讓超出範圍的標記被裁掉）
        var mapGo = new GameObject("Map", typeof(RectTransform), typeof(RawImage), typeof(RectMask2D));
        mapGo.transform.SetParent(frameGo.transform, false);
        var mapRt = (RectTransform)mapGo.transform;
        mapRt.anchorMin = Vector2.zero;
        mapRt.anchorMax = Vector2.one;
        mapRt.offsetMin = new Vector2(borderThickness, borderThickness);
        mapRt.offsetMax = new Vector2(-borderThickness, -borderThickness);
        _mapImage = mapGo.GetComponent<RawImage>();
        _mapImage.texture = _mapTexture;
        _mapImage.raycastTarget = false;
        _mapRoot = mapRt;

        _circleTexture = CreateCircleTexture(64);

        // 玩家箭頭（固定在地圖中央，北方朝上，依玩家面向旋轉）
        _arrowTexture = CreateArrowTexture(64);
        var arrowGo = new GameObject("PlayerArrow", typeof(RectTransform), typeof(RawImage));
        arrowGo.transform.SetParent(mapGo.transform, false);
        _arrow = (RectTransform)arrowGo.transform;
        _arrow.anchorMin = _arrow.anchorMax = _arrow.pivot = new Vector2(0.5f, 0.5f);
        _arrow.anchoredPosition = Vector2.zero;
        var arrowImg = arrowGo.GetComponent<RawImage>();
        arrowImg.texture = _arrowTexture;
        arrowImg.color = new Color(1f, 0.25f, 0.2f, 1f);
        arrowImg.raycastTarget = false;

        // 監視器狀態清單（大地圖左上角）
        _statusLabel = CreateText(mapGo.transform, "MonitorStatus", 15, TextAnchor.UpperLeft);
        var statusRt = _statusLabel.rectTransform;
        statusRt.anchorMin = new Vector2(0f, 1f);
        statusRt.anchorMax = new Vector2(0f, 1f);
        statusRt.pivot = new Vector2(0f, 1f);
        statusRt.anchoredPosition = new Vector2(10f, -8f);
        statusRt.sizeDelta = new Vector2(260f, 160f);

        // 比例 / 操作提示（框外正下方）
        _scaleLabel = CreateText(frameGo.transform, "ScaleLabel", 14, TextAnchor.UpperRight);
        var labelRt = _scaleLabel.rectTransform;
        labelRt.anchorMin = new Vector2(0f, 0f);
        labelRt.anchorMax = new Vector2(1f, 0f);
        labelRt.pivot = new Vector2(0.5f, 1f);
        labelRt.anchoredPosition = new Vector2(0f, -2f);
        labelRt.sizeDelta = new Vector2(0f, 22f);

        _layoutBig = !_isBig; // 強制第一次套用版面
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

            // 開啟大地圖：縮放到整張地圖剛好完整顯示在畫面中央
            if (_isBig && bigMapCenteredOnWorld)
            {
                float fit = Mathf.Max(_worldRect.width, _worldRect.height) * 1.05f;
                bigViewSizeMeters = Mathf.Clamp(fit, minBigViewSizeMeters, maxBigViewSizeMeters);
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

    private void ApplyLayout()
    {
        float frameSize;
        if (_isBig)
            frameSize = Mathf.Min(Screen.width, Screen.height) * bigScreenRatio;
        else
            frameSize = size;

        if (_layoutBig == _isBig && Mathf.Approximately(_layoutFrameSize, frameSize)) return;

        _layoutBig = _isBig;
        _layoutFrameSize = frameSize;
        _frameSize = frameSize;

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

        _frame.sizeDelta = new Vector2(frameSize, frameSize);
        _arrow.sizeDelta = _isBig ? new Vector2(30f, 30f) : new Vector2(20f, 20f);
        _statusLabel.gameObject.SetActive(false); // 不顯示監視器狀態清單
    }

    private void UpdateMinimap()
    {
        HandleInput();
        ApplyLayout();

        float view = _isBig ? bigViewSizeMeters : viewSizeMeters;
        _scaleLabel.text = _isBig
            ? $"{view:0} m   [-] [+]   [M] close"
            : $"{view:0} m   [-] [+]   [M] big map";

        Vector3 p = _player.position;
        bool inVent = false;
        foreach (var bounds in _ventBounds)
            if (bounds.Contains(p)) { inVent = true; break; }
        _mapImage.texture = inVent ? null : _mapTexture;
        _mapImage.color = inVent ? voidColor : Color.white;
        _scaleLabel.enabled = !inVent;
        if (inVent)
        {
            // Keep the frame/Canvas alive; neither map mode may reveal content in a vent.
            _arrow.gameObject.SetActive(false);
            _statusLabel.gameObject.SetActive(false);
            foreach (var marker in _markers) marker.root.gameObject.SetActive(false);
            return;
        }

        // 視圖中心：大地圖可固定在整張地圖中心，否則跟隨玩家
        Vector3 center = (_isBig && bigMapCenteredOnWorld)
            ? new Vector3(_worldRect.center.x, p.y, _worldRect.center.y)
            : p;

        float u = (center.x - _worldRect.xMin) / _worldRect.width;
        float v = (center.z - _worldRect.yMin) / _worldRect.height;
        float halfU = view * 0.5f / _worldRect.width;
        float halfV = view * 0.5f / _worldRect.height;

        _mapImage.uvRect = new Rect(u - halfU, v - halfV, halfU * 2f, halfV * 2f);

        // 箭頭位置（視圖中心 = 玩家時在正中央）與面向：輪椅車身朝向（按 W 前進的方向），不受滑鼠轉頭影響
        float mapPx = _frameSize - borderThickness * 2f;
        Vector2 arrowPos = new Vector2(p.x - center.x, p.z - center.z) * (mapPx / view);
        float limit = mapPx * 0.5f;
        _arrow.anchoredPosition = arrowPos;
        _arrow.gameObject.SetActive(Mathf.Abs(arrowPos.x) <= limit && Mathf.Abs(arrowPos.y) <= limit);

        float yaw = _player.eulerAngles.y;
        _arrow.localRotation = Quaternion.Euler(0f, 0f, -yaw);

        UpdateMonitorMarkers(center, view);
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

    private void UpdateMonitorMarkers(Vector3 playerPos, float view)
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
            _arrow.SetAsLastSibling();
        }

        float mapPx = _frameSize - borderThickness * 2f;
        float pxPerMeter = mapPx / view;
        float half = mapPx * 0.5f + 20f;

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

            marker.root.gameObject.SetActive(Mathf.Abs(pos.x) <= half && Mathf.Abs(pos.y) <= half);
            marker.root.anchoredPosition = pos;

            marker.dot.color = color;
            marker.halo.enabled = false;
            marker.label.color = color;
        }
    }

    private void Teardown()
    {
        if (_canvas != null) Destroy(_canvas.gameObject);
        if (_mapTexture != null) Destroy(_mapTexture);
        if (_arrowTexture != null) Destroy(_arrowTexture);
        if (_circleSprite != null) Destroy(_circleSprite);
        if (_circleTexture != null) Destroy(_circleTexture);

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
