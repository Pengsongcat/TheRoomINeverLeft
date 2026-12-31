#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.Timeline;
#endif
using UnityEngine;

namespace TRINL.Lighting
{
    /// Debug view for testing: the floor from above in the top right corner, with the light and shadows just as they
    /// would be projected on it. M shows or hides it, G switches to a plan of what the ground is, also in the dark.
    /// It is never part of a release build.
    public sealed class ShadowMap : MonoBehaviour
    {
        public FlashlightShadows shadows;
        public bool show = true;
        [Tooltip("Side of the room to walk in (metres). The Visitor prefab brings its own.")]
        public float room = 10;
        [Tooltip("Side of the real room, drawn as a fainter square when the room to walk in is bigger (metres). 0: not drawn.")]
        public float realRoom = 5;
        [Tooltip("Part of the screen height the map takes.")]
        [Range(.2f, .8f)] public float size = .62f;
        [Tooltip("How solid the background and the ground plan are. The projected floor, dots and text stay solid.")]
        [Range(0, 1)] public float opacity = .5f;
        [Tooltip("Sounds without a place of their own, by the name of their object: they are left out.")]
        public string[] leaveOut = new string[0];
        [Tooltip("Shorter names for sounds: part of the object's name, then what the map shows instead.")]
        public Label[] labels = new Label[0];
        [System.Serializable] public struct Label { public string name, shows; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        float Room => visitor && visitor.Room > 0 ? visitor.Room : room;
        float Half => Room * .59f; // metres from the middle to the edge of the map
        const int Cells = 60;
        readonly Color32[] colours = new Color32[Cells * Cells];
        Texture2D ground, dot, arrow;
        RenderTexture floor;
        Material copy;
        Camera top;
        bool plan;
        GUIStyle small, title;
        readonly List<Transform> sounds = new();
        readonly List<Vector2> spots = new();
        readonly List<Rect> taken = new(); // labels already drawn
        Rect map;

        // Found by itself: the visitor, and the scene being tested with its time and sounds, or the story, whose scene the map then follows
        DesktopTestFirstPerson visitor;
        SceneTester tester;
        StoryDirector story;

        void OnEnable()
        {
            visitor = FindFirstObjectByType<DesktopTestFirstPerson>();
            tester = FindFirstObjectByType<SceneTester>();
            story = FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            floor = new RenderTexture(1024, 1024, 16, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { hideFlags = HideFlags.DontSave };
            copy = new Material(Shader.Find("Hidden/BlitCopy")) { hideFlags = HideFlags.DontSave };
            top = new GameObject("Floor From Above") { hideFlags = HideFlags.DontSave }.AddComponent<Camera>();
            top.transform.SetPositionAndRotation(new Vector3(0, 5, 0), Quaternion.Euler(90, 0, 0)); // front is up
            top.orthographic = true;
            top.orthographicSize = Room * .5f;
            top.aspect = 1;
            top.nearClipPlane = .1f;
            top.farClipPlane = 10;
            top.clearFlags = CameraClearFlags.SolidColor;
            top.backgroundColor = Color.black;
            top.allowHDR = false;
            top.depth = -10;
            top.targetTexture = floor;
            ground = new Texture2D(Cells, Cells, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
            dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
                dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(15.5f - new Vector2(x - 15.5f, y - 15.5f).magnitude)));
            dot.Apply();
            arrow = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) // points up, with smooth edges
                arrow.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(Mathf.Min((60 - y) * .5f - Mathf.Abs(x - 31.5f), y - 2) + .5f)));
            arrow.Apply();
            listed = null;
            Listen();
        }

        // The scene that plays now, with all its timelines
        Transform Scene => tester ? tester.sound ? tester.sound.transform.root : null
            : story && story.Current ? story.Current is StoryChapter chapter ? chapter.ActiveScene ? chapter.ActiveScene.transform : null : story.Current.transform : null;
        Transform listed;
        PlayableDirector[] directors = new PlayableDirector[0];

        double Now
        {
            get
            {
                if (tester) return tester.clock ? tester.clock.Now : 0;
                foreach (var d in directors) if (d && d.state == PlayState.Playing) return d.time; // the scene's own comes first
                return 0;
            }
        }

        // Only the sounds its timelines really play
        void Listen()
        {
            if (Scene == listed) return;
            listed = Scene;
            sounds.Clear();
            directors = listed ? listed.GetComponentsInChildren<PlayableDirector>(true) : new PlayableDirector[0];
            foreach (var d in directors) // a scene's timeline runs others
            {
                if (d.playableAsset is not TimelineAsset timeline) continue;
                foreach (var track in timeline.GetOutputTracks())
                    if (!track.muted && track is AkTimelineEventTrack && d.GetGenericBinding(track) is GameObject g && g && !sounds.Contains(g.transform)) sounds.Add(g.transform);
            }
        }

        void OnDisable() { if (top) Destroy(top.gameObject); floor.Release(); Destroy(floor); Destroy(copy); Destroy(ground); Destroy(dot); Destroy(arrow); }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame) show = !show;
            if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame) plan = !plan;
            top.enabled = show && !plan;
            Listen();
        }

        [GUITarget(0)] // not on the projector
        void OnGUI()
        {
            if (!show || !shadows || !shadows.visitor || Event.current.type != EventType.Repaint) return;
            float side = Screen.height * size, line = side * .055f, gap = side * .04f;
            map = new Rect(Screen.width - side - gap, gap + line, side, side);
            small ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            title ??= new GUIStyle(small);
            small.fontSize = Mathf.Max(9, (int)(side * .032f));
            title.fontSize = Mathf.Max(10, (int)(side * .037f));

            Fill(new Rect(map.x - 4, map.y - line - 4, side + 8, side + line * 3 + 8), new Color(0, 0, 0, opacity * .5f));
            float wall = Room * .5f;
            if (plan) Ground();
            else Graphics.DrawTexture(new Rect(At(new Vector2(-wall, wall)), Vector2.one * (side * wall / Half)), floor, copy); // GUI.DrawTexture would make it brighter than it is
            Line(new(-wall, -wall), new(-wall, wall), Grey(.6f), 2); Line(new(-wall, wall), new(wall, wall), Grey(.6f), 2);
            Line(new(wall, wall), new(wall, -wall), Grey(.6f), 2); Line(new(wall, -wall), new(-wall, -wall), Grey(.6f), 2);
            float real = realRoom * .5f;
            if (real > 0 && real < wall)
            {
                Line(new(-real, -real), new(-real, real), Grey(.3f), 1); Line(new(-real, real), new(real, real), Grey(.3f), 1);
                Line(new(real, real), new(real, -real), Grey(.3f), 1); Line(new(real, -real), new(-real, -real), Grey(.3f), 1);
            }
            Text(new Vector2(map.center.x, map.y - line * .5f), "FRONT", title, Color.white);

            if (plan)
            {
                spots.Clear();
                foreach (var c in ShadowCaster.All) c.Mark(spots);
                foreach (var s in spots) if (Inside(s)) Dot(At(s), side * .045f, Grey(.08f));
            }
            taken.Clear();
            foreach (var s in sounds) if (s) Sound(s);
            You();

            Vector3 p = shadows.visitor.position;
            float yaw = Mathf.DeltaAngle(0, Eyes.eulerAngles.y);
            double t = Now;
            Text(new Vector2(map.center.x, map.yMax + line * .6f), $"You: {Side(p.x, "right", "left")}, {Side(p.z, "front", "back")} of centre   facing {yaw:0}°   {(int)t / 60}:{(int)t % 60:00}", title, Color.white);
            Text(new Vector2(map.center.x, map.yMax + line * 1.6f), $"Nearest wall {wall - Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)):0.0} m   M: hide   G: {(plan ? "projected floor" : "ground plan")}", title, new Color(1, 1, 1, .6f));
        }

        Transform Eyes => visitor ? visitor.View : shadows.visitor;

        static string Side(float v, string plus, string minus) => $"{Mathf.Abs(v):0.0} m {(v >= 0 ? plus : minus)}";

        // What the ground is, brighter where the flashlight points
        void Ground()
        {
            Vector3 lamp = shadows.flashlight.position, dir = shadows.flashlight.forward;
            float cos = Mathf.Cos(shadows.beamHalfAngle * Mathf.Deg2Rad);
            for (int z = 0; z < Cells; z++) for (int x = 0; x < Cells; x++)
            {
                var at = new Vector3(((x + .5f) / Cells * 2 - 1) * Half, 0, ((z + .5f) / Cells * 2 - 1) * Half);
                float bright = .14f; // nothing there
                foreach (var thing in ShadowCaster.All) bright = Mathf.Max(bright, thing.PlanAt(at.x, at.z));
                var c = Grey(bright);
                var to = at - lamp;
                if (to.magnitude < shadows.reach && Vector3.Dot(to.normalized, dir) > cos) c = Color.Lerp(c, Color.white, .3f);
                colours[z * Cells + x] = Screened(c);
            }
            ground.SetPixels32(colours);
            ground.Apply(false);
            GUI.color = new Color(1, 1, 1, opacity);
            GUI.DrawTexture(map, ground);
        }

        void You()
        {
            var p = shadows.visitor.position;
            var at = At(new Vector2(p.x, p.z));
            float r = map.width * .036f;
            var look = Eyes.forward;
            var to = new Vector2(look.x, -look.z).normalized;
            Dot(at, r * 1.15f, Color.black); Dot(at, r, Color.white);
            var before = GUI.matrix; // a small triangle just ahead of the dot, on the side the visitor looks to
            GUIUtility.RotateAroundPivot(Mathf.Atan2(to.x, -to.y) * Mathf.Rad2Deg, at);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(at.x - r * .36f, at.y - r * 1.28f, r * .72f, r * .66f), arrow);
            GUI.matrix = before;
            Text(at + new Vector2(0, r * .95f), "you", small, Color.white);
        }

        // Sounds off the map sit on its border, on the side they come from
        void Sound(Transform s)
        {
            if (s.position == Vector3.zero || System.Array.IndexOf(leaveOut, s.name) >= 0) return; // plays all around, without a direction
            var p = new Vector2(s.position.x, s.position.z);
            float most = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)), edge = Half * .95f;
            bool far = most > edge;
            var at = At(far ? p * (edge / most) : p);
            var name = s.name.Replace("Wwise - ", "").Replace(" Audio", "");
            foreach (var l in labels) if (!string.IsNullOrEmpty(l.name)) name = name.Replace(l.name, l.shows);
            if (far) name += $" {p.magnitude:0} m";
            Dot(at, map.width * .022f, Grey(.68f));
            if (far && !plan) return; // keeps the projected floor free
            float half = small.CalcSize(new GUIContent(name)).x * .5f + 3;
            float high = small.fontSize * 1.15f, way = at.y > map.yMax - 30 ? -1 : 1;
            var label = new Rect(Mathf.Clamp(at.x, map.x + half, map.xMax - half) - half, at.y + map.width * .032f * way - high * .5f, half * 2, high);
            for (int tries = 0; tries < 8 && taken.Exists(t => t.Overlaps(label)); tries++) label.y += high * way;
            taken.Add(label);
            Text(label.center, name, small, Grey(.78f));
        }

        bool Inside(Vector2 p) => Mathf.Abs(p.x) < Half && Mathf.Abs(p.y) < Half;
        Vector2 At(Vector2 p) => new(map.center.x + p.x / Half * map.width * .5f, map.center.y - p.y / Half * map.height * .5f);
        void Line(Vector2 a, Vector2 b, Color c, float w) => LineOnScreen(At(a), At(b), c, w);
        void Dot(Vector2 at, float d, Color c) { GUI.color = Screened(c); GUI.DrawTexture(new Rect(at.x - d * .5f, at.y - d * .5f, d, d), dot); }
        static Color Grey(float v) => new(v, v, v);
        static Color Screened(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
        static void Fill(Rect r, Color c) { GUI.color = Screened(c); GUI.DrawTexture(r, Texture2D.whiteTexture); }

        static void LineOnScreen(Vector2 a, Vector2 b, Color c, float w)
        {
            var before = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg, a);
            Fill(new Rect(a.x, a.y - w * .5f, (b - a).magnitude, w), c);
            GUI.matrix = before;
        }

        static void Text(Vector2 at, string text, GUIStyle style, Color c)
        {
            var r = new Rect(at.x - 200, at.y - 15, 400, 30);
            GUI.color = new Color(0, 0, 0, .8f); GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, style);
            GUI.color = c; GUI.Label(r, text, style);
        }
#endif
    }
}
