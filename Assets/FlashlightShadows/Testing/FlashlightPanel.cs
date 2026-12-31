#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine.InputSystem;
#endif
using UnityEngine;

namespace TRINL.Lighting
{
    /// Sliders for the flashlight while playing: where the hand holds it, how far it tilts down and how wide it shines.
    /// F shows or hides them. "Keep" writes the values into the scene once Play ends. Never part of a release build.
    [DefaultExecutionOrder(-10)] // before the visitor reads the mouse
    public sealed class FlashlightPanel : MonoBehaviour
    {
        public FlashlightShadows shadows;
        public ShadowVisitor visitor;
        public bool show = true;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [System.Serializable]
        struct Torch
        {
            public float height, right, forward, tilt, radius, hot;
            public static Torch Of(FlashlightShadows f, ShadowVisitor v) => new() { height = v.handHeight, right = v.handRight, forward = v.handForward, tilt = v.flashlightDown, radius = f.beamHalfAngle, hot = f.hotCentre };
            public void To(FlashlightShadows f, ShadowVisitor v) { v.handHeight = height; v.handRight = right; v.handForward = forward; v.flashlightDown = tilt; f.beamHalfAngle = radius; f.hotCentre = hot; }
        }

        const float Wide = 330, High = 254;
        Torch start;
        bool kept;
        GUIStyle text, faint;

        float Scale => Mathf.Max(1, Screen.height / 900f);
        Rect Place => new(16, 60, Wide, High);

        void Start() => start = Torch.Of(shadows, visitor);

        void OnDisable() { if (visitor) visitor.mouseTaken = false; }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                if (show && Cursor.lockState == CursorLockMode.Locked) Cursor.lockState = CursorLockMode.None; // first give the mouse back
                else show = !show;
                if (show) Cursor.lockState = CursorLockMode.None;
            }
            if (Mouse.current == null) return;
            var m = Mouse.current.position.ReadValue();
            bool over = show && Cursor.lockState != CursorLockMode.Locked && Place.Contains(new Vector2(m.x, Screen.height - m.y) / Scale);
            visitor.mouseTaken = over || (visitor.mouseTaken && Mouse.current.leftButton.isPressed);
        }

        void OnGUI()
        {
            if (!show || !shadows || !visitor) return;
            var before = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
            text ??= new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = false };
            faint ??= new GUIStyle(text) { fontSize = 11, wordWrap = true };
            faint.normal.textColor = new Color(1, 1, 1, .65f);
            GUI.color = new Color(.02f, .02f, .02f, .9f);
            GUI.DrawTexture(Place, Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUILayout.BeginArea(new Rect(Place.x + 12, Place.y + 8, Wide - 24, High - 16));
            GUILayout.Label("Flashlight   (F: hide)", text);
            var t = Torch.Of(shadows, visitor);
            var was = t;
            t.height = Slider("Height", t.height, .3f, 2.5f, $"{t.height:0.00} m");
            t.right = Slider("Left / right", t.right, -1, 1, $"{Mathf.Abs(t.right):0.00} m {(t.right < 0 ? "left" : "right")}");
            t.forward = Slider("Forward", t.forward, -.5f, 1.5f, $"{t.forward:0.00} m");
            t.tilt = Slider("Tilt down", t.tilt, 0, 90, $"{t.tilt:0}°");
            t.radius = Slider("Beam radius", t.radius, 5, 45, $"{t.radius:0}°");
            if (t.radius != was.radius) t.hot = start.hot * t.radius / start.radius; // the bright middle grows with the beam
            if (!t.Equals(was)) { t.To(shadows, visitor); kept = false; }
            GUILayout.Space(4);
            GUILayout.Label(Lands(t), faint, GUILayout.Height(32));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Undo changes")) { start.To(shadows, visitor); kept = false; Forget(); }
#if UNITY_EDITOR
            if (GUILayout.Button(kept ? "Kept" : "Keep")) { Keep(Torch.Of(shadows, visitor)); kept = true; }
#endif
            GUILayout.EndHorizontal();
            GUILayout.Label(kept ? "Goes into the scene when you stop Play." : "Without Keep, changes are lost when Play stops.", faint);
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
        const string Key = "TRINL.FlashlightPanel";

        void Keep(Torch t) => UnityEditor.SessionState.SetString(Key, gameObject.scene.path + "|" + JsonUtility.ToJson(t));
        static void Forget() => UnityEditor.SessionState.EraseString(Key);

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
            var saved = UnityEditor.SessionState.GetString(Key, "");
            Forget();
            int cut = saved.IndexOf('|');
            if (cut < 0) return;
            var panel = FindFirstObjectByType<FlashlightPanel>(FindObjectsInactive.Include);
            if (!panel || panel.gameObject.scene.path != saved[..cut]) { Debug.LogWarning("Flashlight settings were not kept: their scene is not open."); return; }
            var scene = panel.gameObject.scene;
            bool clean = !scene.isDirty;
            UnityEditor.Undo.RecordObjects(new Object[] { panel.shadows, panel.visitor }, "Keep flashlight settings");
            JsonUtility.FromJson<Torch>(saved[(cut + 1)..]).To(panel.shadows, panel.visitor);
            UnityEditor.EditorUtility.SetDirty(panel.shadows);
            UnityEditor.EditorUtility.SetDirty(panel.visitor);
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
