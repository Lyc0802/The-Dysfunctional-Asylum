
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

public class RunnerPeerSettings : MonoBehaviour
{
    public DeviceType Device { get; private set; }
    public string PlayerName { get; private set; }
    [Header("PC Setting")]
    private Vector2 mouseDelta = Vector2.zero;

    [Header("VR Setting")]
    private RigAnchor ra;


    void Update()
    {
        var mouse = Mouse.current;
        if (Device == DeviceType.PC && mouse != null && Cursor.lockState == CursorLockMode.Locked)
            mouseDelta += mouse.delta.ReadValue();
        else
            mouseDelta = Vector2.zero;
    }
    public void Initialize(DeviceType device, string playerName)
    {
        Device = device;
        PlayerName = playerName;
    }

    public void SetRigAnchor(RigAnchor ra)
    {
        this.ra = ra;
    }

    public void OnInput(NetworkRunner runner, NetworkInput input)
    {
        PlayerInputData data = new PlayerInputData();

        switch (Device)
        {
            case DeviceType.PC:
                ReadPCInput(ref data);
                break;

            case DeviceType.VR:
                ReadVRInput(ref data);
                break;
        }

        input.Set(data);
    }

    private void ReadPCInput(ref PlayerInputData data)
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.wKey.isPressed) data.Move.y += 1;
        if (Keyboard.current.sKey.isPressed) data.Move.y -= 1;
        if (Keyboard.current.aKey.isPressed) data.Move.x -= 1;
        if (Keyboard.current.dKey.isPressed) data.Move.x += 1;

        data.Move = data.Move.normalized;
        data.Look = Cursor.lockState == CursorLockMode.Locked ? mouseDelta : Vector2.zero;
        mouseDelta = Vector2.zero;

        // 指揮官地圖技能開啟中：不能移動也不能轉視角
        if (CommanderMapSkill.BlocksMovement)
        {
            data.Move = Vector2.zero;
            data.Look = Vector2.zero;
        }
    }

    private void ReadVRInput(ref PlayerInputData data)
    {
        if(ra != null) ra.ReadInput(ref data);
    }
}
