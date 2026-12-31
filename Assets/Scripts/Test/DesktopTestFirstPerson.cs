using UnityEngine;
using UnityEngine.InputSystem;

// The visitor for testing without a headset (Visitor prefab): WASD to walk, Shift faster, mouse, Q and E to look
// around. Its trigger body starts the story's scenes. Desktop Test Mode builds one itself if the scene has none.
public sealed class DesktopTestFirstPerson : MonoBehaviour
{
    [Tooltip("The camera, at eye height.")]
    [SerializeField] Transform view;
    [Tooltip("Metres per second.")]
    [SerializeField, Min(0)] float speed = 1;
    [SerializeField] float sensitivity = 0.12f;
    [Tooltip("Degrees below level the view looks at the start.")]
    [SerializeField, Range(0, 85)] float lookDown = 27;
    [Tooltip("Side of the square room to walk in (metres). The desktop story panel sets its own room. 0: no walls.")]
    [SerializeField, Min(0)] float room = 5;
    Rigidbody body;
    float pitch;
    const float TurnSpeed = 70; // degrees per second
    const float WallDistance = 0.2f; // how near the body gets to a wall
    Vector3 eyes;
    bool fromAbove;
    bool captured;
    CursorLockMode previousLock;
    bool previousVisible;
    public float Room { get => room; set => room = value; }
    public Transform View => view;

    // The whole room from the ceiling instead of through the visitor's eyes.
    public bool FromAbove
    {
        get => fromAbove;
        set
        {
            if (value == fromAbove) return;
            if (value) eyes = view.localPosition;
            else view.localPosition = eyes;
            fromAbove = value;
            Look();
        }
    }

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        pitch = lookDown;
        if (view != null) Look();
    }

    public void Capture()
    {
        if (!captured)
        {
            previousLock = Cursor.lockState;
            previousVisible = Cursor.visible;
        }
        captured = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void Teleport(Vector3 spot)
    {
        spot.y = transform.position.y;
        if (body != null) body.position = spot;
        transform.position = spot;
    }

    public void Configure(Transform cameraTransform, Rigidbody playerBody, float moveSpeed, float mouseSensitivity)
    {
        pitch = room = 0;
        view = cameraTransform;
        body = playerBody;
        speed = moveSpeed;
        sensitivity = mouseSensitivity;
    }

    void Look()
    {
        if (fromAbove) view.SetPositionAndRotation(new Vector3(0, 9, 0), Quaternion.Euler(90, 0, 0));
        else view.localRotation = Quaternion.Euler(pitch, 0, 0);
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (!Application.isFocused || keyboard == null || view == null) return;
        if (keyboard.escapeKey.wasPressedThisFrame) ReleaseCursor();
        else if (mouse != null && mouse.leftButton.wasPressedThisFrame && !TRINL.Lighting.FlashlightPanel.MouseTaken)
        {
            Capture();
        }
        // Q and E turn left and right, also while the mouse is free.
        float turn = (keyboard.eKey.isPressed ? 1 : 0) - (keyboard.qKey.isPressed ? 1 : 0);
        if (turn != 0) transform.Rotate(0, turn * TurnSpeed * Mathf.Min(Time.deltaTime, 0.05f), 0);
        var movement = new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
            (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
        movement = Vector2.ClampMagnitude(movement, 1) * (keyboard.leftShiftKey.isPressed ? 2 : 1);
        Walk(movement * (speed * Mathf.Min(Time.deltaTime, 0.05f)));
        if (fromAbove) Look(); // stays above the middle while the visitor walks
        if (mouse == null || !captured || Cursor.lockState != CursorLockMode.Locked) return;
        var delta = mouse.delta.ReadValue() * sensitivity;
        transform.Rotate(0, delta.x, 0);
        pitch = Mathf.Clamp(pitch - delta.y, -85, 85);
        Look();
    }

    // By steps right and forward (metres), as far as the walls. Moves with every picture, so the view and the light stay smooth.
    public void Walk(Vector2 steps)
    {
        if (steps == Vector2.zero) return;
        var next = transform.position + transform.right * steps.x + transform.forward * steps.y;
        if (room > 0)
        {
            float edge = Mathf.Max(0, room / 2 - WallDistance);
            next.x = Mathf.Clamp(next.x, -edge, edge);
            next.z = Mathf.Clamp(next.z, -edge, edge);
        }
        transform.position = next;
    }

    void OnApplicationFocus(bool focused) { if (!focused) ReleaseCursor(); }
    void ReleaseCursor()
    {
        if (!captured) return;
        Cursor.lockState = previousLock;
        Cursor.visible = previousVisible;
        captured = false;
    }
    void OnDisable() => ReleaseCursor();
}
