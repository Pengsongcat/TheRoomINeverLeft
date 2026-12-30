using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// A chapter made of scenes the visitor can play in any order. All scenes wait (guide sounds loop) until one is
// triggered; all guide sounds fade out and other triggers disarm. Each guide uses its own triggered or
// untriggered fade-out time; the Timeline begins when the other guides finish fading.
//
// When the chapter opens, no trigger may start under the visitor. Each scene's Trigger + Guide go back to their
// designed spots; if the visitor (Player Body, tag Player) is within a trigger's radius + body radius + Clearance,
// the Trigger + Guide pairs are turned together around the chapter's centre (the room centre) by the smallest angle
// that clears them all. A trigger near the centre barely moves when turned, so any still too close is then pushed
// out to the edge of the visitor's reach, straight away from them if that spot is free, otherwise the nearest spot
// round the visitor that does not overlap another trigger. The scenes' own sounds and visuals stay where they were
// designed.
public class StoryChapter : StoryPart
{
    const float AngleStep = 5f;
    const float PushStep  = 10f; // degrees between the spots tried for a pushed trigger

    [Tooltip("Space kept between the visitor's body and the edge of any trigger when the chapter opens, metres.")]
    [SerializeField, Min(0f)] float _clearance = 0.3f;
    [SerializeField] string _playerTag = "Player";

    // Development toggle, set in Edit Mode and read when Play starts: an unticked scene is left off and the chapter
    // runs as if it were not there. The list fills itself from the child scenes.
    [Serializable]
    struct SceneToggle
    {
        [HideInInspector] public string name;
        public StoryScene scene;
        public bool included;
        [Tooltip("Seconds to wait after this Scene's Timeline finishes before returning to the chapter.")]
        [Min(0f)] public float endDelay;
        [Tooltip("Once finished, the scene's guide and trigger come back, and entering again replays it from the " +
                 "start. The chapter still ends when every scene has played once.")]
        public bool allowRetrigger;
    }

    [Tooltip("Untick a scene to leave it out of this chapter (development). Read when Play starts.")]
    [SerializeField] List<SceneToggle> _sceneToggles = new();

    [Tooltip("Optional. Hidden while the chapter plays, turned on once every scene has finished. The chapter then " +
             "finishes as usual, so it stays up for this chapter's End Delay on the Story Director.")]
    [SerializeField] GameObject _end;

    // The theme itself is started once by the Story Director; these Wwise states choose what it plays.
    [Header("Theme Music")]
    [Tooltip("Optional. The theme to play by how many scenes have finished, in any order: element 0 when the chapter " +
             "opens, element 1 once any one scene has finished, and so on. Replays do not count. A count with no " +
             "element sets nothing, so whatever was playing carries on (the next chapter's element 0 takes over).")]
    [FormerlySerializedAs("_progressStates")]
    [SerializeField] List<AK.Wwise.State> _themeAfterScenesDone = new();

    [Tooltip("Optional. The theme to play while a scene runs (e.g. None, to fade the theme out). When the scene " +
             "finishes, Theme After Scenes Done is set again for the new count.")]
    [FormerlySerializedAs("_themeDuringScene")]
    [SerializeField] AK.Wwise.State _themeDuringScene;

    StoryScene[] _scenes;
    StoryScene _activeScene;
    public StoryScene ActiveScene => _activeScene;
    public bool HasOpeningTheme => _themeAfterScenesDone.Count > 0 && _themeAfterScenesDone[0]?.IsValid() == true;
    int _pendingOtherGuides;
    bool _activeTimelineStarted;
    bool _activeTimelineFinished;
    bool _activeGuideFaded;
    bool _activeEndDelayElapsed;
    Coroutine _sceneEndDelay;

    // Designed local positions of every scene's Trigger and Guide, restored each time the chapter opens.
    readonly Dictionary<Transform, Vector3> _designed = new();

    void Awake()
    {
        if (_end != null) _end.SetActive(false);

        var included = new List<StoryScene>();
        foreach (var scene in GetComponentsInChildren<StoryScene>(includeInactive: true))
        {
            if (IsIncluded(scene)) included.Add(scene);
            else scene.gameObject.SetActive(false);
        }
        _scenes = included.ToArray();

        foreach (var scene in _scenes)
        {
            scene.Triggered += OnSceneTriggered;
            scene.Finished  += OnSceneFinished;
            scene.CanTrigger = _ => _activeScene == null;
            scene.AllowRetrigger = AllowRetrigger(scene);
            foreach (var spot in Spot(scene))
                if (spot != null) _designed[spot] = spot.localPosition;
        }
    }

    // A scene missing from the list (added since the list last filled) takes part.
    public bool IsIncluded(StoryScene scene)
    {
        foreach (var toggle in _sceneToggles)
            if (toggle.scene == scene) return toggle.included;
        return true;
    }

    // Keeps the toggle list matching the child scenes: new scenes arrive ticked, removed ones drop out, the rest keep
    // their tick. Only rewritten when something changed, so a prefab instance gains no needless overrides.
    void OnValidate()
    {
        var scenes = GetComponentsInChildren<StoryScene>(includeInactive: true);
        bool changed = scenes.Length != _sceneToggles.Count;
        for (int i = 0; !changed && i < scenes.Length; i++)
            changed = _sceneToggles[i].scene != scenes[i] || _sceneToggles[i].name != scenes[i].name;
        if (!changed) return;

        var synced = new List<SceneToggle>(scenes.Length);
        foreach (var scene in scenes)
            synced.Add(new SceneToggle
            {
                name = scene.name,
                scene = scene,
                included = IsIncluded(scene),
                endDelay = EndDelay(scene),
                allowRetrigger = AllowRetrigger(scene),
            });
        _sceneToggles = synced;
    }

    static Transform[] Spot(StoryScene scene) => new[]
    {
        scene.Trigger != null ? scene.Trigger.transform : null,
        scene.Guide   != null ? scene.Guide.transform   : null,
    };

    public override void Begin()
    {
        CancelSceneEndDelay();
        _activeScene = null;
        if (_end != null) _end.SetActive(false);
        if (_scenes.Length == 0)
        {
            Debug.LogWarning($"[Story] {name} has no scenes.");
            Finish();
            return;
        }

        KeepTriggersClearOfVisitor();

        foreach (var scene in _scenes)
        {
            bool alreadyActive = scene.gameObject.activeSelf;
            scene.ResetProgress();
            scene.gameObject.SetActive(true);
            if (alreadyActive) scene.ResumeWaiting();
        }
        SetThemeForScenesDone();
        LogSceneShortcuts();
    }

    // Development shortcut (Story Skipper, Shift + number): triggers the scene at this 0-based position among the
    // chapter's included scenes, as if the visitor had walked into it.
    public void TriggerScene(int index)
    {
        if (index < 0 || index >= _scenes.Length)
        {
            Debug.Log($"[Story] {name} has no scene {index + 1} (it has {_scenes.Length}).");
            return;
        }
        _scenes[index].TriggerNow();
    }

    void LogSceneShortcuts()
    {
        var keys = new System.Text.StringBuilder($"[Story] {name} scenes:");
        for (int i = 0; i < _scenes.Length && i < 9; i++)
            keys.Append($"  Shift+{i + 1} {_scenes[i].name}");
        Debug.Log(keys.ToString());
    }

    // A scene playing → skip that scene (the chapter then carries on as usual); otherwise skip the whole chapter.
    public override void Skip()
    {
        if (_activeScene == null)
        {
            Finish();
            return;
        }
        if (!_activeScene.Ended)
        {
            _activeScene.Skip();
            return;
        }

        // The Timeline has ended and only its configured interval remains: Skip removes that interval.
        CancelSceneEndDelay();
        _activeEndDelayElapsed = true;
        TryCompleteScene(_activeScene);
    }

    void OnSceneTriggered(StoryScene triggered)
    {
        _activeScene = triggered;
        if (_themeDuringScene != null && _themeDuringScene.IsValid())
        {
            Debug.Log($"[Story] {name}: {triggered.name} playing, theme {_themeDuringScene.Name}.");
            _themeDuringScene.SetValue();
        }
        _activeTimelineStarted = false;
        _activeTimelineFinished = false;
        _activeGuideFaded = false;
        _activeEndDelayElapsed = false;
        CancelSceneEndDelay();
        _pendingOtherGuides = 0;

        foreach (var scene in _scenes)
            if (scene != triggered && scene.CanWait && scene.gameObject.activeInHierarchy)
                _pendingOtherGuides++;

        triggered.FadeOutGuide(true, () =>
        {
            if (_activeScene != triggered) return;
            _activeGuideFaded = true;
            TryCompleteScene(triggered);
        });

        foreach (var scene in _scenes)
        {
            if (scene == triggered || !scene.CanWait || !scene.gameObject.activeInHierarchy) continue;
            scene.FadeOutGuide(false, () =>
            {
                if (_activeScene != triggered) return;
                scene.gameObject.SetActive(false);
                _pendingOtherGuides--;
                TryStartTimeline(triggered);
            });
        }
        TryStartTimeline(triggered);
    }

    void TryStartTimeline(StoryScene triggered)
    {
        if (_activeScene != triggered || _activeTimelineStarted || _pendingOtherGuides > 0) return;
        _activeTimelineStarted = true;
        triggered.StartTimeline();
    }

    void OnSceneFinished(StoryScene finished)
    {
        if (_activeScene != finished) return;
        _activeTimelineFinished = true;
        float delay = EndDelay(finished);
        if (delay <= 0f)
        {
            _activeEndDelayElapsed = true;
            TryCompleteScene(finished);
            return;
        }
        _sceneEndDelay = StartCoroutine(CompleteSceneAfterDelay(finished, delay));
    }

    IEnumerator CompleteSceneAfterDelay(StoryScene finished, float delay)
    {
        yield return new WaitForSeconds(delay);
        _sceneEndDelay = null;
        if (_activeScene != finished) yield break;
        _activeEndDelayElapsed = true;
        TryCompleteScene(finished);
    }

    void TryCompleteScene(StoryScene finished)
    {
        if (_activeScene != finished || !_activeTimelineFinished || !_activeGuideFaded || !_activeEndDelayElapsed)
            return;
        CompleteScene(finished);
    }

    void CompleteScene(StoryScene finished)
    {
        CancelSceneEndDelay();
        _activeScene = null;
        finished.gameObject.SetActive(false);
        SetThemeForScenesDone();

        bool allDone = true;
        foreach (var scene in _scenes)
            if (!scene.Done) allDone = false;
        if (allDone)
        {
            Finish();
            return;
        }

        // Scenes still to play, and finished scenes that allow a retrigger, wait again.
        foreach (var scene in _scenes)
        {
            if (!scene.CanWait) continue;
            if (scene.gameObject.activeSelf) scene.ResumeWaiting();
            else scene.gameObject.SetActive(true);
        }
    }

    // Desktop testing can skip during the guide fade as well as during the Timeline.
    public void SkipScene()
    {
        var scene = _activeScene;
        if (scene == null) return;
        if (!scene.Ended) scene.Skip();
        if (_activeScene != scene) return;
        _activeGuideFaded = true;
        _activeEndDelayElapsed = true;
        TryCompleteScene(scene);
    }

    public void SkipChapter()
    {
        CancelSceneEndDelay();
        _activeScene = null;
        foreach (var scene in _scenes) scene.gameObject.SetActive(false);
        Finish();
    }

    // Shows the End object (if any) before handing back to the Story Director.
    void Finish()
    {
        if (_end != null)
        {
            _end.SetActive(true);
            Debug.Log($"[Story] {name}: {_end.name} shown.");
        }
        RaiseFinished();
    }

    void CancelSceneEndDelay()
    {
        if (_sceneEndDelay != null) StopCoroutine(_sceneEndDelay);
        _sceneEndDelay = null;
    }

    // Sets the state for the number of scenes finished so far (each scene counts once, whatever the order).
    void SetThemeForScenesDone()
    {
        int done = 0;
        foreach (var scene in _scenes)
            if (scene.Done) done++;
        if (done >= _themeAfterScenesDone.Count) return;
        var state = _themeAfterScenesDone[done];
        if (state == null || !state.IsValid()) return;
        Debug.Log($"[Story] {name}: {done} scene(s) finished, theme {state.Name}.");
        state.SetValue();
    }

    float EndDelay(StoryScene scene)
    {
        foreach (var toggle in _sceneToggles)
            if (toggle.scene == scene) return Mathf.Max(0f, toggle.endDelay);
        return 0f;
    }

    bool AllowRetrigger(StoryScene scene)
    {
        foreach (var toggle in _sceneToggles)
            if (toggle.scene == scene) return toggle.allowRetrigger;
        return false;
    }

    // ---- Keeping the triggers clear of the visitor when the chapter opens ----

    void KeepTriggersClearOfVisitor()
    {
        foreach (var pair in _designed)
            if (pair.Key != null) pair.Key.localPosition = pair.Value;

        var body = GameObject.FindWithTag(_playerTag);
        if (body == null) return;
        Vector3 visitor = body.transform.position;
        float bodyRadius = BodyRadius(body);

        var triggers = new List<(StoryScene scene, float reach)>();
        foreach (var scene in _scenes)
            if (scene.Trigger != null)
                triggers.Add((scene, TriggerRadius(scene.Trigger) + bodyRadius + _clearance));
        if (triggers.Count == 0 || Clearance(triggers, visitor, 0f) >= 0f) return;

        // Smallest turn that clears every trigger; failing that, the turn that leaves the most room.
        float angle = 0f, bestAngle = 0f, bestClearance = float.NegativeInfinity;
        bool cleared = false;
        for (float step = AngleStep; step <= 180f && !cleared; step += AngleStep)
        {
            foreach (float a in new[] { step, -step })
            {
                float c = Clearance(triggers, visitor, a);
                if (c > bestClearance) { bestClearance = c; bestAngle = a; }
                if (c >= 0f) { angle = a; cleared = true; break; }
            }
        }
        if (!cleared) angle = bestAngle;

        foreach (var (scene, _) in triggers)
            foreach (var spot in Spot(scene))
                if (spot != null) spot.position = Turned(spot.position, angle);

        // Anything still too close (a trigger near the centre) is pushed out to the edge of the visitor's reach, at
        // the spot nearest straight-away-from-the-visitor that does not overlap another trigger.
        int pushed = 0, overlapping = 0;
        foreach (var (scene, reach) in triggers)
        {
            Vector3 away = Flat(scene.Trigger.transform.position - visitor);
            float gap = away.magnitude;
            if (gap >= reach) continue;
            Vector3 dir = gap > 0.001f ? away / gap : Flat(scene.Trigger.transform.position - transform.position).normalized;
            if (dir == Vector3.zero) dir = Flat(transform.forward).normalized;

            Vector3 from = scene.Trigger.transform.position;
            Vector3 to = PushTarget(scene, triggers, visitor, dir, reach, from.y, out bool clear);
            if (!clear) overlapping++;
            foreach (var spot in Spot(scene))
                if (spot != null) spot.position += to - from;
            pushed++;
        }

        Debug.Log($"[Story] {name}: triggers turned {angle:0}° around the centre" +
                  (pushed > 0 ? $", {pushed} pushed away" : "") + " to clear the visitor." +
                  (overlapping > 0 ? $" {overlapping} could not avoid overlapping another trigger (room too small)." : ""));
    }

    // Where a trigger too close to the visitor goes: on the circle of its reach around the visitor, trying straight
    // away first, then PushStep further round each way. The first spot that keeps clear of every other trigger (their
    // radii not overlapping) wins; failing that, the spot that overlaps least.
    Vector3 PushTarget(StoryScene pushed, List<(StoryScene scene, float reach)> triggers, Vector3 visitor,
                       Vector3 away, float reach, float height, out bool clear)
    {
        float radius = TriggerRadius(pushed.Trigger);
        Vector3 best = default;
        float bestGap = float.NegativeInfinity;
        for (float step = 0f; step <= 180f; step += PushStep)
        {
            foreach (float a in step == 0f ? new[] { 0f } : new[] { step, -step })
            {
                Vector3 candidate = visitor + Quaternion.AngleAxis(a, transform.up) * away * reach;
                candidate.y = height;

                float gap = float.PositiveInfinity; // smallest space to another trigger's edge
                foreach (var (other, _) in triggers)
                    if (other != pushed)
                        gap = Mathf.Min(gap, Flat(candidate - other.Trigger.transform.position).magnitude
                                             - radius - TriggerRadius(other.Trigger));
                if (gap >= 0f) { clear = true; return candidate; }
                if (gap > bestGap) { bestGap = gap; best = candidate; }
            }
        }
        clear = false;
        return best;
    }

    // Smallest gap (negative = overlap) between the visitor and any trigger's reach, with the layout turned by angle.
    float Clearance(List<(StoryScene scene, float reach)> triggers, Vector3 visitor, float angle)
    {
        float min = float.PositiveInfinity;
        foreach (var (scene, reach) in triggers)
        {
            Vector3 p = Turned(scene.Trigger.transform.position, angle);
            min = Mathf.Min(min, Flat(p - visitor).magnitude - reach);
        }
        return min;
    }

    // Turns a point around the vertical axis through the chapter's origin (the room centre).
    Vector3 Turned(Vector3 point, float angle)
    {
        Vector3 centre = transform.position;
        return centre + Quaternion.AngleAxis(angle, transform.up) * (point - centre);
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // World radius of a trigger as it fires now (Room Scaled Ranges has already set it for the room).
    static float TriggerRadius(SceneTrigger trigger)
    {
        var s = trigger.transform.lossyScale;
        if (trigger.TryGetComponent<SphereCollider>(out var sphere)) // a sphere takes its largest scale axis
            return sphere.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        var box = trigger.GetComponent<Collider>().bounds.extents;
        return Mathf.Max(box.x, box.z);
    }

    static float BodyRadius(GameObject body)
    {
        if (!body.TryGetComponent<CapsuleCollider>(out var capsule)) return 0.2f;
        var s = body.transform.lossyScale;
        return capsule.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
    }
}
