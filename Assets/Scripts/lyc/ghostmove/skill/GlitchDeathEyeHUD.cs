using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Glitch 玩家畫面上的死亡值眼睛（沿用 okk_test 的 DeathMeter + DeathEye）。
///  - 本機是 PC、角色為 Glitch、在 MainScene 時，在畫面中下方顯示 DeathEye：被監視器看越久眼睛睜越開、變紅，80% 以上會抖。
///  - 數值來自 PlayerInfo.sightDeathPercent（主機上的 GlitchSightDeath 計算後網路同步），這裡只負責顯示。
///  - 換成其他角色或離開遊戲就移除。
/// 執行期自動建立，不需要放進場景。
/// </summary>
public class GlitchDeathEyeHUD : MonoBehaviour
{
    private const string GameSceneName = "MainScene";

    [SerializeField] private Vector2 eyeSize = new Vector2(200f, 100f);
    [SerializeField] private float bottomMargin = 40f; // 離畫面底部的距離

    private GameObject _canvas;
    private DeathMeter _meter;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<GlitchDeathEyeHUD>() != null) return;

        var go = new GameObject("GlitchDeathEyeHUD");
        DontDestroyOnLoad(go);
        go.AddComponent<GlitchDeathEyeHUD>();
    }

    private void LateUpdate()
    {
        PlayerInfo glitch = FindLocalGlitch();
        if (glitch == null)
        {
            if (_canvas != null) Destroy(_canvas);
            _canvas = null;
            _meter = null;
            return;
        }

        if (_canvas == null) Build();

        // 把同步過來的死亡值（0～1）塞進 DeathMeter，DeathEye 會讀 meter.Percent 畫眼睛
        float percent = Mathf.Clamp01(glitch.sightDeathPercent);
        _canvas.SetActive(percent > 0.001f); // 死亡值 0% 時不顯示
        _meter.ResetDeath();
        _meter.AddDeath(percent * _meter.maxDeath);
    }

    private void Build()
    {
        _canvas = new GameObject("GlitchDeathEyeCanvas", typeof(Canvas), typeof(CanvasScaler));
        _canvas.transform.SetParent(transform, false);
        var canvas = _canvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;

        _meter = _canvas.AddComponent<DeathMeter>();
        _meter.testKey = false;     // 不要用 K 鍵測試
        _meter.isGaining = false;   // 數值由這支腳本直接設定
        _meter.recoverPerSecond = 0f;

        // 眼睛（先設定好位置大小，再加 DeathEye，抖動才會以正確位置為中心）
        var eyeGo = new GameObject("DeathEye", typeof(RectTransform), typeof(RawImage));
        eyeGo.transform.SetParent(_canvas.transform, false);
        var eyeRt = (RectTransform)eyeGo.transform;
        eyeRt.anchorMin = eyeRt.anchorMax = eyeRt.pivot = new Vector2(0.5f, 0f);
        eyeRt.anchoredPosition = new Vector2(0f, bottomMargin + 32f); // 百分比在眼睛下面
        eyeRt.sizeDelta = eyeSize;
        eyeGo.GetComponent<RawImage>().raycastTarget = false;

        // 百分比
        var textGo = new GameObject("Percent", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(_canvas.transform, false);
        var textRt = (RectTransform)textGo.transform;
        textRt.anchorMin = textRt.anchorMax = textRt.pivot = new Vector2(0.5f, 0f);
        textRt.anchoredPosition = new Vector2(0f, bottomMargin);
        textRt.sizeDelta = new Vector2(120f, 30f);
        var text = textGo.GetComponent<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 22f;
        text.raycastTarget = false;
        text.text = "0%";

        var eye = eyeGo.AddComponent<DeathEye>();
        eye.meter = _meter;
        eye.percentText = text;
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
}
