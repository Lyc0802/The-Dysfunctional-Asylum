using TMPro;
using UnityEngine;

/// <summary>Shows the replicated preparation countdown in place of lobby controls.</summary>
public class PreparationUI : MonoBehaviour
{
    [SerializeField] private GameManager game;
    [SerializeField] private GameObject beginButton;
    [SerializeField] private EnemySetupMenu enemySetup;
    [SerializeField] private TMP_FontAsset font;
    private TMP_Text timer;
    private GameState? displayedState;
    private int displayedSeconds = -1;

    private void Start()
    {
        var go = new GameObject("Preparation Timer", typeof(RectTransform), typeof(CanvasRenderer));
        go.layer = gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(580f, 150f);
        timer = go.AddComponent<TextMeshProUGUI>();
        if (font != null) timer.font = font;
        timer.fontSize = 64f;
        timer.alignment = TextAlignmentOptions.Center;
        timer.color = new Color(0.25f, 0.9f, 1f);
        timer.raycastTarget = false;
        go.SetActive(false);
    }

    private void OnEnable() => displayedState = null;

    private void Update()
    {
        if (timer == null) return;
        bool valid = game != null && game.Object != null && game.Object.IsValid;
        GameState state = valid ? game.State : GameState.Lobby;
        if (displayedState != state)
        {
            bool lobby = state == GameState.Lobby;
            // Close any open modal / keypad before hiding its whole menu.
            if (enemySetup != null)
            {
                if (!lobby && enemySetup.gameObject.activeSelf) enemySetup.ShowSettings(false);
                enemySetup.gameObject.SetActive(lobby);
            }
            if (beginButton != null) beginButton.SetActive(lobby);
            timer.gameObject.SetActive(state == GameState.Preparation);
            displayedSeconds = -1;
            displayedState = state;
        }
        if (state != GameState.Preparation) return;
        int seconds = Mathf.CeilToInt(game.PreparationTimeRemaining);
        if (seconds == displayedSeconds) return;
        displayedSeconds = seconds;
        timer.text = "<size=40%>VR PREPARATION</size>\n" + seconds + "<size=50%> s</size>";
    }

    private void OnDisable()
    {
        if (timer != null) timer.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (timer != null) Destroy(timer.gameObject);
    }
}
