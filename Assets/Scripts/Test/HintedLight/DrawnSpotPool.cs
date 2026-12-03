using TRINL.Rendering;
using UnityEngine;

// Draws a spotlight pool straight onto a floor quad, as the alternative to the URP spot light.
// The angled look (stretch, egg shape, far-side dimming) is set directly instead of coming from a lamp position.
[ExecuteAlways, RequireComponent(typeof(Renderer))]
public class DrawnSpotPool : MonoBehaviour
{
    [Tooltip("Floor marker the pool is centred on.")]
    public Transform poolTarget;
    [Tooltip("Tree shadow laid over the pool while that component is enabled.")]
    public TreeShadowCookie treeShadow;
    [SerializeField] Shader shader;

    [Header("Shape")]
    [Tooltip("Pool radius across the light (m).")]
    [Range(.1f, 1.5f)] public float radius = .5f;
    [Tooltip("Width of the soft edge, as a fraction of the radius. 0 = hard edge.")]
    [Range(0f, .6f)] public float edgeSoftness = .15f;
    [Tooltip("How far the outline bulges in and out, as a fraction of the radius. With motion on, the bulges slide and swell slowly. 0 = clean outline.")]
    [Range(0f, .3f)] public float outlineWobble = .03f;
    [Tooltip("Picks a different random outline.")]
    [Range(0, 50)] public int seed;

    [Header("Spill")]
    [Tooltip("Turns the outlined pool into an edgeless spill that keeps fading well past the radius. 0 = pool with an edge, 1 = no edge at all.")]
    [Range(0f, 1f)] public float spread = .85f;
    [Tooltip("Bends the shape into an uneven puddle. 0 = clean oval.")]
    [Range(0f, 1f)] public float irregularity = .6f;
    [Tooltip("Strength of the fine dapples inside the light. 0 = none.")]
    [Range(0f, 1f)] public float finePatches = .5f;
    [Tooltip("How many fine dapples fit in one metre. Higher = smaller.")]
    [Range(1f, 12f)] public float fineScale = 6f;
    [Tooltip("Strength of the coarse blotches inside the light. 0 = none.")]
    [Range(0f, 1f)] public float coarsePatches = .5f;
    [Tooltip("How many coarse blotches fit in one metre. Higher = smaller.")]
    [Range(.3f, 4f)] public float coarseScale = 1.2f;

    [Header("Motion (each 0 = still)")]
    [Tooltip("How fast the fine dapples change in place, like a water surface shifting. They do not slide across the floor.")]
    [Range(0f, 1f)] public float fineEvolve = .2f;
    [Tooltip("How fast the coarse blotches change in place.")]
    [Range(0f, 1f)] public float coarseEvolve = .08f;
    [Tooltip("How fast the puddle's overall shape (Irregularity) slowly reshapes.")]
    [Range(0f, .2f)] public float shapeMorph = .036f;
    [Tooltip("How fast the outline bulges (Outline wobble) slide around the edge and swell or settle.")]
    [Range(0f, .2f)] public float wobbleSpeed = .036f;
    [Tooltip("How much the outline bulges grow and shrink over time, as a fraction of Outline wobble. 0 = constant size.")]
    [Range(0f, 1f)] public float wobbleSwell = .5f;
    [Tooltip("How much the whole light swells and fades, like clouds thinning and thickening. 0 = steady.")]
    [Range(0f, .5f)] public float breathing = .2f;
    [Tooltip("How fast the brightness swells and fades (Breathing).")]
    [Range(0f, .2f)] public float breathingSpeed = .045f;

    [Header("Angle")]
    [Tooltip("Compass direction the light comes from (degrees, 0 = from +Z). The pool stretches away from it.")]
    [Range(0f, 360f)] public float lightFrom = 180f;
    [Tooltip("How much the pool is stretched along the light. 1 = straight down, higher = lower, more raking light.")]
    [Range(1f, 2.5f)] public float stretch = 1.4f;
    [Tooltip("Far side wider (positive) or narrower (negative) than the near side. 0 = plain oval.")]
    [Range(-.8f, .8f)] public float egg = .2f;
    [Tooltip("How much darker the far side is than the near side. 0 = even.")]
    [Range(0f, .9f)] public float farDim = .4f;

    [Header("Light")]
    [Tooltip("Lamp colour.")]
    public Color color = new(1f, .85f, .65f);
    [Tooltip("Brightness of the pool centre.")]
    [Range(0f, 2f)] public float intensity = .85f;
    [Tooltip("How much brighter the centre is than the edge. 0 = even.")]
    [Range(0f, 1f)] public float hotCore = .8f;
    [Tooltip("Size of the hot core, as a fraction of the radius.")]
    [Range(.15f, 1f)] public float coreSize = .35f;
    [Tooltip("Dim parts turn a deeper amber, bright parts paler. 0 = flat colour.")]
    [Range(0f, 1f)] public float edgeWarmth = .8f;

    Renderer surface;
    Material material;

    static readonly int ShadowTexId = Shader.PropertyToID("_ShadowTex");
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int TargetId = Shader.PropertyToID("_Target");
    static readonly int ShapeId = Shader.PropertyToID("_Shape");
    static readonly int SlantId = Shader.PropertyToID("_Slant");
    static readonly int ToneId = Shader.PropertyToID("_Tone");
    static readonly int SpillId = Shader.PropertyToID("_Spill");
    static readonly int MotionId = Shader.PropertyToID("_Motion");
    static readonly int CoarseId = Shader.PropertyToID("_Coarse");
    // Each motion runs on its own clock and accumulates, so changing a speed never makes the pattern jump.
    float fineClock;
    float coarseClock;
    float morph;
    float wobbleClock;
    float breathClock;

    void Reset() => shader = Shader.Find("TRINL/Drawn Spot Pool");

    void OnEnable()
    {
        surface = GetComponent<Renderer>();
        if (shader == null) return;
        if (material == null) material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        surface.sharedMaterial = material;
        surface.enabled = true;
    }

    void OnDisable()
    {
        if (surface != null) surface.enabled = false;
    }

    void OnDestroy()
    {
        if (material == null) return;
        if (Application.isPlaying) Destroy(material);
        else DestroyImmediate(material);
    }

    void LateUpdate()
    {
        if (material == null || poolTarget == null) return;
        var target = poolTarget.position;
        float a = lightFrom * Mathf.Deg2Rad;
        // The light travels away from where it comes from.
        var travel = new Vector2(-Mathf.Sin(a), -Mathf.Cos(a));
        var tree = treeShadow != null && treeShadow.isActiveAndEnabled ? treeShadow.Output : null;

        float dt = Application.isPlaying ? Time.deltaTime : 0f;
        // Each clock steps through slow random curves at its own speed.
        fineClock += fineEvolve * dt;
        coarseClock += coarseEvolve * dt;
        morph += shapeMorph * dt;
        wobbleClock += wobbleSpeed * dt;
        breathClock += breathingSpeed * dt;
        float bulge = 1f + wobbleSwell * (Mathf.PerlinNoise(wobbleClock + 19.3f, seed * .61f) * 2f - 1f);
        float swell = 1f + breathing * (Mathf.PerlinNoise(breathClock, seed * .37f) * 2f - 1f);

        material.SetTexture(ShadowTexId, tree);
        material.SetColor(ColorId, color * (intensity * swell));
        material.SetVector(TargetId, new Vector4(target.x, target.z, travel.x, travel.y));
        material.SetVector(ShapeId, new Vector4(radius, edgeSoftness, outlineWobble * bulge, seed));
        material.SetVector(SlantId, new Vector4(stretch, egg, farDim, 0f));
        material.SetVector(ToneId, new Vector4(hotCore, coreSize, edgeWarmth, tree != null ? 1f : 0f));
        material.SetVector(SpillId, new Vector4(spread, irregularity, finePatches, fineScale));
        material.SetVector(CoarseId, new Vector4(coarsePatches, coarseScale, 0f, 0f));
        material.SetVector(MotionId, new Vector4(fineClock, coarseClock, morph, wobbleClock));
    }
}
