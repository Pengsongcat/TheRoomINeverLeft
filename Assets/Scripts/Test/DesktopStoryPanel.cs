using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class DesktopStoryPanel : MonoBehaviour
{
    [SerializeField] Shader roomShader;
    Material roomMaterial;
    StoryDirector story;
    DesktopTestFirstPerson player;
    readonly Dictionary<StoryChapter, List<StoryScene>> scenes = new();
    bool open, started;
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
        room.GetComponent<Renderer>().sharedMaterial = roomMaterial;
        player.RoomLimit = room.transform.localScale.x / 2 - player.GetComponent<CapsuleCollider>().radius;
        SetOpen(true);
    }

    void OnDestroy() => Destroy(roomMaterial);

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
        var keys = Keyboard.current;
        if (keys == null || !Application.isFocused) return;
        if (keys.tabKey.wasPressedThisFrame) SetOpen(!open);
        if (!started && keys.spaceKey.wasPressedThisFrame) SelectPart(0);
        else if (keys.nKey.wasPressedThisFrame && story.Current is StoryChapter chapter)
        {
            if (keys.shiftKey.isPressed)
            {
                StoryScene.StopWwiseEvents(chapter);
                chapter.SkipChapter();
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
    }

    void SelectPart(int index, StoryScene scene = null)
    {
        if (story.Current != null) StoryScene.StopWwiseEvents(story.Current);
        started = true;
        story.JumpToPart(index);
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

    void OnGUI()
    {
        if (!open) return;
        label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset() };
        var previous = GUI.matrix;
        float height = 270 + story.PartCount * 40;
        float scale = Mathf.Min(1.2f, Screen.height / (height + 32), Screen.width / 408f);
        GUI.matrix = Matrix4x4.TRS(new Vector3(16, 16, 0) * scale, Quaternion.identity, Vector3.one * scale);
        Fill(new Rect(0, 0, 376, height), Ink);
        Text(new Rect(22, 14, 330, 24), "TRINL    /    DESKTOP TEST", Mint, 12, true);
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
        Hint(y + 12, "N", "Skip Scene");
        Hint(y + 37, "Shift + N", "Skip Chapter");
        Hint(y + 62, "WASD", "Move   /   Mouse to look");
        Hint(y + 87, "Tab", "Toggle panel");
        GUI.matrix = previous;
    }
}
