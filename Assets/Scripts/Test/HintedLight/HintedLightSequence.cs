using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.XR;

public class HintedLightSequence : MonoBehaviour
{
    [Serializable]
    class Segment
    {
        public Renderer hintedLight;
        public AudioSource narration;
        [Tooltip("Start position in the narration recording, in seconds.")]
        [Min(0f)] public float narrationStart;
        [Tooltip("End position in the recording, in seconds. Zero plays to the end.")]
        [Min(0f)] public float narrationEnd;
        [Tooltip("Optional local soundscape timeline. Starts on arrival and plays through its last cue.")]
        public PlayableDirector soundscapeTimeline;
        public AudioSource[] soundscape;
        public Renderer[] soundLights;
    }

    [SerializeField] Transform visitor;
    [Tooltip("Wait for a tracked headset and place the sequence at its starting position and heading. Uses floor tracking.")]
    [SerializeField] bool placeAtHeadsetStart;
    [SerializeField] AudioSource guidingSound;
    [SerializeField] AudioSource ambience;
    [Tooltip("Seconds of ambience after reaching the guide before the first light begins to appear.")]
    [SerializeField, Min(0f)] float firstLightDelay;
    [Tooltip("Seconds to listen to the local soundscape after reaching each light before narration starts.")]
    [SerializeField, Min(0f)] float narrationDelay;
    [SerializeField] Segment[] segments;
    [Tooltip("Ground distance in metres from the guiding sound or current light centre that counts as arrival.")]
    [SerializeField, Min(0.05f)] float arrivalRadius = 0.39f;
    [Tooltip("Seconds for the lights and soundscape to fade in or out.")]
    [SerializeField, Min(0f)] float fadeSeconds = 0.75f;
    [Tooltip("Keep each segment's soundscape playing while its light fades. All segment audio fades at the end of the scene.")]
    [SerializeField] bool keepSoundscapeBetweenSegments;

    static readonly int Level = Shader.PropertyToID("_Level");
    MaterialPropertyBlock block;

    IEnumerator Start()
    {
        block = new MaterialPropertyBlock();
        foreach (var segment in segments)
        {
            SetLight(segment.hintedLight, 0f);
            foreach (var light in segment.soundLights) SetLight(light, 0f);
        }

        if (placeAtHeadsetStart)
        {
            yield return new WaitUntil(HeadsetTracked);
            // Let the camera rig apply the first valid tracking pose.
            yield return new WaitForEndOfFrame();
            var position = visitor.position;
            transform.position = new Vector3(position.x, transform.position.y, position.z);
            transform.rotation = Quaternion.Euler(0f, visitor.eulerAngles.y, 0f);
        }

        guidingSound.Play();
        Debug.Log("[Hinted Light] Find the guiding sound.");
        yield return new WaitUntil(() => Arrived(guidingSound.transform));
        StartCoroutine(FadeAudio(guidingSound, 0f));
        FadeInAudio(ambience);
        if (firstLightDelay > 0f) yield return new WaitForSeconds(firstLightDelay);

        for (int i = 0; i < segments.Length; i++)
        {
            Segment segment = segments[i];
            Debug.Log($"[Hinted Light] Find light {i + 1}.");
            Coroutine reveal = StartCoroutine(FadeLight(segment.hintedLight, 1f));
            yield return new WaitUntil(() => Arrived(segment.hintedLight.transform));
            StopCoroutine(reveal);
            StartCoroutine(FadeLight(segment.hintedLight, 0f));
            foreach (var source in segment.soundscape) FadeInAudio(source);
            foreach (var light in segment.soundLights) StartCoroutine(FadeLight(light, 1f));
            if (segment.soundscapeTimeline) segment.soundscapeTimeline.Play();
            if (narrationDelay > 0f) yield return new WaitForSeconds(narrationDelay);
            segment.narration.time = segment.narrationStart;
            segment.narration.Play();
            Debug.Log($"[Hinted Light] Segment {i + 1} started.");
            yield return null;
            yield return new WaitWhile(() => segment.narration.isPlaying &&
                (segment.narrationEnd <= 0f || segment.narration.time < segment.narrationEnd));
            segment.narration.Stop();
            if (segment.soundscapeTimeline)
                yield return new WaitWhile(() => segment.soundscapeTimeline.state == PlayState.Playing);

            foreach (var light in segment.soundLights) StartCoroutine(FadeLight(light, 0f));
            if (!keepSoundscapeBetweenSegments)
                foreach (var source in segment.soundscape) StartCoroutine(FadeAudio(source, 0f));
        }

        if (keepSoundscapeBetweenSegments)
            foreach (var segment in segments)
                foreach (var source in segment.soundscape) StartCoroutine(FadeAudio(source, 0f));
        yield return FadeAudio(ambience, 0f);
        Debug.Log("[Hinted Light] Scene complete.");
    }

    static bool HeadsetTracked()
    {
        var headset = InputDevices.GetDeviceAtXRNode(XRNode.Head);
        return headset.TryGetFeatureValue(CommonUsages.trackingState, out InputTrackingState state) &&
               (state & InputTrackingState.Position) != 0;
    }

    bool Arrived(Transform destination)
    {
        Vector3 offset = visitor.position - destination.position;
        offset.y = 0f;
        return offset.sqrMagnitude <= arrivalRadius * arrivalRadius;
    }

    void FadeInAudio(AudioSource source)
    {
        float volume = source.volume;
        source.volume = 0f;
        source.Play();
        StartCoroutine(FadeAudio(source, volume));
    }

    IEnumerator FadeAudio(AudioSource source, float target)
    {
        yield return Fade(source.volume, target, value => source.volume = value);
        if (target == 0f) source.Stop();
    }

    IEnumerator FadeLight(Renderer light, float target)
    {
        light.GetPropertyBlock(block);
        float start = block.GetFloat(Level);
        yield return Fade(start, target * light.sharedMaterial.GetFloat(Level), value => SetLight(light, value));
    }

    void SetLight(Renderer light, float value)
    {
        block.SetFloat(Level, value);
        light.SetPropertyBlock(block);
    }

    IEnumerator Fade(float start, float target, Action<float> apply)
    {
        for (float elapsed = 0f; elapsed < fadeSeconds; elapsed += Time.deltaTime)
        {
            apply(Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, elapsed / fadeSeconds)));
            yield return null;
        }
        apply(target);
    }
}
