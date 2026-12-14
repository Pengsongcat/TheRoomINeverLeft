using UnityEngine;

// The visitor carries the light: each frame the lamp sits above the visitor's feet, so hidden occluders
// around them throw shadows outward across the floor. Put this on the FloorSpotLight lamp.
// Direction blends from light all round the visitor (0) to a flashlight thrown along the facing (1).
// How far the light reaches is the lamp's Range.
[RequireComponent(typeof(FloorSpotLight))]
public class VisitorLamp : MonoBehaviour
{
    [Tooltip("Tracked visitor position. Only its floor position is used.")]
    [SerializeField] Transform visitor;
    [Tooltip("Facing, horizontal part only. Desktop: the mouse-look view. Installation: the IMU heading.")]
    [SerializeField] Transform heading;
    [Tooltip("Lamp height above the floor (m). Above an object's height its shadow has an end; below it the shadow runs on until the light fades.")]
    [SerializeField, Min(0.05f)] float height = 1f;
    [Tooltip("0 = light spreads evenly all round the visitor. 1 = a flashlight cone thrown along the facing. In between = all round, leaning forward.")]
    [SerializeField, Range(0f, 1f)] float direction = 0.3f;
    [Tooltip("Full cone width (degrees) at Direction 0.")]
    [SerializeField, Range(5f, 150f)] float aroundCone = 140f;
    [Tooltip("Full cone width (degrees) at Direction 1.")]
    [SerializeField, Range(5f, 150f)] float aheadCone = 70f;
    [Tooltip("How far ahead on the floor the cone is aimed at Direction 1 (m). Farther = flatter, longer beam.")]
    [SerializeField, Min(0.05f)] float aheadDistance = 1f;
    [Tooltip("Optional: the light only works around this point. Leave empty for no limit.")]
    [SerializeField] Transform area;
    [Tooltip("Floor distance from Area (m) within which the light is at full strength.")]
    [SerializeField, Min(0f)] float areaRadius = 1f;
    [Tooltip("Extra distance (m) beyond Area Radius over which the light fades out completely.")]
    [SerializeField, Min(0.01f)] float areaFade = 0.5f;

    FloorSpotLight lamp;
    float floorY;

    void Awake()
    {
        lamp = GetComponent<FloorSpotLight>();
        floorY = lamp.aimTarget.position.y;
    }

    void LateUpdate()
    {
        var feet = new Vector3(visitor.position.x, floorY, visitor.position.z);
        transform.position = feet + Vector3.up * height;
        Vector3 facing = Vector3.ProjectOnPlane(heading.forward, Vector3.up).normalized;
        lamp.aimTarget.position = feet + facing * (aheadDistance * direction);
        lamp.coneAngle = Mathf.Lerp(aroundCone, aheadCone, direction);
        if (area)
        {
            Vector3 offset = feet - area.position; offset.y = 0f;
            lamp.dim = 1f - Mathf.SmoothStep(0f, 1f, (offset.magnitude - areaRadius) / areaFade);
        }
    }
}
