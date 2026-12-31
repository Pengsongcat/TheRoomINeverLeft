using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace TRINL.Lighting
{
    /// Desktop walk through any flashlight scene: moves the visitor inside the real room, holds the flashlight
    /// and plays the scene's sound from the start. For testing without a headset.
    public sealed class ShadowVisitor : MonoBehaviour
    {
        public Transform eyes, flashlight;
        [Tooltip("The scene's time; its sound starts with the visit. May stay empty.")]
        public SceneClock clock;
        /// Timeline with the narration and the soundscape, or null.
        public PlayableDirector sound => clock ? clock.sound : null;
        [Tooltip("Size of the real walking area in metres.")]
        public float room = 5;
        public float eyeHeight = 1.62f, handHeight = 1.05f, walkSpeed = .9f;
        [Tooltip("How far to the right of and in front of the body the hand holds the flashlight (metres).")]
        public float handRight = .22f, handForward = .30f;
        [Tooltip("Degrees below level at the start.")]
        public float eyesDown = 27, flashlightDown = 19;

        float yaw, pitch, handYaw, handPitch, step, moving, frame;
        bool help = true, above;
        Vector3 startAt;
        /// Set while the mouse is on a panel, so a click there does not start looking around.
        [System.NonSerialized] public bool mouseTaken;

        void Start()
        {
            startAt = transform.position;
            yaw = handYaw = transform.eulerAngles.y;
            Restart();
        }

        public void Restart()
        {
            if (clock) clock.Set(0);
            if (!sound) return;
            sound.Stop();
            if (AkUnitySoundEngine.IsInitialized()) AkUnitySoundEngine.StopAll();
            BackToStart();
            sound.time = 0;
            sound.Play();
        }

        // A Move Track starts its object from wherever it is, so on a replay the runner would set off from where the
        // last run ended. The first call notes where everything the Timeline moves stands; later calls put it back.
        System.Collections.Generic.Dictionary<Transform, Vector3> starts;

        void BackToStart()
        {
            if (starts != null)
            {
                foreach (var s in starts) if (s.Key) s.Key.localPosition = s.Value;
                return;
            }
            starts = new System.Collections.Generic.Dictionary<Transform, Vector3>();
            foreach (var d in sound.transform.root.GetComponentsInChildren<PlayableDirector>(true)) // a scene's timeline runs others
            {
                if (!d.playableAsset) continue;
                foreach (var o in d.playableAsset.outputs)
                    if (o.sourceObject && d.GetGenericBinding(o.sourceObject) is Transform t) starts[t] = t.localPosition;
            }
        }

        void Update()
        {
            var k = Keyboard.current;
            var m = Mouse.current;
            var walk = Vector2.zero;
            float dt = Mathf.Min(.05f, Time.deltaTime);
            frame = Mathf.Lerp(frame, Time.unscaledDeltaTime, .05f);
            if (k != null)
            {
                float Axis(Key a, Key b) => (k[a].isPressed ? 1 : 0) - (k[b].isPressed ? 1 : 0);
                walk = Vector2.ClampMagnitude(new Vector2(Axis(Key.D, Key.A), Axis(Key.W, Key.S) + Axis(Key.UpArrow, Key.DownArrow)), 1);
                yaw += dt * 70 * (Axis(Key.E, Key.Q) + Axis(Key.RightArrow, Key.LeftArrow));
                if (k.leftShiftKey.isPressed) walk *= 1.8f;
                if (k.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
                if (k.hKey.wasPressedThisFrame) help = !help;
                if (k.tKey.wasPressedThisFrame) above = !above;
                if (k.rKey.wasPressedThisFrame) { transform.position = startAt; Restart(); }
            }
            if (m != null)
            {
                if (m.leftButton.wasPressedThisFrame && !mouseTaken) Cursor.lockState = CursorLockMode.Locked;
                if (Cursor.lockState == CursorLockMode.Locked || m.rightButton.isPressed)
                {
                    var d = m.delta.ReadValue();
                    yaw += d.x * .12f;
                    pitch = Mathf.Clamp(pitch + -d.y * .1f, -18, 45);
                }
            }
            Move(walk, dt);
        }

        // walk: right and forward, 1 is walking speed
        public void Move(Vector2 walk, float dt)
        {
            var p = transform.position + Quaternion.Euler(0, yaw, 0) * new Vector3(walk.x, 0, walk.y) * (walkSpeed * dt);
            float edge = room * .5f - .2f;
            transform.position = new Vector3(Mathf.Clamp(p.x, -edge, edge), 0, Mathf.Clamp(p.z, -edge, edge));

            moving = Mathf.MoveTowards(moving, walk.magnitude > .1f ? 1 : 0, dt * 2.5f);
            step += dt * Mathf.PI * 2 * .85f * Mathf.Max(1, walk.magnitude);
            float sway = moving * Mathf.Sin(step), bob = moving * Mathf.Abs(Mathf.Cos(step)), t = Time.time;
            float shakeX = .5f * Noise(t * 1.7f, 3) + .2f * Noise(t * 5, 7), shakeY = .5f * Noise(t * 1.9f, 13) + .2f * Noise(t * 5.5f, 17);
            float follow = 1 - Mathf.Exp(-dt * 9); // the hand arrives a moment after the eyes
            handYaw = Mathf.Lerp(handYaw, yaw, follow);
            handPitch = Mathf.Lerp(handPitch, pitch, follow);

            var turn = Quaternion.Euler(0, handYaw, 0);
            flashlight.position = transform.position + turn * new Vector3(handRight + .014f * sway, handHeight + .014f * bob + .004f * shakeY, handForward);
            flashlight.rotation = Quaternion.Euler(flashlightDown + handPitch + .9f * bob + .7f * shakeY, handYaw - 2 + 1.3f * sway + .8f * shakeX, 0);
            if (above) eyes.SetPositionAndRotation(new Vector3(0, 9, 0), Quaternion.Euler(90, 0, 0));
            else eyes.SetPositionAndRotation(transform.position + Quaternion.Euler(0, yaw, 0) * new Vector3(.008f * sway, eyeHeight + .012f * bob, 0), Quaternion.Euler(eyesDown + pitch, yaw, 0));
        }

        public void Look(float newYaw, float newPitch) { yaw = newYaw; pitch = newPitch; }

        static float Noise(float a, float b) => (Mathf.PerlinNoise(a + 50.3f, b + 31.7f) * 2 - 1) * 1.5f;

        void OnGUI()
        {
            if (!help) return;
            GUI.color = new Color(1, 1, 1, .55f);
            string time = clock ? $"{(int)clock.Now / 60}:{(int)clock.Now % 60:00}" : "-";
            GUI.Label(new Rect(16, 12, 900, 60), $"Click, then move the mouse to look    WASD walk    R start again    T from above    F flashlight    Esc free the mouse    H hide\nTime {time}    {1 / Mathf.Max(frame, .001f):0} frames per second");
        }

        void OnDisable() => Cursor.lockState = CursorLockMode.None;
    }
}
