using UnityEngine;
using UnityEngine.InputSystem;

namespace TRINL.Lighting
{
    /// Sliders for the flashlight while playing: where the hand holds it, how far it tilts down and how wide it shines.
    /// A key shows or hides them. "Keep" writes the values into the shared
    /// Flashlight Shadows prefab once Play ends, so every scene gets them. Never part of a release build.
    [DefaultExecutionOrder(-10)] // before the visitor reads the mouse
    public sealed class FlashlightPanel : MonoBehaviour
    {
        public FlashlightShadows shadows;
        public FlashlightHand hand;
        public bool show = true;
        [Tooltip("Shows or hides the sliders, and gives the mouse back first.")]
        public Key key = Key.L;
        [Tooltip("Put it in the bottom left corner instead of the top left one.")]
        public bool atBottom;
        [Tooltip("Pixels in the top left corner another panel needs: this one moves to the right of it when there is no room below it.")]
        public Vector2 keepClear;

        /// While the mouse is on the panel, so a click there does not start looking around.
        public static bool MouseTaken { get; private set; }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [System.Serializable]
        struct Torch
        {
            public float height, right, forward, tilt, radius, hot;
            public static Torch Of(FlashlightShadows f, FlashlightHand h) => new() { height = h.height, right = h.right, forward = h.forward, tilt = h.down, radius = f.beamHalfAngle, hot = f.hotCentre };
            public void To(FlashlightShadows f, FlashlightHand h)
            {
                h.height = height;
                h.right = right;
                h.forward = forward;
                h.down = tilt;
                f.beamHalfAngle = radius;
                f.hotCentre = hot;
            }
        }

        const float Wide = 330, High = 254;
        Torch start;
        bool kept;
        GUIStyle text, faint;

        float Scale => Mathf.Max(1, Screen.height / 900f);
        Rect Place
        {
            get
            {
                float y = atBottom ? Screen.height / Scale - High - 16 : 60;
                return new Rect(y < keepClear.y / Scale ? keepClear.x / Scale + 16 : 16, y, Wide, High);
            }
        }

        void Start() => start = Torch.Of(shadows, hand);

        void OnDisable() => MouseTaken = false;

        void Update()
        {
            if (Keyboard.current != null && key != Key.None && Keyboard.current[key].wasPressedThisFrame)
            {
                if (show && Cursor.lockState == CursorLockMode.Locked) Cursor.lockState = CursorLockMode.None; // first give the mouse back
                else show = !show;
                if (show) Cursor.lockState = CursorLockMode.None;
            }
            if (Mouse.current == null) return;
            var m = Mouse.current.position.ReadValue();
            bool over = show && Cursor.lockState != CursorLockMode.Locked && Place.Contains(new Vector2(m.x, Screen.height - m.y) / Scale);
            MouseTaken = over || (MouseTaken && Mouse.current.leftButton.isPressed);
        }

        [GUITarget(0)] // not on the projector
        void OnGUI()
        {
            if (!show || !shadows || !hand) return;
            var before = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
            text ??= new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = false };
            faint ??= new GUIStyle(text) { fontSize = 11, wordWrap = true };
            faint.normal.textColor = new Color(1, 1, 1, .65f);
            GUI.color = new Color(.02f, .02f, .02f, .9f);
            GUI.DrawTexture(Place, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(Place.x + 12, Place.y + 8, Wide - 24, High - 16));
            GUILayout.Label($"Flashlight   ({key}: hide)", text);
            var t = Torch.Of(shadows, hand);
            var was = t;
            t.height = Slider("Height", t.height, .3f, 2.5f, $"{t.height:0.00} m");
            t.right = Slider("Left / right", t.right, -1, 1, $"{Mathf.Abs(t.right):0.00} m {(t.right < 0 ? "left" : "right")}");
            t.forward = Slider("Forward", t.forward, -.5f, 1.5f, $"{t.forward:0.00} m");
            t.tilt = Slider("Tilt down", t.tilt, 0, 90, $"{t.tilt:0}°");
            t.radius = Slider("Beam radius", t.radius, 5, 45, $"{t.radius:0}°");
            if (t.radius != was.radius) t.hot = start.hot * t.radius / start.radius; // the bright middle grows with the beam
            if (!t.Equals(was)) { t.To(shadows, hand); kept = false; }
            GUILayout.Space(4);
            GUILayout.Label(Lands(t), faint, GUILayout.Height(32));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Undo changes")) { start.To(shadows, hand); kept = false; Forget(); }
#if UNITY_EDITOR
            if (GUILayout.Button(kept ? "Kept" : "Keep")) { Keep(Torch.Of(shadows, hand)); kept = true; }
#endif
            GUILayout.EndHorizontal();
            GUILayout.Label(kept ? "Goes into every scene when you stop Play." : "Without Keep, changes are lost when Play stops.", faint);
            GUILayout.EndArea();
            GUI.matrix = before;
        }

        float Slider(string name, float value, float from, float to, string shown)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(24));
            GUILayout.Label(name, text, GUILayout.Width(88));
            var bar = GUILayoutUtility.GetRect(60, 24, GUILayout.ExpandWidth(true));
            bar.yMin += 6;
            GUI.color = new Color(1, 1, 1, .3f); // the built-in track is black on black
            GUI.DrawTexture(new Rect(bar.x, bar.y + 5, bar.width, 2), Texture2D.whiteTexture);
            GUI.color = Color.white;
            value = GUI.HorizontalSlider(bar, value, from, to);
            GUILayout.Label(shown, text, GUILayout.Width(82));
            GUILayout.EndHorizontal();
            return value;
        }

        // Where the light meets the floor, measured from the visitor's feet along the direction they face
        static string Lands(Torch t)
        {
            float At(float down) => t.forward + t.height / Mathf.Tan(down * Mathf.Deg2Rad);
            string from = t.tilt + t.radius >= 89 ? "right below the flashlight" : $"{At(t.tilt + t.radius):0.0} m in front of you";
            string middle = t.tilt >= 89 ? "straight below it" : t.tilt < 5 ? "far away" : $"{At(t.tilt):0.0} m away";
            return $"Light starts {from}; its middle lands {middle}.";
        }

#if UNITY_EDITOR
        const string Store = "TRINL.FlashlightPanel";

        void Keep(Torch t) => UnityEditor.SessionState.SetString(Store, gameObject.scene.path + "|" + JsonUtility.ToJson(t));
        static void Forget() => UnityEditor.SessionState.EraseString(Store);

        // Play mode throws changes away, so kept values are written once Play has ended
        [UnityEditor.InitializeOnLoadMethod]
        static void Listen()
        {
            UnityEditor.EditorApplication.playModeStateChanged -= Write;
            UnityEditor.EditorApplication.playModeStateChanged += Write;
        }

        static void Write(UnityEditor.PlayModeStateChange change)
        {
            if (change != UnityEditor.PlayModeStateChange.EnteredEditMode) return;
            var saved = UnityEditor.SessionState.GetString(Store, "");
            Forget();
            int cut = saved.IndexOf('|');
            if (cut < 0) return;
            var panel = FindFirstObjectByType<FlashlightPanel>(FindObjectsInactive.Include);
            if (!panel || panel.gameObject.scene.path != saved[..cut]) { Debug.LogWarning("Flashlight settings were not kept: their scene is not open."); return; }
            var values = JsonUtility.FromJson<Torch>(saved[(cut + 1)..]);
            var shared = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(panel);
            if (shared)
            {
                values.To(shared.shadows, shared.hand);
                UnityEditor.EditorUtility.SetDirty(shared.shadows);
                UnityEditor.EditorUtility.SetDirty(shared.hand);
                UnityEditor.PrefabUtility.SavePrefabAsset(shared.transform.root.gameObject);
                // A value this scene had changed for itself would hide the new one
                foreach (var c in new Object[] { panel.shadows, panel.hand })
                {
                    var own = new UnityEditor.SerializedObject(c);
                    foreach (var n in new[] { "height", "right", "forward", "down", "beamHalfAngle", "hotCentre" })
                        if (own.FindProperty(n) is { prefabOverride: true } p) UnityEditor.PrefabUtility.RevertPropertyOverride(p, UnityEditor.InteractionMode.AutomatedAction);
                }
                Debug.Log("Flashlight settings kept in the shared prefab, for every scene.", shared);
                return;
            }
            var scene = panel.gameObject.scene;
            bool clean = !scene.isDirty;
            UnityEditor.Undo.RecordObjects(new Object[] { panel.shadows, panel.hand }, "Keep flashlight settings");
            values.To(panel.shadows, panel.hand);
            UnityEditor.EditorUtility.SetDirty(panel.shadows);
            UnityEditor.EditorUtility.SetDirty(panel.hand);
            UnityEditor.Undo.FlushUndoRecordObjects(); // or the scene counts as changed again right after saving
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (clean) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene); // otherwise other unsaved work would be saved with it
            Debug.Log("Flashlight settings kept in the scene" + (clean ? "." : "; save the scene to store them."));
        }
#else
        static void Forget() { }
#endif
#endif
    }
}
