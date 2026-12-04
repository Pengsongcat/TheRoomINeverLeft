using UnityEngine;
using UnityEngine.Rendering;

// A stage spot light drawn by the floor shader (TRINL/Floor Spot Light) instead of a URP light.
// Each frame the occluders are rendered from the lamp into a depth map; the floor shader uses it for a
// PCSS shadow: sharp where an occluder meets the floor, softer the higher above the floor it is.
// Put this on the lamp object: its position is the lamp, Aim Target sets where it points.
[ExecuteAlways]
public class FloorSpotLight : MonoBehaviour
{
    [Tooltip("Point on the floor the lamp aims at. Move the lamp or this target to angle the light and stretch the shadows.")]
    public Transform aimTarget;
    [SerializeField] Shader depthShader;

    [Header("Light Pool")]
    [Tooltip("Colour of the light.")]
    public Color color = new(1f, .96f, .9f);
    [Tooltip("Brightness at the aim point if the light fell straight down. Farther parts of an angled pool get dimmer, as with a real lamp.")]
    [Range(0f, 4f)] public float intensity = .7f;
    [Tooltip("Full width of the light cone (degrees).")]
    [Range(5f, 120f)] public float coneAngle = 40f;
    [Tooltip("Width of the soft rim of the pool, as a fraction of the cone. 0 = hard edge.")]
    [Range(0f, 1f)] public float edgeSoftness = .15f;

    [Header("Shadow")]
    [Tooltip("Objects that cast shadows from this lamp. Set their Cast Shadows to Shadows Only to hide them from the projection while they still cast here.")]
    public Renderer[] occluders;
    [Tooltip("Radius of the lamp opening (m). Bigger = wider soft edge on shadows far from the floor. 0 = hard shadows everywhere.")]
    [Range(0f, .5f)] public float lampSize = .12f;
    [Tooltip("How dark the shadow is. 0 = no shadow, 1 = no light at all inside it.")]
    [Range(0f, 1f)] public float shadowStrength = 1f;
    [Tooltip("Pixels per side of the occluder depth map. Higher = finer detail near the contact point, more GPU memory.")]
    public int shadowResolution = 1024;

    const float Near = .05f;
    const float Far = 20f;

    static readonly int LampPosId = Shader.PropertyToID("_FSL_LampPos");
    static readonly int LampFwdId = Shader.PropertyToID("_FSL_LampFwd");
    static readonly int LampVPId = Shader.PropertyToID("_FSL_LampVP");
    static readonly int LightId = Shader.PropertyToID("_FSL_Light");
    static readonly int ConeId = Shader.PropertyToID("_FSL_Cone");
    static readonly int ShadowId = Shader.PropertyToID("_FSL_Shadow");
    static readonly int DepthId = Shader.PropertyToID("_FSL_Depth");

    RenderTexture depth;
    Material depthMaterial;
    CommandBuffer cmd;

    void OnEnable()
    {
        RenderPipelineManager.beginContextRendering += Render;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginContextRendering -= Render;
        if (depth) { depth.Release(); DestroyImmediate(depth); }
        if (depthMaterial) DestroyImmediate(depthMaterial);
        cmd?.Release();
        cmd = null;
        // Without a lamp the floor shader gets no light.
        Shader.SetGlobalVector(LightId, Vector4.zero);
    }

    Vector3 Forward => aimTarget && aimTarget.position != transform.position
        ? (aimTarget.position - transform.position).normalized
        : transform.forward;

    void Render(ScriptableRenderContext context, System.Collections.Generic.List<Camera> cameras)
    {
        if (!depthShader) return;
        int size = Mathf.Clamp(Mathf.ClosestPowerOfTwo(shadowResolution), 128, 4096);
        if (!depth || depth.width != size)
        {
            if (depth) { depth.Release(); DestroyImmediate(depth); }
            depth = new RenderTexture(size, size, 24, RenderTextureFormat.RFloat) { name = "Floor Spot Light Depth", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        }
        if (!depthMaterial) depthMaterial = new Material(depthShader) { hideFlags = HideFlags.HideAndDontSave };
        cmd ??= new CommandBuffer { name = "Floor Spot Light Occluders" };

        var position = transform.position;
        var forward = Forward;
        var up = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > .99f ? Vector3.forward : Vector3.up;
        // Camera-style view matrix: looks down -z.
        var view = Matrix4x4.TRS(position, Quaternion.LookRotation(forward, up), new Vector3(1f, 1f, -1f)).inverse;
        // The depth map covers the cone plus the shadow blur reaching just outside it.
        float fov = Mathf.Min(coneAngle * 1.15f + 4f, 150f);
        var projection = Matrix4x4.Perspective(fov, 1f, Near, Far);

        Shader.SetGlobalVector(LampPosId, position);
        Shader.SetGlobalVector(LampFwdId, forward);
        Shader.SetGlobalMatrix(LampVPId, projection * view);
        float aimDistance = aimTarget ? Vector3.Distance(aimTarget.position, position) : 1f;
        var c = color.linear;
        Shader.SetGlobalVector(LightId, new Vector4(c.r, c.g, c.b, intensity * aimDistance * aimDistance));
        float outer = Mathf.Cos(coneAngle * .5f * Mathf.Deg2Rad);
        float inner = Mathf.Cos(coneAngle * .5f * (1f - edgeSoftness) * Mathf.Deg2Rad);
        Shader.SetGlobalVector(ConeId, new Vector4(outer, Mathf.Max(inner, outer + 1e-4f), Mathf.Tan(fov * .5f * Mathf.Deg2Rad), 0f));
        Shader.SetGlobalVector(ShadowId, new Vector4(lampSize, shadowStrength, 1f / size, Near));

        cmd.Clear();
        cmd.SetRenderTarget(depth);
        cmd.ClearRenderTarget(true, true, new Color(Far, 0f, 0f, 0f));
        cmd.SetViewProjectionMatrices(view, projection);
        if (occluders != null)
            foreach (var r in occluders)
                if (r && r.enabled && r.gameObject.activeInHierarchy)
                    for (int i = 0; i < r.sharedMaterials.Length; i++)
                        cmd.DrawRenderer(r, depthMaterial, i, 0);
        Graphics.ExecuteCommandBuffer(cmd);
        Shader.SetGlobalTexture(DepthId, depth);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, .85f, .5f);
        Gizmos.DrawWireSphere(transform.position, Mathf.Max(lampSize, .03f));
        if (aimTarget) Gizmos.DrawLine(transform.position, aimTarget.position);
    }
}
