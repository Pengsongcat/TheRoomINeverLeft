using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// A stage spot light drawn by the floor shader (TRINL/Floor Spot Light) instead of a URP light.
// Each frame the occluders are rendered from the lamp into a depth map; the floor shader uses it for a
// PCSS shadow: sharp where an occluder meets the floor, softer the higher above the floor it is.
// Put this on the lamp object: its position is the lamp, Aim Target sets where it points.
// Several lamps can be lit at once (up to MaxLamps); lamps at zero Level cost nothing.
[ExecuteAlways]
public class FloorSpotLight : MonoBehaviour
{
    // The floor shader holds a fixed number of lamps. Lamps beyond this are skipped while lit.
    public const int MaxLamps = 6;

    [Tooltip("Point on the floor the lamp aims at. Move the lamp or this target to angle the light and stretch the shadows.")]
    public Transform aimTarget;
    [SerializeField] Shader depthShader;

    [Header("Light Pool")]
    [Tooltip("Colour of the light.")]
    public Color color = new(1f, .96f, .9f);
    [Tooltip("Brightness at the aim point if the light fell straight down. Farther parts of an angled pool get dimmer, as with a real lamp.")]
    [Range(0f, 4f)] public float intensity = .7f;
    [Tooltip("Fade multiplier on Intensity, driven by scripts for fade in and out. 0 = off and not rendered at all.")]
    [Range(0f, 1f)] public float level = 1f;
    // Second fade multiplier, set every frame by another script than the one driving Level (e.g. VisitorLamp's area limit). Not saved.
    [System.NonSerialized] public float dim = 1f;
    [Tooltip("Full width of the light cone (degrees).")]
    [Range(5f, 150f)] public float coneAngle = 40f;
    [Tooltip("Width of the soft rim of the pool, as a fraction of the cone. 0 = hard edge.")]
    [Range(0f, 1f)] public float edgeSoftness = .15f;
    [Tooltip("Distance from the lamp (m) at which the light has faded to nothing, along with any shadow in it. 0 = no limit.")]
    [Min(0f)] public float range;

    [Header("Shadow")]
    [Tooltip("Objects that cast shadows from this lamp. Set their Cast Shadows to Shadows Only to hide them from the projection while they still cast here.")]
    public Renderer[] occluders;
    [Tooltip("Radius of the lamp opening (m). Bigger = wider soft edge on shadows far from the floor. 0 = hard shadows everywhere.")]
    [Range(0f, .5f)] public float lampSize = .12f;
    [Tooltip("How dark the shadow is. 0 = no shadow, 1 = no light at all inside it.")]
    [Range(0f, 1f)] public float shadowStrength = 1f;
    [Tooltip("Pixels per side of the occluder depth map. Higher = finer detail near the contact point, more GPU memory. Lit lamps share the largest value.")]
    public int shadowResolution = 1024;

    const float Near = .05f;
    const float Far = 20f;

    static readonly int LampPosId = Shader.PropertyToID("_FSL_LampPos");
    static readonly int LampFwdId = Shader.PropertyToID("_FSL_LampFwd");
    static readonly int CountId = Shader.PropertyToID("_FSL_Count");
    static readonly int LampPosArrayId = Shader.PropertyToID("_FSL_LampPosArray");
    static readonly int LampFwdArrayId = Shader.PropertyToID("_FSL_LampFwdArray");
    static readonly int LampVPArrayId = Shader.PropertyToID("_FSL_LampVPArray");
    static readonly int LightArrayId = Shader.PropertyToID("_FSL_LightArray");
    static readonly int ConeArrayId = Shader.PropertyToID("_FSL_ConeArray");
    static readonly int ShadowArrayId = Shader.PropertyToID("_FSL_ShadowArray");
    static readonly int DepthId = Shader.PropertyToID("_FSL_Depth");

    static readonly List<FloorSpotLight> lamps = new();
    static readonly Vector4[] positions = new Vector4[MaxLamps];
    static readonly Vector4[] forwards = new Vector4[MaxLamps];
    static readonly Matrix4x4[] viewProjections = new Matrix4x4[MaxLamps];
    static readonly Vector4[] lights = new Vector4[MaxLamps];
    static readonly Vector4[] cones = new Vector4[MaxLamps];
    static readonly Vector4[] shadows = new Vector4[MaxLamps];
    static RenderTexture depth;
    static Material depthMaterial;
    static CommandBuffer cmd;

    void OnEnable()
    {
        if (lamps.Count == 0) RenderPipelineManager.beginContextRendering += Render;
        lamps.Add(this);
    }

    void OnDisable()
    {
        lamps.Remove(this);
        if (lamps.Count > 0) return;
        RenderPipelineManager.beginContextRendering -= Render;
        if (depth) { depth.Release(); DestroyImmediate(depth); }
        if (depthMaterial) DestroyImmediate(depthMaterial);
        cmd?.Release();
        cmd = null;
        // Without a lamp the floor shader gets no light.
        Shader.SetGlobalInt(CountId, 0);
    }

    // Below this a lamp is invisible; treating it as off frees its slot (smoothed fades never reach exactly 0).
    const float Invisible = 1e-3f;

    float Brightness => intensity * level * dim;
    bool Lit => Brightness > Invisible;

    // Brightest first, so lamps fading out never take a slot from one fading in.
    static readonly Comparison<FloorSpotLight> ByBrightness = (a, b) => b.Brightness.CompareTo(a.Brightness);

    Vector3 Forward => aimTarget && aimTarget.position != transform.position
        ? (aimTarget.position - transform.position).normalized
        : transform.forward;

    static void Render(ScriptableRenderContext context, List<Camera> cameras)
    {
        lamps.Sort(ByBrightness);
        int count = 0;
        int resolution = 128;
        Shader shader = null;
        foreach (var lamp in lamps)
        {
            if (!lamp.Lit || count == MaxLamps) continue;
            resolution = Mathf.Max(resolution, lamp.shadowResolution);
            if (lamp.depthShader) shader = lamp.depthShader;
            count++;
        }
        Shader.SetGlobalInt(CountId, count);
        if (count == 0 || !shader) return;

        int size = Mathf.Clamp(Mathf.ClosestPowerOfTwo(resolution), 128, 4096);
        if (!depth || depth.width != size)
        {
            if (depth) { depth.Release(); DestroyImmediate(depth); }
            depth = new RenderTexture(size, size, 24, RenderTextureFormat.RFloat)
            {
                name = "Floor Spot Light Depth", dimension = TextureDimension.Tex2DArray, volumeDepth = MaxLamps,
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
        }
        if (!depthMaterial) depthMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        cmd ??= new CommandBuffer { name = "Floor Spot Light Occluders" };
        cmd.Clear();

        int slot = 0;
        foreach (var lamp in lamps)
        {
            if (!lamp.Lit || slot == MaxLamps) continue;
            lamp.Draw(slot++, size);
        }
        Graphics.ExecuteCommandBuffer(cmd);

        Shader.SetGlobalVectorArray(LampPosArrayId, positions);
        Shader.SetGlobalVectorArray(LampFwdArrayId, forwards);
        Shader.SetGlobalMatrixArray(LampVPArrayId, viewProjections);
        Shader.SetGlobalVectorArray(LightArrayId, lights);
        Shader.SetGlobalVectorArray(ConeArrayId, cones);
        Shader.SetGlobalVectorArray(ShadowArrayId, shadows);
        Shader.SetGlobalTexture(DepthId, depth);
    }

    // Fills this lamp's shader slot and queues its occluder depth into that slice of the depth array.
    void Draw(int slot, int size)
    {
        var position = transform.position;
        var forward = Forward;
        var up = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > .99f ? Vector3.forward : Vector3.up;
        // Camera-style view matrix: looks down -z.
        var view = Matrix4x4.TRS(position, Quaternion.LookRotation(forward, up), new Vector3(1f, 1f, -1f)).inverse;
        // The depth map covers the cone plus the shadow blur reaching just outside it.
        float fov = Mathf.Min(coneAngle * 1.15f + 4f, 160f);
        var projection = Matrix4x4.Perspective(fov, 1f, Near, Far);

        positions[slot] = position;
        forwards[slot] = forward;
        viewProjections[slot] = projection * view;
        float aimDistance = aimTarget ? Vector3.Distance(aimTarget.position, position) : 1f;
        var c = color.linear;
        lights[slot] = new Vector4(c.r, c.g, c.b, intensity * level * dim * aimDistance * aimDistance);
        float outer = Mathf.Cos(coneAngle * .5f * Mathf.Deg2Rad);
        float inner = Mathf.Cos(coneAngle * .5f * (1f - edgeSoftness) * Mathf.Deg2Rad);
        cones[slot] = new Vector4(outer, Mathf.Max(inner, outer + 1e-4f), Mathf.Tan(fov * .5f * Mathf.Deg2Rad), range);
        shadows[slot] = new Vector4(lampSize, shadowStrength, 1f / size, Near);

        cmd.SetRenderTarget(depth, 0, CubemapFace.Unknown, slot);
        cmd.ClearRenderTarget(true, true, new Color(Far, 0f, 0f, 0f));
        cmd.SetViewProjectionMatrices(view, projection);
        cmd.SetGlobalVector(LampPosId, position);
        cmd.SetGlobalVector(LampFwdId, forward);
        if (occluders != null)
            foreach (var r in occluders)
                // An occluder around the lamp itself would block every direction, so it casts nothing until the lamp leaves it.
                if (r && r.enabled && r.gameObject.activeInHierarchy && !r.bounds.Contains(position))
                    for (int i = 0; i < r.sharedMaterials.Length; i++)
                        cmd.DrawRenderer(r, depthMaterial, i, 0);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, .85f, .5f);
        Gizmos.DrawWireSphere(transform.position, Mathf.Max(lampSize, .03f));
        if (aimTarget) Gizmos.DrawLine(transform.position, aimTarget.position);
    }
}
