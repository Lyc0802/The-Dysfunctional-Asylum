using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class Glitch : MonoBehaviour
{
    [Header("視角（頭）")]
    public Transform cameraPivot;
    public float mouseSensitivity = 0.1f;
    public float minPitch = -60f;
    public float maxPitch = 60f;

    [Header("移動")]
    public float moveSpeed = 3f;
    public float gravity = -20f;            // 重力（往下），跟 Freddy 一樣

    [Header("漂浮晃動")]
    public float bobAmplitude = 0.05f;      // 上下晃動幅度
    public float bobFrequency = 0.8f;       // 每秒晃幾次

    private CharacterController controller;
    private float headYaw;
    private float pitch;
    private Vector3 pivotBasePos;
    private float verticalVelocity;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        pivotBasePos = cameraPivot != null ? cameraPivot.localPosition : Vector3.zero; // 多人時 cameraPivot 由 PlayerInfo.Spawned 之後才指定
        headYaw = transform.eulerAngles.y;   // 從場景擺放的方向開始
    }

    void Start()
    {
        LockCursor(true);
    }

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        if (kb != null && kb.escapeKey.wasPressedThisFrame) LockCursor(false);
        if (mouse != null && mouse.leftButton.wasPressedThisFrame) LockCursor(true);

        if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            Look(mouse.delta.ReadValue(), true);

        Vector2 moveInput = Vector2.zero;
        if (kb != null)
        {
            if (kb.wKey.isPressed) moveInput.y += 1f;
            if (kb.sKey.isPressed) moveInput.y -= 1f;
            if (kb.dKey.isPressed) moveInput.x += 1f;
            if (kb.aKey.isPressed) moveInput.x -= 1f;
        }

        Move(moveInput, Time.deltaTime);
        Hover();
    }

    public void Look(Vector2 delta, bool updateCamera)
    {
        Vector2 d = delta * mouseSensitivity;

        headYaw = transform.eulerAngles.y + d.x;
        transform.rotation = Quaternion.Euler(0f, headYaw, 0f);

        if (updateCamera && cameraPivot != null)
        {
            pitch = Mathf.Clamp(pitch - d.y, minPitch, maxPitch);
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }

    public void Move(Vector2 move, float dt)
    {
        Vector3 direction = transform.rotation * new Vector3(move.x, 0f, move.y);
        Vector3 velocity = Vector3.ClampMagnitude(direction, 1f) * moveSpeed * VentZones.SpeedMultiplier(transform.position); // 通風管裡減半

        // 重力（保持貼地；從高處會掉下來）
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * dt;
        velocity.y = verticalVelocity;

        controller.Move(velocity * dt);   
    }

    void Hover()
    {
        if (cameraPivot == null) return;
        float offset = Mathf.Sin(Time.time * bobFrequency * Mathf.PI * 2f) * bobAmplitude;
        cameraPivot.localPosition = pivotBasePos + Vector3.up * offset;
    }

    void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}