using UnityEngine;
using TMPro;

public class BatteryDiplayer : MonoBehaviour
{
    [SerializeField] private TMP_Text batteryText;

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Object == null || !gm.Object.IsValid) return;

        float percentage = gm.MaxBattery > 0f ? gm.currentBattery / gm.MaxBattery * 100f : 0f;
        batteryText.text = $"{percentage:F0}%";
    }
}