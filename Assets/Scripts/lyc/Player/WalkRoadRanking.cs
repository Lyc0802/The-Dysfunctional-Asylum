using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WalkRoadRanking : MonoBehaviour
{
    [SerializeField] private WalkRoadRecord record;
    [SerializeField] private TMP_FontAsset font;
    [Header("Latest Finish Panel")]
    [SerializeField] private Vector2 latestPanelOffset = new Vector2(680f, 200f);
    private TMP_Text latestName, latestTime;
    private int displayedLatestRevision = -1;
    private TMP_Text rows;
    private TMP_Text times;
    private int displayedRevision = -1;

    private void Awake()
    {
        var panel = new GameObject("Ranking Canvas", typeof(RectTransform), typeof(Canvas));
        panel.layer = gameObject.layer;
        panel.transform.SetParent(transform, false);
        panel.transform.localScale = Vector3.one * 0.01f;
        var canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        ((RectTransform)panel.transform).sizeDelta = new Vector2(640f, 720f);
        var background = panel.AddComponent<Image>();
        background.color = new Color(0.015f, 0.035f, 0.065f, 0.96f);
        background.raycastTarget = false;
        AddText(panel.transform, "WALK ROAD  /  RANKING", new Vector2(0, 300), new Vector2(580, 60), 32,
            new Color(0.25f, 0.9f, 1f), TextAlignmentOptions.Center);
        AddText(panel.transform, "PERSONAL BEST  -  THIS SESSION", new Vector2(0, 250), new Vector2(580, 45), 20,
            new Color(1f, 0.75f, 0.3f), TextAlignmentOptions.Center);
        rows = AddText(panel.transform, "Waiting for finishers...", new Vector2(-85, -35), new Vector2(410, 510), 24,
            Color.white, TextAlignmentOptions.TopLeft);
        rows.richText = false;
        times = AddText(panel.transform, string.Empty, new Vector2(215, -35), new Vector2(150, 510), 24,
            new Color(1f, 0.8f, 0.4f), TextAlignmentOptions.TopRight);
        times.richText = false;
        AddText(panel.transform, "START > FINISH  |  FASTEST TIME WINS", new Vector2(0, -320), new Vector2(580, 35), 18,
            new Color(0.55f, 0.65f, 0.75f), TextAlignmentOptions.Center);
        var latestPanel = new GameObject("Latest Finish Panel", typeof(RectTransform), typeof(CanvasRenderer));
        latestPanel.layer = gameObject.layer;
        var latestRect = (RectTransform)latestPanel.transform;
        latestRect.SetParent(panel.transform, false);
        latestRect.anchoredPosition = latestPanelOffset;
        latestRect.sizeDelta = new Vector2(640f, 260f);
        var latestBackground = latestPanel.AddComponent<Image>();
        latestBackground.color = new Color(0.035f, 0.06f, 0.1f, 0.96f);
        latestBackground.raycastTarget = false;
        AddText(latestPanel.transform, "LATEST FINISH", new Vector2(0, 85), new Vector2(580, 50), 30,
            new Color(1f, 0.75f, 0.3f), TextAlignmentOptions.Center);
        latestName = AddText(latestPanel.transform, "Waiting for finishers...", new Vector2(0, 20), new Vector2(580, 50), 28,
            Color.white, TextAlignmentOptions.Center);
        latestName.richText = false;
        latestTime = AddText(latestPanel.transform, "-- s", new Vector2(0, -60), new Vector2(580, 80), 52,
            new Color(0.25f, 0.9f, 1f), TextAlignmentOptions.Center);
    }

    private TMP_Text AddText(Transform parent, string value, Vector2 position, Vector2 size, float fontSize,
        Color color, TextAlignmentOptions alignment)
    {
        var go = new GameObject("Ranking Text", typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        var text = go.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        text.text = value;
        return text;
    }

    private void Update()
    {
        if (record == null || record.Object == null || !record.Object.IsValid) return;
        if (displayedLatestRevision != record.LatestResultRevision)
        {
            displayedLatestRevision = record.LatestResultRevision;
            latestName.text = record.HasLatestResult ? record.LatestResult.Name.ToString() : "Waiting for finishers...";
            latestTime.text = record.HasLatestResult ? record.LatestResult.Seconds.ToString("0.000") + " s" : "-- s";
        }
        if (displayedRevision == record.WalkRoadRevision) return;
        displayedRevision = record.WalkRoadRevision;
        if (record.WalkRoadResultCount == 0) { rows.text = "Waiting for finishers..."; times.text = string.Empty; return; }
        var text = new StringBuilder();
        var seconds = new StringBuilder();
        for (int i = 0; i < record.WalkRoadResultCount; i++)
        {
            var result = record.WalkRoadResults[i];
            string name = result.Name.ToString();
            if (name.Length > 18) name = name.Substring(0, 17) + "…";
            text.AppendFormat("{0,2}.  {1}\n", i + 1, name);
            seconds.AppendFormat("{0:0.000} s\n", result.Seconds);
        }
        rows.text = text.ToString();
        times.text = seconds.ToString();
    }
}
