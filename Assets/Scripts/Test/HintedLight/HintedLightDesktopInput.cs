using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class HintedLightDesktopInput : MonoBehaviour
{
    [SerializeField] Transform view;
    [SerializeField, Min(0f)] float moveSpeed = 1.35f;
    [SerializeField, Min(0f)] float mouseSensitivity = 0.13f;
    [Tooltip("Show the sound-reactive floor lights. Press L during playback to toggle them.")]
    [SerializeField] bool showSoundLights = true;

    CharacterController controller;
    SoundscapeFloorLight[] soundLights;
    bool appliedVisibility;
    float pitch;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        pitch = Mathf.DeltaAngle(0f, view.localEulerAngles.x);
        soundLights = FindObjectsByType<SoundscapeFloorLight>(FindObjectsSortMode.None);
        ApplySoundLightVisibility();
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.lKey.wasPressedThisFrame)
            showSoundLights = !showSoundLights;
        if (showSoundLights != appliedVisibility) ApplySoundLightVisibility();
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

    void ApplySoundLightVisibility()
    {
        foreach (var light in soundLights) light.gameObject.SetActive(showSoundLights);
        appliedVisibility = showSoundLights;
    }

    static int Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);
}
