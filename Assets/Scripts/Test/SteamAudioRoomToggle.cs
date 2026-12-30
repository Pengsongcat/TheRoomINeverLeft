using UnityEngine;
using UnityEngine.InputSystem;

// Test helper: a key that adds or removes this Steam Audio Dynamic Object from the acoustic simulation, to compare
// room reflections on and off while listening.
[RequireComponent(typeof(SteamAudio.SteamAudioDynamicObject))]
public sealed class SteamAudioRoomToggle : MonoBehaviour
{
    [Tooltip("Key that switches the room's reflections on and off in Play Mode.")]
    [SerializeField] Key _toggleKey = Key.R;

    SteamAudio.SteamAudioDynamicObject _room;

    void Awake() => _room = GetComponent<SteamAudio.SteamAudioDynamicObject>();

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || !keyboard[_toggleKey].wasPressedThisFrame) return;
        _room.enabled = !_room.enabled;
        Debug.Log($"[Steam Audio Room] Room {(_room.enabled ? "ON" : "OFF")}", this);
    }
}
