using UnityEngine;

public class HideRender : MonoBehaviour
{
    [ContextMenu("Hide All Renderers")]
    public void Hide()
    {
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            renderer.enabled = false;
    }

    [ContextMenu("Show All Renderers")]
    public void Show()
    {
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            renderer.enabled = true;
    }
}