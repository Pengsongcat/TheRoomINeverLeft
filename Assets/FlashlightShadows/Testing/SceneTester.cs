using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace TRINL.Lighting
{
    /// Runs one scene by itself, without the story: starts its sound with Play, R starts it again,
    /// T shows the room from above. The Visitor prefab does the walking and looking.
    public sealed class SceneTester : MonoBehaviour
    {
        [Tooltip("The scene's time; its sound starts with Play. May stay empty.")]
        public SceneClock clock;
        /// Timeline with the narration and the soundscape, or null.
        public PlayableDirector sound => clock ? clock.sound : null;

        DesktopTestFirstPerson visitor;
        bool help = true;
        Vector3 startAt;
        float frame;

        void Start()
        {
            visitor = FindFirstObjectByType<DesktopTestFirstPerson>();
            if (visitor) startAt = visitor.transform.position;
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
            frame = Mathf.Lerp(frame, Time.unscaledDeltaTime, .05f);
            var k = Keyboard.current;
            if (k == null) return;
            if (k.hKey.wasPressedThisFrame) help = !help;
            if (k.tKey.wasPressedThisFrame && visitor) visitor.FromAbove = !visitor.FromAbove;
            if (!k.rKey.wasPressedThisFrame) return;
            if (visitor) visitor.Teleport(startAt);
            Restart();
        }

        [GUITarget(0)] // not on the projector
        void OnGUI()
        {
            if (!help) return;
            GUI.color = new Color(1, 1, 1, .55f);
            string time = clock ? $"{(int)clock.Now / 60}:{(int)clock.Now % 60:00}" : "-";
            GUI.Label(new Rect(16, 12, 900, 60), $"Click, then move the mouse to look    WASD walk    Q E turn    R start again    T from above    L flashlight    Esc free the mouse    H hide\nTime {time}    {1 / Mathf.Max(frame, .001f):0} frames per second");
        }
    }
}
