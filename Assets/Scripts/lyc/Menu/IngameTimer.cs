using UnityEngine;
using TMPro;

public class IngameTimer : MonoBehaviour
{
    [SerializeField] private TMP_Text timerText;

    private void Update()
    {
        var game = GameManager.Instance;
        if (timerText == null || game == null || game.Object == null || !game.Object.IsValid) return;

        float t = (60f - game.PreparationTimeRemaining) + game.InGameTime;
        int hour = (23 + Mathf.Max(0, Mathf.CeilToInt(t / 60f) - 1)) % 24;

        string period = hour >= 12 ? "PM" : "AM";
        int displayHour = hour % 12 == 0 ? 12 : hour % 12;

        timerText.text = $"{displayHour}{period}";
    }
}
