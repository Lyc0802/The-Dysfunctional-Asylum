using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WalkRoadRanking : MonoBehaviour
{
    [SerializeField] private WalkRoadRecord record;
    [SerializeField] private TMP_FontAsset font;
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
        if (record == null || record.Object == null || !record.Object.IsValid || displayedRevision == record.WalkRoadRevision) return;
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
