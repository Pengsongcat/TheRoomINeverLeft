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
    [Tooltip("Cone width (degrees) the pool starts from each time the light turns on. Match it to the hinted light so it seems to grow out of it.")]
    [SerializeField, Range(5f, 150f)] float startCone = 30f;
    [Tooltip("Seconds the pool takes, after the light turns on, to grow from Start Cone to full size, slide from Area to the feet and lean forward. 0 = at once.")]
    [SerializeField, Min(0f)] float growSeconds = 4f;
    [Tooltip("Optional: the light only works around this point, and grows out of it when it turns on. Leave empty for no limit.")]
    [SerializeField] Transform area;
    [Tooltip("Floor distance from Area (m) within which the light is at full strength.")]
    [SerializeField, Min(0f)] float areaRadius = 1f;
    [Tooltip("Extra distance (m) beyond Area Radius over which the light fades out completely.")]
    [SerializeField, Min(0.01f)] float areaFade = 0.5f;

    FloorSpotLight lamp;
    float floorY;
    float grown; // 0 = Start Cone, 1 = full size

    void Awake()
    {
        lamp = GetComponent<FloorSpotLight>();
        floorY = lamp.aimTarget.position.y;
        // A lamp already lit at start (always-on visitor lamp) begins at full size.
        grown = lamp.level > 0f ? 1f : 0f;
    }

    void LateUpdate()
    {
        var feet = new Vector3(visitor.position.x, floorY, visitor.position.z);
        Vector3 facing = Vector3.ProjectOnPlane(heading.forward, Vector3.up).normalized;
        if (lamp.level <= 0f) grown = 0f;
        else grown = growSeconds > 0f ? Mathf.Min(1f, grown + Time.deltaTime / growSeconds) : 1f;
        float grow = Mathf.SmoothStep(0f, 1f, grown);
        // While growing, the light slides from Area's centre (where the hinted light was) to the feet,
        // and its forward lean grows in, so it does not jump on arrival.
        Vector3 centre = feet;
        if (area) centre = Vector3.Lerp(new Vector3(area.position.x, floorY, area.position.z), feet, grow);
        transform.position = centre + Vector3.up * height;
        lamp.aimTarget.position = centre + facing * (aheadDistance * direction * grow);
        float fullCone = Mathf.Lerp(aroundCone, aheadCone, direction);
        lamp.coneAngle = Mathf.Lerp(startCone, fullCone, grow);
        if (area)
        {
            Vector3 offset = feet - area.position; offset.y = 0f;
            lamp.dim = 1f - Mathf.SmoothStep(0f, 1f, (offset.magnitude - areaRadius) / areaFade);
        }
    }
}
