using UnityEngine;
using UnityEngine.InputSystem.UI;
using Oculus.Interaction;

public class InputModuleDeviceChecker : MonoBehaviour
{
    private RunnerPeerSettings settings;

    public bool IsVR => LocalDevice == DeviceType.VR;

    private DeviceType LocalDevice
    {
        get
        {
            // The menu already knows the local device while Fusion is still loading the scene.
            var network = NetworkManager.Instance;
            if (network != null) return network.LocalDeviceType;
            if (settings == null) settings = FindFirstObjectByType<RunnerPeerSettings>();
            return settings != null ? settings.Device : DeviceType.PC;
        }
    }

    public InputSystemUIInputModule inputSystemUIInputModule;
    public PointableCanvasModule pointableCanvasModule;

    private void Awake()
    {
        if (inputSystemUIInputModule == null) inputSystemUIInputModule = GetComponent<InputSystemUIInputModule>();
        if (pointableCanvasModule == null) pointableCanvasModule = GetComponent<PointableCanvasModule>();
        ApplyMode();
    }

    private void LateUpdate() => ApplyMode();

    private void ApplyMode()
    {
        bool vr = IsVR;
        // PointableCanvasModule's exclusive Start/UpdateModule can otherwise disable the PC module.
        if (pointableCanvasModule != null)
        {
            pointableCanvasModule.ExclusiveMode = vr;
            if (pointableCanvasModule.enabled != vr) pointableCanvasModule.enabled = vr;
        }
        if (inputSystemUIInputModule != null && inputSystemUIInputModule.enabled == vr)
            inputSystemUIInputModule.enabled = !vr;
    }
}
