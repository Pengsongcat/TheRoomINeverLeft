using UnityEngine;

// The lamp sits above the visitor and lights its own aim point (a sound's object), brightest when the
// visitor faces it and dimmer behind them, like a lamp the visitor turns with their head.
// Put this on the FloorSpotLight lamp; whatever drives Level (e.g. SoundSpotLight) still decides when it is on.
[RequireComponent(typeof(FloorSpotLight))]
public class FacingLamp : MonoBehaviour
{
    [Tooltip("Tracked visitor position. Only its floor position is used.")]
    [SerializeField] Transform visitor;
    [Tooltip("Facing, horizontal part only. Desktop: the mouse-look view. Installation: the IMU heading.")]
    [SerializeField] Transform heading;
    [Tooltip("Lamp height above the floor (m).")]
    [SerializeField, Min(0.05f)] float height = 1f;
    [Tooltip("Within this angle (degrees) either side of the facing, the light is at full strength. Beyond it, it dims towards Back Level directly behind.")]
    [SerializeField, Range(0f, 180f)] float frontAngle = 40f;
    [Tooltip("Strength directly behind the visitor (0-1). 0 = dark behind, 1 = no facing effect.")]
    [SerializeField, Range(0f, 1f)] float backLevel = 0.3f;

    FloorSpotLight lamp;

    void Awake() => lamp = GetComponent<FloorSpotLight>();

    void LateUpdate()
    {
        float floorY = lamp.aimTarget.position.y;
        var feet = new Vector3(visitor.position.x, floorY, visitor.position.z);
        transform.position = feet + Vector3.up * height;

        Vector3 toAim = lamp.aimTarget.position - feet;
        Vector3 facing = Vector3.ProjectOnPlane(heading.forward, Vector3.up);
        float angle = Vector3.Angle(facing, toAim);
        float front = 1f - Mathf.SmoothStep(0f, 1f, (angle - frontAngle) / Mathf.Max(180f - frontAngle, 1f));
        lamp.dim = Mathf.Lerp(backLevel, 1f, front);
    }
}
