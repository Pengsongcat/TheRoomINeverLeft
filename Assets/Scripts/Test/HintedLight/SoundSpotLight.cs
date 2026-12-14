using UnityEngine;

// Lights a floor lamp while this source is sounding: fades in when sound starts, out after it stops, and
// breathes a little with loudness. Reads the source's output, so it works for Timeline-driven audio too.
[RequireComponent(typeof(AudioSource))]
public class SoundSpotLight : MonoBehaviour
{
    [Tooltip("Lamp that lights the floor where this sound is.")]
    [SerializeField] FloorSpotLight lamp;
    [Tooltip("Output level in dBFS below which the source counts as silent.")]
    [SerializeField] float silentDb = -64f;
    [Tooltip("Output level in dBFS that counts as fully loud.")]
    [SerializeField] float fullDb = -22f;
    [Tooltip("How much loudness moves the brightness while sounding. 0 = steady, 1 = follows loudness fully (flickers).")]
    [SerializeField, Range(0f, 1f)] float variation = 0.25f;
    [Tooltip("Seconds to fade in when the sound starts.")]
    [SerializeField, Min(0f)] float fadeIn = 0.5f;
    [Tooltip("Seconds to fade out after the sound stops. Longer bridges short gaps, e.g. between barks.")]
    [SerializeField, Min(0f)] float fadeOut = 1.5f;

    // Time constants for the loudness wobble: quick enough to follow phrases, slow enough not to flicker.
    const float LoudnessAttack = 0.15f;
    const float LoudnessRelease = 0.4f;

    readonly float[] samples = new float[256];
    AudioSource source;
    float presence;
    float loudness;

    void Awake()
    {
        source = GetComponent<AudioSource>();
        lamp.level = 0f;
    }

    void LateUpdate()
    {
        source.GetOutputData(samples, 0);
        float db = SoundLightMath.DbLevel(SoundLightMath.Rms(samples), silentDb, fullDb);
        presence = SoundLightMath.Smooth(presence, db > 0f ? 1f : 0f, fadeIn, fadeOut, Time.deltaTime);
        loudness = SoundLightMath.Smooth(loudness, db, LoudnessAttack, LoudnessRelease, Time.deltaTime);
        lamp.level = presence * (1f - variation + variation * loudness);
    }
}
