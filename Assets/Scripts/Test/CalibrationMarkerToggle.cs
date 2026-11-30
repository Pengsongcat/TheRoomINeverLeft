using UnityEngine;
using UnityEngine.InputSystem;

// Shows or hides this object's children (the floor calibration markers) with a key in Play Mode.
// Keep this object itself active; only the children are switched.
public class CalibrationMarkerToggle : MonoBehaviour
{
    [Tooltip("Key that shows/hides the markers in Play Mode.")]
    public Key toggleKey = Key.M;

    [Tooltip("Whether the markers are visible when Play Mode starts.")]
    public bool visibleOnStart = false;

    bool visible;

    void Start()
    {
        SetVisible(visibleOnStart);
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame)
            SetVisible(!visible);
    }

    public void SetVisible(bool value)
    {
        visible = value;
        foreach (Transform child in transform)
            child.gameObject.SetActive(value);
    }
}
