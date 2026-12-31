using UnityEngine;
using UnityEngine.Playables;

namespace TRINL.Lighting
{
    /// The time everything in a shadow scene goes by: the time of the scene's sound, and on from there once the sound has ended.
    /// Without a sound it simply counts from the start of Play.
    [DefaultExecutionOrder(-50)] // before the shadows are drawn
    public sealed class SceneClock : MonoBehaviour
    {
        [Tooltip("Timeline of the scene, or of its sound. Empty: the clock counts from the start of Play.")]
        public PlayableDirector sound;

        /// Seconds into the sound; once it has ended, its last moment.
        public double Time { get; private set; }
        /// Seconds since the sound ended.
        public float After { get; private set; }
        /// Both together.
        public double Now => Time + After;

        void OnEnable() => Set(0);

        // After the timeline has moved on this frame
        void LateUpdate()
        {
            if (!sound) Time += UnityEngine.Time.deltaTime;
            else if (sound.state == PlayState.Playing) Set(sound.time);
            else if (Time > 0 && Time >= sound.duration - 1) After += UnityEngine.Time.deltaTime;
        }

        /// Jumps to this time, for tests.
        public void Set(double time) { Time = time; After = 0; }
    }
}
