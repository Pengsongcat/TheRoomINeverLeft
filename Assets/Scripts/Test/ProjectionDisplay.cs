using UnityEngine;

// Turns on the second monitor (the projector) in a built player, so a camera with Target Display = Display 2 shows there.
// The Unity Editor ignores this: show Display 2 in a Game view instead.
public class ProjectionDisplay : MonoBehaviour
{
    [Tooltip("Projector output width in pixels. Applied on Windows only; macOS uses the monitor's current resolution.")]
    public int width = 1920;

    [Tooltip("Projector output height in pixels. Applied on Windows only; macOS uses the monitor's current resolution.")]
    public int height = 1080;

    void OnEnable()
    {
        Display.onDisplaysUpdated += ActivateSecondDisplay;
        ActivateSecondDisplay();
    }

    void OnDisable()
    {
        Display.onDisplaysUpdated -= ActivateSecondDisplay;
    }

    void ActivateSecondDisplay()
    {
        if (Display.displays.Length < 2 || Display.displays[1].active)
            return;

#if UNITY_STANDALONE_WIN
        Display.displays[1].Activate(width, height, new RefreshRate { numerator = 60, denominator = 1 });
#else
        Display.displays[1].Activate();
#endif
        Debug.Log($"Projection output on display 2 ({Display.displays[1].systemWidth}x{Display.displays[1].systemHeight})");
    }
}
