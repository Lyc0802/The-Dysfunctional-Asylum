using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Local-only neon lettering and a clockwise marquee; no extra network traffic.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TextMeshProUGUI))]
public class WinningTextEffect : MonoBehaviour
{
    [SerializeField] private Shader glowShader;
    [SerializeField, Min(0f)] private float animationSpeed = 1f;
    [SerializeField, Min(0f)] private float waveHeight = 1.5f;
    [SerializeField] private Color gold = new Color(1f, 0.64f, 0.12f);
    [SerializeField] private Color cyan = new Color(0.2f, 0.9f, 1f);

    [Header("Scrolling Messages")]
    [SerializeField, TextArea(1, 3)] private List<string> messages = new List<string> { "Hotel? Trivago!" };
    [SerializeField, Min(1f)] private float scrollSpeed = 100f;
    [SerializeField, Min(0f)] private float messageGapSeconds = 0.6f;

    private TMP_Text sourceLabel;
    private RectTransform viewport, scrollingRect;
    private string winningMessage;
    private int messageIndex = -1;
    private bool scrolling, showingWinner;
    private float gapRemaining;

    private TMP_Text label;
    private Material originalMaterial, glowMaterial;
    private WinningMarqueeFrame frame;
    private float phase;

    private void Awake()
    {
        sourceLabel = GetComponent<TMP_Text>();
        // Keep the scene reference and frame stationary; only this clipped child moves.
        var window = new GameObject("Message Viewport", typeof(RectTransform), typeof(RectMask2D));
        window.layer = gameObject.layer;
        viewport = (RectTransform)window.transform;
        viewport.SetParent(transform, false);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = Vector2.zero;
        var textObject = new GameObject("Scrolling Text", typeof(RectTransform), typeof(CanvasRenderer));
        textObject.layer = gameObject.layer;
        scrollingRect = (RectTransform)textObject.transform;
        scrollingRect.SetParent(viewport, false);
        scrollingRect.anchorMin = scrollingRect.anchorMax = new Vector2(0f, 0.5f);
        scrollingRect.pivot = new Vector2(0f, 0.5f);
        label = textObject.AddComponent<TextMeshProUGUI>();
        label.font = sourceLabel.font;
        label.fontSize = sourceLabel.fontSize;
        label.fontStyle = sourceLabel.fontStyle;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.richText = true;
        label.fontSharedMaterial = sourceLabel.fontSharedMaterial;
        label.text = string.Empty;
        sourceLabel.enabled = false;
        originalMaterial = sourceLabel.fontSharedMaterial;
        if (originalMaterial != null && glowShader != null)
        {
            glowMaterial = new Material(originalMaterial) { name = "Winning Text Glow (Instance)" };
            glowMaterial.shader = glowShader;
            glowMaterial.EnableKeyword("GLOW_ON");
            glowMaterial.SetColor("_GlowColor", new Color(gold.r, gold.g, gold.b, 0.7f));
            glowMaterial.SetFloat("_GlowOffset", 0.05f);
            glowMaterial.SetFloat("_GlowInner", 0.1f);
            glowMaterial.SetFloat("_GlowOuter", 0.35f);
            glowMaterial.SetFloat("_GlowPower", 0.65f);
            glowMaterial.SetFloat("_OutlineWidth", 0.12f);
            glowMaterial.SetColor("_OutlineColor", new Color(0.22f, 0.09f, 0.025f, 1f));
            label.fontSharedMaterial = glowMaterial;
            label.extraPadding = true;
            label.UpdateMeshPadding();
        }
        label.raycastTarget = false;
        var border = new GameObject("Victory Marquee", typeof(RectTransform), typeof(CanvasRenderer));
        border.layer = gameObject.layer;
        var rect = (RectTransform)border.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(-20f, -12f);
        rect.offsetMax = new Vector2(20f, 12f);
        frame = border.AddComponent<WinningMarqueeFrame>();
        frame.raycastTarget = false;
    }

    private void OnEnable()
    {
        if (label == null) label = GetComponent<TMP_Text>();
        label.OnPreRenderText += AnimateLetters;
    }

    private void LateUpdate()
    {
        UpdateScroll();
        bool visible = !string.IsNullOrWhiteSpace(label.text);
        if (frame != null)
        {
            frame.gameObject.SetActive(visible);
            if (visible) frame.Animate(Time.unscaledTime * animationSpeed, gold, cyan);
        }
        if (!visible) return;
        phase = Time.unscaledTime * animationSpeed;
        // Rebuild the original vertices before applying offsets: no accumulated drift.
        label.ForceMeshUpdate();
    }

    /// <summary>One replaceable slot, never an accumulating list of past winners.</summary>
    public void SetWinningTeam(WinningTeam winner)
    {
        string next = winner == WinningTeam.None ? null :
            "CONGRATULATIONS!  " + (winner == WinningTeam.PC ? "MONSTERS WIN!" : "GUARDS WIN!");
        if (winningMessage == next) return;
        winningMessage = next;
        if (label == null) return;
        // A newly received result gets the next pass immediately, replacing any old result.
        if (!string.IsNullOrEmpty(next))
        {
            messageIndex = messages.Count;
            BeginMessage(next, true);
        }
        else if (showingWinner)
        {
            scrolling = false;
            label.text = string.Empty;
            gapRemaining = 0f;
        }
    }

    private void UpdateScroll()
    {
        if (scrolling)
        {
            scrollingRect.anchoredPosition += Vector2.left * Mathf.Max(1f, scrollSpeed) * Time.unscaledDeltaTime;
            if (scrollingRect.anchoredPosition.x + scrollingRect.rect.width >= -20f) return;
            scrolling = false;
            label.text = string.Empty;
            gapRemaining = messageGapSeconds;
        }
        gapRemaining -= Time.unscaledDeltaTime;
        if (gapRemaining > 0f) return;
        int count = messages.Count + (string.IsNullOrEmpty(winningMessage) ? 0 : 1);
        for (int attempt = 0; attempt < count; attempt++)
        {
            messageIndex = (messageIndex + 1) % count;
            bool winner = messageIndex == messages.Count;
            string message = winner ? winningMessage : messages[messageIndex];
            if (string.IsNullOrWhiteSpace(message)) continue;
            BeginMessage(message, winner);
            return;
        }
    }

    private void BeginMessage(string message, bool winner)
    {
        label.text = message.Replace("\r", " ").Replace("\n", " ");
        float width = label.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity).x + 40f;
        scrollingRect.sizeDelta = new Vector2(width, viewport.rect.height);
        scrollingRect.anchoredPosition = new Vector2(viewport.rect.width + 20f, 0f);
        showingWinner = winner;
        scrolling = true;
    }

    private void AnimateLetters(TMP_TextInfo info)
    {
        float sweep = Mathf.Repeat(phase * 0.28f, 1f);
        for (int i = 0; i < info.characterCount; i++)
        {
            var character = info.characterInfo[i];
            if (!character.isVisible) continue;
            var mesh = info.meshInfo[character.materialReferenceIndex];
            float position = i / (float)Mathf.Max(1, info.characterCount - 1);
            float distance = Mathf.Abs(position - sweep);
            distance = Mathf.Min(distance, 1f - distance);
            float shine = Mathf.Pow(Mathf.Clamp01(1f - distance / 0.18f), 2f);
            float wave = Mathf.Sin(phase * 2f - position * 5f) * waveHeight;
            Color tint = Color.Lerp(gold, cyan, 0.5f + 0.5f * Mathf.Sin(position * 4f - phase));
            tint = Color.Lerp(tint, Color.white, shine * 0.95f);
            for (int corner = 0; corner < 4; corner++)
            {
                int vertex = character.vertexIndex + corner;
                mesh.vertices[vertex].y += wave;
                Color color = tint * (corner == 1 || corner == 2 ? 1f : 0.8f);
                color.a = mesh.colors32[vertex].a / 255f;
                mesh.colors32[vertex] = color;
            }
        }
    }

    private void OnDisable()
    {
        if (label != null)
        {
            label.OnPreRenderText -= AnimateLetters;
            label.SetVerticesDirty();
        }
        if (frame != null) frame.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (label != null && label.fontSharedMaterial == glowMaterial) label.fontSharedMaterial = originalMaterial;
        if (glowMaterial != null) Destroy(glowMaterial);
        if (frame != null) Destroy(frame.gameObject);
        if (viewport != null) Destroy(viewport.gameObject);
        if (sourceLabel != null) sourceLabel.enabled = true;
    }
}

// A single UI mesh for all lights, including their soft halos.
public class WinningMarqueeFrame : MaskableGraphic
{
    private float phase;
    private Color warm, cool;

    public void Animate(float time, Color gold, Color cyan)
    {
        phase = time;
        warm = gold;
        cool = cyan;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        float perimeter = 2f * (r.width + r.height);
        if (perimeter <= 0f) return;
        const int count = 52;
        for (int i = 0; i < count; i++)
        {
            float d = perimeter * i / count;
            Vector2 p;
            if (d < r.width) p = new Vector2(r.xMin + d, r.yMax);
            else if ((d -= r.width) < r.height) p = new Vector2(r.xMax, r.yMax - d);
            else if ((d -= r.height) < r.width) p = new Vector2(r.xMax - d, r.yMin);
            else p = new Vector2(r.xMin, r.yMin + d - r.width);
            float chase = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(i * Mathf.PI * 2f / 13f - phase * 4f), 4f);
            Color tint = Color.Lerp(warm, cool, 0.5f + 0.5f * Mathf.Sin(i * 0.15f - phase));
            Quad(vh, p, 9f, new Color(tint.r, tint.g, tint.b, 0.025f + chase * 0.08f));
            Quad(vh, p, 6f, new Color(tint.r, tint.g, tint.b, 0.05f + chase * 0.16f));
            tint = Color.Lerp(tint * 0.3f, Color.Lerp(tint, Color.white, 0.65f), chase);
            tint.a = 1f;
            Quad(vh, p, 2.5f, tint);
        }
    }

    private static void Quad(VertexHelper vh, Vector2 p, float radius, Color color)
    {
        int start = vh.currentVertCount;
        vh.AddVert(new Vector3(p.x - radius, p.y - radius, 0f), color, Vector2.zero);
        vh.AddVert(new Vector3(p.x - radius, p.y + radius, 0f), color, Vector2.zero);
        vh.AddVert(new Vector3(p.x + radius, p.y + radius, 0f), color, Vector2.zero);
        vh.AddVert(new Vector3(p.x + radius, p.y - radius, 0f), color, Vector2.zero);
        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start, start + 2, start + 3);
    }
}
