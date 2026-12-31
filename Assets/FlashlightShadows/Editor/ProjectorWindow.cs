using System;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace TRINL.Lighting
{
    /// TRINL > Projector Window: shows what the projector gets (Display 2). With a second screen it fills that screen,
    /// without any frame; otherwise it is an ordinary window. Choose it again to close it.
    static class ProjectorWindow
    {
        const string Menu = "TRINL/Projector Window", Store = "TRINL.ProjectorWindow";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static EditorWindow Find()
        {
            int id = SessionState.GetInt(Store, 0);
            if (id != 0)
                foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>())
                    if (w.GetInstanceID() == id) return w;
            return null;
        }

        [MenuItem(Menu, true)]
        static bool Check() { UnityEditor.Menu.SetChecked(Menu, Find()); return true; }

        [MenuItem(Menu)]
        static void Toggle()
        {
            var open = Find();
            if (open) { open.Close(); return; }
            if (SecondScreen(out var screen)) Open(screen, true);
            else Open(new Rect(200, 160, 960, 580), false);
        }

        static void Open(Rect at, bool fill)
        {
            var type = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
            var window = (EditorWindow)ScriptableObject.CreateInstance(type);
            if (fill) window.ShowPopup();
            else window.Show();
            window.position = at;
            SessionState.SetInt(Store, window.GetInstanceID());
            SessionState.SetBool(Store + ".Fill", fill);
            Dress();
        }

        // Unity gives the window its name and toolbar back whenever scripts reload or Play starts or stops
        [InitializeOnLoadMethod]
        static void Keep()
        {
            EditorApplication.delayCall += Dress;
            EditorApplication.playModeStateChanged += _ => { Dress(); EditorApplication.delayCall += Dress; };
        }

        static void Dress()
        {
            var window = Find();
            if (!window) return;
            window.titleContent = new GUIContent("Projector");
            // Not public in Unity: without them the window still opens, but Display 2 has to be chosen by hand
            var type = window.GetType();
            type.GetProperty("targetDisplay", Any)?.SetValue(window, 1);
            if (SessionState.GetBool(Store + ".Fill", false)) type.GetProperty("showToolbar", Any)?.SetValue(window, false);
            window.Repaint();
        }

        // The first screen that Unity's main window is not on
        static bool SecondScreen(out Rect screen)
        {
            var unity = EditorGUIUtility.GetMainWindowPosition().center;
            screen = default;
            try
            {
#if UNITY_EDITOR_OSX
                var ids = new uint[8];
                if (CGGetActiveDisplayList(8, ids, out uint count) != 0) return false;
                for (int i = 0; i < count; i++)
                {
                    var b = CGDisplayBounds(ids[i]);
                    screen = new Rect((float)b.x, (float)b.y, (float)b.width, (float)b.height);
                    if (!screen.Contains(unity)) return true;
                }
#else
                // Looks just beyond each side of the screen that Unity is on
                var here = InternalEditorUtility.GetBoundsOfDesktopAtPoint(unity);
                for (float f = .1f; f < 1; f += .2f)
                {
                    float x = here.x + here.width * f, y = here.y + here.height * f;
                    foreach (var p in new[] { new Vector2(here.xMax + 40, y), new Vector2(here.x - 40, y), new Vector2(x, here.y - 80), new Vector2(x, here.yMax + 80) })
                    {
                        screen = InternalEditorUtility.GetBoundsOfDesktopAtPoint(p);
                        if (screen.width > 0 && screen.Contains(p) && !here.Contains(screen.center)) return true;
                    }
                }
#endif
            }
            catch (Exception e) { Debug.LogWarning($"[Projector Window] Could not look for a second screen, so it opens as an ordinary window: {e.Message}"); }
            return false;
        }

#if UNITY_EDITOR_OSX
        [StructLayout(LayoutKind.Sequential)]
        struct Box { public double x, y, width, height; }

        const string Graphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
        [DllImport(Graphics)] static extern int CGGetActiveDisplayList(uint most, uint[] ids, out uint count);
        [DllImport(Graphics)] static extern Box CGDisplayBounds(uint id);
#endif
    }
}
