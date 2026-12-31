using UnityEngine;

namespace TRINL.Lighting
{
    /// Holds the flashlight for a visitor who has none in the hand yet: it goes where the visitor goes and
    /// turns with them. Looking up or down never changes its tilt.
    /// Works with any visitor, also one that only appears when Play starts.
    [DefaultExecutionOrder(-40)] // before the shadows are drawn
    public sealed class FlashlightHand : MonoBehaviour
    {
        public FlashlightShadows shadows;
        [Tooltip("Whom it follows. Empty: the Visitor prefab if the scene has one, otherwise the main camera, such as the headset.")]
        public Transform head;
        [Tooltip("Above the floor, to the right of the head and in front of it (metres).")]
        public float height = 1.05f, right = .0107f, forward = -.232f;
        [Tooltip("How far it tilts down (degrees below level), wherever the visitor looks.")]
        [Range(0, 90)] public float down = 45.8f;
        [Tooltip("How much the hand moves with each step. 0: perfectly still.")]
        [Range(0, 2)] public float sway = 1;

        float yaw, moving, step;
        Vector3 before;
        Transform known;
        DesktopTestFirstPerson visitor;

        void OnEnable() => visitor = FindFirstObjectByType<DesktopTestFirstPerson>();

        void LateUpdate()
        {
            var eyes = head ? head : visitor ? visitor.transform : Camera.main ? Camera.main.transform : null;
            if (!eyes || !shadows || !shadows.flashlight) return;
            shadows.visitor = eyes;

            float dt = Mathf.Min(.05f, Time.deltaTime);
            Vector3 look = eyes.forward, at = new(eyes.position.x, 0, eyes.position.z);
            float flat = new Vector2(look.x, look.z).magnitude;
            float toYaw = flat > .02f ? Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg : yaw;
            float went = Vector3.Distance(at, before);
            before = at;
            if (eyes != known || went > 1) // a new visitor, or one put somewhere else
            {
                known = eyes;
                (yaw, went) = (toYaw, 0);
            }
            float follow = 1 - Mathf.Exp(-dt * 9); // the hand arrives a moment after the eyes
            yaw = Mathf.LerpAngle(yaw, toYaw, follow);

            moving = Mathf.Lerp(moving, dt > 0 && went / dt > .2f ? 1 : 0, 1 - Mathf.Exp(-dt * 5));
            step += dt * Mathf.PI * 2 * .85f;
            float side = sway * moving * Mathf.Sin(step), bob = sway * moving * Mathf.Abs(Mathf.Cos(step)), t = Time.time;
            float shakeX = sway * Shake(t, 3), shakeY = sway * Shake(t, 13);
            shadows.flashlight.SetPositionAndRotation(
                at + Quaternion.Euler(0, yaw, 0) * new Vector3(right + .014f * side, height + .014f * bob + .004f * shakeY, forward),
                Quaternion.Euler(down + .9f * bob + .7f * shakeY, yaw + 1.3f * side + .8f * shakeX, 0));
        }

        static float Shake(float t, float row) => (Mathf.PerlinNoise(t * 1.7f + 50.3f, row + 31.7f) * 2 - 1) * .75f + (Mathf.PerlinNoise(t * 5 + 50.3f, row + 35.7f) * 2 - 1) * .3f;
    }
}
