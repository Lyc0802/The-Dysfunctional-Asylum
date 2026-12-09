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

    private TMP_Text label;
    private Material originalMaterial, glowMaterial;
    private WinningMarqueeFrame frame;
    private float phase;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();
        originalMaterial = label.fontSharedMaterial;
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
