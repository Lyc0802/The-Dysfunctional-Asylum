using UnityEngine;

public class VRButtonController : MonoBehaviour
{
    public GameObject[] buttons;
    public GameObject[] mButtons;
    [SerializeField] private GameObject vehicleSwitchButton;
    private bool usingMonitor;


    public bool isActivated = false;
    public bool isMActivated = false;

    private void Start()
    {
        ApplyVisibility();
    }

    public void ToggleButtons()
    {
        isActivated = !isActivated;
        ApplyVisibility();
    }

    public void ToggleMButtons()
    {
        // Kept for existing UnityEvents. A click is only a request; wait for approval.
        ApplyVisibility();
    }

    public void SetMonitorMode(bool active)
    {
        if (usingMonitor == active) return;
        usingMonitor = active;
        // Always expose the appropriate controls after entering or leaving a monitor.
        isActivated = true;
        ApplyVisibility();
    }

    private void ApplyVisibility()
    {
        isMActivated = isActivated && usingMonitor;
        if (buttons != null)
            foreach (var button in buttons)
                if (button != null) button.SetActive(isActivated);

        if (vehicleSwitchButton != null)
            vehicleSwitchButton.SetActive(isActivated && !usingMonitor);

        if (mButtons != null)
            foreach (var button in mButtons)
                if (button != null) button.SetActive(isMActivated);
    }
}
