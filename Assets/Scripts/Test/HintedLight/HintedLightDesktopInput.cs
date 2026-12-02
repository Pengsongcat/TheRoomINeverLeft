using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class HintedLightDesktopInput : MonoBehaviour
{
    [SerializeField] Transform view;
    [SerializeField, Min(0f)] float moveSpeed = 1.35f;
    [SerializeField, Min(0f)] float mouseSensitivity = 0.13f;

    CharacterController controller;
    float pitch;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        pitch = Mathf.DeltaAngle(0f, view.localEulerAngles.x);
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard == null || mouse == null) return;

        if (keyboard.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
        if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
        if (Cursor.lockState != CursorLockMode.Locked) return;

        Vector2 look = mouse.delta.ReadValue() * mouseSensitivity;
        pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
        view.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        transform.Rotate(0f, look.x, 0f);

        Vector3 move = new(
            Axis(keyboard.dKey.isPressed, keyboard.aKey.isPressed),
            0f,
            Axis(keyboard.wKey.isPressed, keyboard.sKey.isPressed));
        controller.Move(transform.TransformDirection(Vector3.ClampMagnitude(move, 1f)) * (moveSpeed * Time.deltaTime));
    }

    void OnDisable() => Cursor.lockState = CursorLockMode.None;

    static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);
}
