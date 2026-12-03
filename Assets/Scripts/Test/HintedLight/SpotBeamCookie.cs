using TRINL.Rendering;
using UnityEngine;

// Gives a URP spot light a real lamp's footprint: renders a lamp-head profile (uneven PAR oval,
// hot core, warmer edge, faint spill) into a cookie, multiplied by the tree
// shadow when that is on. Owns the light's cookie, so the tree shadow must not bind to this light.
[ExecuteAlways, RequireComponent(typeof(Light))]
public class SpotBeamCookie : MonoBehaviour
{
    [Tooltip("Tree shadow multiplied into the beam while that component is enabled. Leave its own Lights list empty.")]
    public TreeShadowCookie treeShadow;
    [SerializeField] Shader shader;

    [Header("Shape")]
    [Tooltip("Pool radius as a fraction of the outer spot cone. Below 1 leaves room for the halo.")]
    [Range(0.4f, 1f)] public float poolRadius = 0.82f;
    [Tooltip("Width of the soft edge, as a fraction of the pool radius. 0 = hard edge.")]
    [Range(0f, 0.6f)] public float edgeSoftness = 0.18f;
    [Tooltip("Oval stretch of a PAR lamp. 1 = round, higher = longer along the oval angle.")]
    [Range(1f, 1.6f)] public float ovalStretch = 1f;
    [Tooltip("Direction of the oval's long axis (degrees).")]
    [Range(0f, 180f)] public float ovalAngle = 0f;
    [Tooltip("How far the outline drifts in and out, as a fraction of the radius. 0 = clean outline.")]
    [Range(0f, 0.3f)] public float outlineWobble = 0f;
    [Tooltip("How many bumps around the outline. Higher = smaller, busier bumps.")]
    [Range(0.5f, 6f)] public float wobbleScale = 2f;

    [Header("Light inside the pool")]
    [Tooltip("How much brighter the centre is than the edge. 0 = even.")]
    [Range(0f, 1f)] public float hotCore = 0f;
    [Tooltip("Size of the hot core, as a fraction of the pool radius.")]
    [Range(0.15f, 1f)] public float coreSize = 0.45f;
    [Tooltip("Dim parts turn a deeper amber, bright parts paler. Same lamp colour; 0 = flat colour.")]
    [Range(0f, 1f)] public float edgeWarmth = 0f;
    [Tooltip("Faint spill just outside the outline (floor bounce, haze). 0 = clean black outside.")]
    [Range(0f, 0.5f)] public float halo = 0f;

    [Tooltip("Picks a different random outline.")]
    [Range(0, 50)] public int seed = 0;

    Light lamp;
    Material material;
    RenderTexture output;

    static readonly int ShadowTexId = Shader.PropertyToID("_ShadowTex");
    static readonly int ShapeId = Shader.PropertyToID("_Shape");
    static readonly int OvalId = Shader.PropertyToID("_Oval");
    static readonly int ToneId = Shader.PropertyToID("_Tone");

    void Reset() => shader = Shader.Find("Hidden/TRINL/SpotBeamCookie");

    void OnEnable()
    {
        lamp = GetComponent<Light>();
        Render();
    }

    void OnDisable()
    {
        if (lamp != null && lamp.cookie == output) lamp.cookie = null;
        DestroySafe(output);
        DestroySafe(material);
        output = null;
        material = null;
    }

    // After TreeShadowCookie's Update, so the tree pattern of this frame is used.
    void LateUpdate() => Render();

    public void Render()
    {
        if (shader == null || lamp == null) return;
        if (material == null) material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        if (output == null)
        {
            output = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "SpotBeamCookie",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
        }

        var tree = treeShadow != null && treeShadow.isActiveAndEnabled ? treeShadow.Output : null;
        material.SetTexture(ShadowTexId, tree);
        material.SetVector(ShapeId, new Vector4(tree != null ? 1f : 0f, poolRadius, edgeSoftness, seed));
        material.SetVector(OvalId, new Vector4(ovalStretch, ovalAngle * Mathf.Deg2Rad, outlineWobble, wobbleScale));
        material.SetVector(ToneId, new Vector4(hotCore, coreSize, edgeWarmth, halo));

        var previous = RenderTexture.active;
        Graphics.Blit(null, output, material);
        RenderTexture.active = previous;
        // URP's cookie atlas only recopies a RenderTexture when its update count changes.
        output.IncrementUpdateCount();
        if (lamp.cookie != output) lamp.cookie = output;
    }

    static void DestroySafe(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }
}
