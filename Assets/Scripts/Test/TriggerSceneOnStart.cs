using UnityEngine;

// Test helper: starts a story scene as soon as it is waiting, so its Timeline plays without walking to the guide
// sound. Same as pressing its Story Skipper shortcut (Shift + number) once. Deactivate this object for the normal flow.
public sealed class TriggerSceneOnStart : MonoBehaviour
{
    [Tooltip("Story scene to start as soon as it is waiting for the visitor.")]
    [SerializeField] StoryScene _scene;

    bool _done;

    void Update()
    {
        if (_done || _scene == null || !_scene.isActiveAndEnabled) return;
        _done = true;
        _scene.TriggerNow();
    }
}
