using UnityEngine;
using UnityEngine.Playables;

[RequireComponent(typeof(Renderer))]
public class SoundscapeFloorLight : MonoBehaviour
{
    [Tooltip("Output level in dBFS where the light first becomes visible. Lower values reveal quieter sounds.")]
    [SerializeField] float silentDb = -64f;
    [Tooltip("Output level in dBFS that gives full brightness. Raise it to preserve more variation in loud sounds.")]
    [SerializeField] float fullDb = -22f;

    static readonly int Level = Shader.PropertyToID("_Level");
    readonly float[] samples = new float[256];
    MaterialPropertyBlock block;
    Renderer spot;
    AudioSource source;
    PlayableDirector director;
    float brightness;

    void Awake()
    {
        spot = GetComponent<Renderer>();
        source = GetComponentInParent<AudioSource>();
        director = GetComponentInParent<PlayableDirector>();
        block = new MaterialPropertyBlock();
        spot.enabled = false;
    }

    void LateUpdate()
    {
        if (director.state != PlayState.Playing)
        {
            spot.enabled = false;
            brightness = 0f;
            return;
        }

        source.GetOutputData(samples, 0);
        float target = SoundLightMath.DbLevel(SoundLightMath.Rms(samples), silentDb, fullDb);
        brightness = SoundLightMath.Smooth(brightness, target, 0.075f, 0.22f, Time.deltaTime);
        spot.enabled = brightness > 0.005f;
        block.SetFloat(Level, brightness * spot.sharedMaterial.GetFloat(Level));
        spot.SetPropertyBlock(block);
    }
}
