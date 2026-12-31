using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_EDITOR
using System.IO;
using System.Xml.Linq;
using System.Xml.XPath;
using UnityEngine.Playables;
#endif

// Handle a restore click before the first-person controller can lock the cursor.
[DefaultExecutionOrder(-1)]
public sealed class DesktopStoryPanel : MonoBehaviour
{
    [SerializeField] Shader roomShader;
    [Tooltip("Brightness of the simulated room's walls and ceiling. 0: pure dark. Can be changed while playing.")]
    [SerializeField, Range(0, 1)] float roomBrightness = 1;
    [Tooltip("How much light bounces from the lit floor onto the walls. 1: as much as in a real room. Can be changed while playing.")]
    [SerializeField, Range(0, 10)] float bouncedLight = 1;
    TRINL.Lighting.FlashlightShadows flashlight;
    Material roomMaterial;
    StoryDirector story;
    DesktopTestFirstPerson player;
    readonly Dictionary<StoryChapter, List<StoryScene>> scenes = new();
    bool open, started;
    static readonly Rect RestoreButton = new(16, 16, 185, 36);
    GUIStyle label;

    public void Configure(StoryDirector director, DesktopTestFirstPerson controls)
    {
        story = director;
        player = controls;
        // Match the Steam Audio test room without adding acoustic geometry or colliders.
        var room = GameObject.CreatePrimitive(PrimitiveType.Cube);
        room.name = "Desktop Room";
        room.transform.SetParent(transform, false);
        room.transform.localScale = new Vector3(10, 3, 10);
        room.transform.localPosition = Vector3.up * 1.45f;
        Destroy(room.GetComponent<Collider>());
        roomMaterial = new Material(roomShader);
        flashlight = FindFirstObjectByType<TRINL.Lighting.FlashlightShadows>();
        room.GetComponent<Renderer>().sharedMaterial = roomMaterial;
        player.Room = room.transform.localScale.x;
#if UNITY_EDITOR
        ConfigureRehearsalAudio();
#endif
        SetOpen(true);
    }

#if UNITY_EDITOR
    // Wwise retries an excluded Timeline event every frame. Only filter explicit
    // project exclusions, so a missing bank for an included event still reports an error.
    readonly List<PlayableDirector> directors = new();
    readonly HashSet<string> excluded = new();
    readonly HashSet<string> reported = new();

    void ConfigureRehearsalAudio()
    {
        var folder = Path.Combine(AkBasePathGetter.GetWwiseProjectDirectory(), "Events");
        if (!Directory.Exists(folder)) return;
        foreach (var file in Directory.EnumerateFiles(folder, "*.wwu", SearchOption.AllDirectories))
        {
            const string disabled = "//Event[PropertyList/Property[@Name='Inclusion' and @Value='False']]";
            foreach (var item in XDocument.Load(file).XPathSelectElements(disabled))
                excluded.Add((string)item.Attribute("Name"));
        }
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var guide in root.GetComponentsInChildren<GuideSoundFader>(true))
                guide.SkipGuideInRehearsal = IsExcluded(guide.GuideEvent);
            foreach (var director in root.GetComponentsInChildren<PlayableDirector>(true))
            {
                director.played += FilterTimeline;
                directors.Add(director);
            }
        }
    }

    bool IsExcluded(AK.Wwise.Event sound)
    {
        if (sound == null || !excluded.Contains(sound.Name)) return false;
        if (reported.Add(sound.Name)) Debug.LogWarning($"[Desktop Test] Skipping {sound.Name} (excluded in Wwise).", this);
        return true;
    }

    void FilterTimeline(PlayableDirector director)
    {
        var graph = director.playableGraph;
        for (int i = 0; i < graph.GetRootPlayableCount(); i++)
            FilterClips(graph.GetRootPlayable(i));
    }

    // Change only the running graph, never the shared Timeline asset.
    void FilterClips(Playable node)
    {
        if (!node.IsValid()) return;
        if (node.GetPlayableType() == typeof(AkTimelineEventPlayableBehavior))
        {
            var clip = ((ScriptPlayable<AkTimelineEventPlayableBehavior>)node).GetBehaviour();
            if (IsExcluded(clip.akEvent)) clip.akEvent = null;
        }
        for (int i = 0; i < node.GetInputCount(); i++) FilterClips(node.GetInput(i));
    }
#endif

    void OnDestroy()
    {
#if UNITY_EDITOR
        foreach (var director in directors)
            if (director != null) director.played -= FilterTimeline;
#endif
        Destroy(roomMaterial);
    }

    void Start()
    {
        for (int i = 0; i < story.PartCount; i++)
        {
            if (story.PartAt(i) is not StoryChapter chapter) continue;
            var items = new List<StoryScene>();
            foreach (var scene in chapter.GetComponentsInChildren<StoryScene>(true))
                if (chapter.IsIncluded(scene)) items.Add(scene);
            items.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            scenes.Add(chapter, items);
        }
    }

    void SetOpen(bool value)
    {
        open = value;
        player.enabled = !open;
        if (!open) player.Capture();
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    void Update()
    {
        LightRoom();
        var keys = Keyboard.current;
        if (!Application.isFocused) return;
        var mouse = Mouse.current;
        if (!open && mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            var pointer = mouse.position.ReadValue();
            pointer.y = Screen.height - pointer.y;
            if (Cursor.lockState == CursorLockMode.Locked || RestoreButton.Contains(pointer))
                SetOpen(true);
        }
        if (keys == null) return;
        if (keys.tabKey.wasPressedThisFrame) SetOpen(!open);
        if (!started && keys.spaceKey.wasPressedThisFrame) SelectPart(0);
        else if (keys.nKey.wasPressedThisFrame) Skip(keys.shiftKey.isPressed);
    }

    void LightRoom()
    {
        if (!roomMaterial) return;
        roomMaterial.SetFloat("_Brightness", roomBrightness);
        roomMaterial.SetFloat("_Bounce", bouncedLight);
        var spot = Vector4.zero;
        if (flashlight && flashlight.isActiveAndEnabled && flashlight.flashlight)
        {
            Vector3 from = flashlight.flashlight.position, to = flashlight.flashlight.forward;
            float far = from.y / Mathf.Max(0.3f, -to.y); // to where the beam meets the floor
            float reach = far * Mathf.Tan(flashlight.beamHalfAngle * Mathf.Deg2Rad) / Mathf.Max(0.5f, -to.y);
            var hit = from + to * far;
            spot = new Vector4(hit.x, hit.z, Mathf.Clamp(reach, 0.3f, 3), 1);
        }
        roomMaterial.SetVector("_Spot", spot);
    }

    void Skip(bool wholeChapter)
    {
        if (story.Current is TimelinePart timeline)
        {
            StoryScene.StopWwiseEvents(timeline);
            story.SkipCurrent();
            return;
        }
        if (story.Current is not StoryChapter chapter) return;
        if (wholeChapter)
        {
            StoryScene.StopWwiseEvents(chapter);
            chapter.SkipChapter();
            story.RestartChapterThemeForRehearsal();
        }
        else if (chapter.ActiveScene != null)
        {
            var scene = chapter.ActiveScene;
            chapter.SkipScene();
            if (scene.AllowRetrigger && scene.Trigger.isActiveAndEnabled)
                scene.Trigger.WaitForExitIfInside(player.GetComponent<Collider>());
            StoryScene.StopWwiseEvents(scene);
        }
    }

    void SelectPart(int index, StoryScene scene = null)
    {
        if (story.Current != null) StoryScene.StopWwiseEvents(story.Current);
        started = true;
        story.JumpToPart(index);
        if (scene == null) story.RestartChapterThemeForRehearsal();
        if (scene != null)
        {
            player.Teleport(scene.Trigger.transform.position);
            scene.TriggerNow();
        }
        SetOpen(false);
    }

    static readonly Color Mint = new(0.52f, 0.93f, 0.81f);
    static readonly Color Muted = new(0.72f, 0.77f, 0.81f);
    static readonly Color Ink = new(0.055f, 0.08f, 0.10f, 0.97f);

    static void Fill(Rect rect, Color color)
    {
        var old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    void Text(Rect rect, string value, Color color, int size = 14, bool bold = false)
    {
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.normal.textColor = color;
        GUI.Label(rect, value, label);
    }

    bool Button(Rect rect, string title, bool selected = false)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        Fill(rect, selected ? Mint : hover ? new Color(0.22f, 0.32f, 0.36f) : new Color(0.12f, 0.16f, 0.19f));
        rect.xMin += 9;
        Text(rect, title, selected ? Ink : Color.white, 14, true);
        rect.xMin -= 9;
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    void Hint(int y, string key, string action)
    {
        Text(new Rect(22, y, 98, 24), key, Mint, 13, true);
        Text(new Rect(126, y, 190, 24), action, Muted);
    }

    [GUITarget(0)] // not on the projector
    void OnGUI()
    {
        label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset() };
        if (!open)
        {
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            bool hover = !locked && RestoreButton.Contains(Event.current.mousePosition);
            Fill(RestoreButton, hover ? Mint : Ink);
            Text(new Rect(26, 21, 170, 26), locked ? "+  Click for controls" : "+  Controls   /   Tab",
                hover ? Ink : Mint, 13, true);
            return;
        }
        var previous = GUI.matrix;
        float height = 270 + story.PartCount * 40;
        float scale = Mathf.Min(1f, Screen.height / (height + 32), Screen.width / 408f);
        GUI.matrix = Matrix4x4.TRS(new Vector3(16, 16, 0) * scale, Quaternion.identity, Vector3.one * scale);
        Fill(new Rect(0, 0, 376, height), Ink);
        Text(new Rect(22, 14, 330, 24), "TRINL    /    DESKTOP TEST", Mint, 12, true);
        if (Button(new Rect(322, 14, 32, 30), ""))
            SetOpen(false);
        Fill(new Rect(331, 28, 14, 2), Mint);
        var active = (story.Current as StoryChapter)?.ActiveScene;
        string status = active != null ? active.name : story.Current != null ? story.Current.name : started ? "Completed" : "Ready";
        Text(new Rect(22, 38, 334, 34), status, Color.white, 22, true);
        if (Button(new Rect(22, 84, 332, 34), started ? "Start from Beginning" : "Start from Beginning  [Space]", !started))
            SelectPart(0);
        int y = 134;
        for (int i = 0; i < story.PartCount; i++, y += 40)
        {
            var part = story.PartAt(i);
            bool current = story.Current == part;
            if (Button(new Rect(22, y, 110, 32), part.name.Replace("Chapter", "Chapter "), current))
                SelectPart(i);
            if (part is not StoryChapter chapter) continue;
            var items = scenes[chapter];
            float width = 222f / Mathf.Max(5, items.Count);
            for (int j = 0; j < items.Count; j++)
            {
                var scene = items[j];
                if (Button(new Rect(136 + j * width, y, width - 4, 32), scene.name.Replace("Scene", "").Trim(), active == scene))
                    SelectPart(i, scene);
            }
        }
        Fill(new Rect(22, y + 3, 332, 1), new Color(1, 1, 1, 0.18f));
        string timelineSkip = story.Current is TimelinePart ? "Skip " + story.Current.name : null;
        Hint(y + 12, "N", timelineSkip ?? "Skip Scene");
        Hint(y + 37, "Shift + N", timelineSkip ?? "Skip Chapter");
        Hint(y + 62, "WASD, Q E", "Move, turn   /   Mouse to look");
        Hint(y + 87, "Tab", "Toggle panel");
        GUI.matrix = previous;
    }
}
