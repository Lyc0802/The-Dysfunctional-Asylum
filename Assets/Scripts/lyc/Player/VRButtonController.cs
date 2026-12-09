using UnityEngine;

public class VRButtonController : MonoBehaviour
{
    public GameObject[] buttons;
    public GameObject[] mButtons;


    public bool isActivated = false;
    public bool isMActivated = false;

    public void ToggleButtons()
    {
        isActivated = !isActivated;
        foreach(var b in buttons)
        {
            b.SetActive(isActivated);
        }
        isMActivated = false;
        foreach(var mb in mButtons)
        {
            mb.SetActive(isMActivated);
        }
    }

    public void ToggleMButtons()
    {
        if(!isActivated)return;

        isMActivated = !isMActivated;
        foreach(var mb in mButtons)
        {
            mb.SetActive(isMActivated);
        }
    }
}
