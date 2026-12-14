using UnityEngine;

// Reward light for a scattered sound: while the listener is close enough to hear this source, its floor lamp
// fades in; out of range it fades out. "Close enough" is the source's own Max Distance (use Linear rolloff so
// the sound is silent beyond it), so the hearing range is set in one place.
[RequireComponent(typeof(AudioSource))]
public class SoundRevealLight : MonoBehaviour
{
    [Tooltip("Lamp that lights the floor where this sound is.")]
    [SerializeField] FloorSpotLight lamp;
    [Tooltip("Seconds for the light to fade fully in or out.")]
    [SerializeField, Min(0.01f)] float fadeSeconds = 1.5f;

    AudioSource source;
    Transform listener;

    void Awake()
    {
        source = GetComponent<AudioSource>();
        listener = FindAnyObjectByType<AudioListener>().transform;
        lamp.level = 0f;
    }

    void Update()
    {
        float range = source.maxDistance;
        bool heard = source.isPlaying &&
                     (listener.position - transform.position).sqrMagnitude < range * range;
        lamp.level = Mathf.MoveTowards(lamp.level, heard ? 1f : 0f, Time.deltaTime / fadeSeconds);
    }
}
