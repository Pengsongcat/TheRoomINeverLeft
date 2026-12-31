using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TRINL.Lighting
{
    /// Add this to any model and it throws a soft shadow on the floor in the visitor's flashlight, together with everything below it.
    /// The model itself is never seen. Only what is lower than the flashlight can throw a shadow on the floor.
    public sealed class ShadowObject : ShadowCaster
    {
        public enum Edge
        {
            [Tooltip("The higher above the ground, the softer, like flowers.")] ByHeight,
            [Tooltip("The same softness all over, like rocks.")] Even,
            [Tooltip("Like Even, but thin parts such as twigs stay readable.")] Fine
        }
        public enum Change
        {
            [Tooltip("Comes and goes only while the flashlight is not on it, so nobody sees it happen.")] OnlyInTheDark,
            [Tooltip("Outside the light at once; in the light it slowly fades.")] FadesInTheLight
        }

        [Header("Look")]
        public Edge edge = Edge.Even;
        [Tooltip("Softest edge close to the visitor (metres). Not used by height.")]
        [Range(.001f, .3f)] public float softness = .03f;
        [Tooltip("How fast the edge gets softer with distance from the flashlight. Not used by height.")]
        [Range(0, 3)] public float blurWithDistance = 1;
        [Range(0, 1)] public float darkness = 1;

        [Header("When")]
        [Tooltip("On: only there during a Shadow Clip on a timeline; the two times below are not used.")]
        public bool onTimeline = false;
        [Header("Without a timeline (seconds on the scene's clock)")]
        [Tooltip("0: there from the start.")]
        public float comes = 0;
        [Tooltip("0: it stays.")]
        public float goes = 0;
        [Header("Change")]
        public Change change = Change.OnlyInTheDark;
        [Tooltip("Seconds a fade in the light takes.")]
        [Range(.1f, 20)] public float fade = 4;

        /// 0 not there, 1 all there.
        public float There { get; private set; }
        public override bool AnyThere => There > 0;

        readonly List<(Mesh mesh, Transform at)> still = new();
        readonly List<(SkinnedMeshRenderer skin, Mesh mesh)> moving = new();
        readonly List<Renderer> hidden = new();
        Bounds around;
        int kind;
        static readonly int Foot = Shader.PropertyToID("_Foot");

        protected override void OnEnable()
        {
            base.OnEnable();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (r.GetComponentInParent<ShadowObject>() != this) continue; // belongs to another one below this
                if (r is SkinnedMeshRenderer s && s.sharedMesh)
                {
                    s.updateWhenOffscreen = true;
                    moving.Add((s, new Mesh { hideFlags = HideFlags.DontSave }));
                }
                else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh)
                {
                    if (r.isPartOfStaticBatch) Debug.LogWarning($"{r.name} is marked as static, so its shadow may be in the wrong place. Untick Static.", r);
                    still.Add((f.sharedMesh, r.transform));
                }
                else continue;
                if (r.forceRenderingOff) continue;
                r.forceRenderingOff = true;
                hidden.Add(r);
            }
            There = onTimeline || comes > 0 ? 0 : 1;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            foreach (var r in hidden) if (r) r.forceRenderingOff = false;
            foreach (var m in moving) Destroy(m.mesh);
            still.Clear(); moving.Clear(); hidden.Clear();
        }

        public override void Prepare(FlashlightShadows light)
        {
            bool any = false;
            void Add(Bounds b) { if (any) around.Encapsulate(b); else around = b; any = true; }
            foreach (var (mesh, at) in still) if (at) Add(GeometryUtility.CalculateBounds(Corners(mesh.bounds), at.localToWorldMatrix));
            foreach (var (skin, _) in moving) if (skin) Add(skin.bounds);

            double now = light.Now;
            float wanted = any && onTimeline ? change == Change.FadesInTheLight ? Cue : Cue > 0 ? 1 : 0 : any && now >= comes && (goes <= 0 || now < goes) ? 1 : 0;
            if (There != wanted)
            {
                if (light.Restarted || !light.Touches(around)) There = wanted;
                else if (change == Change.FadesInTheLight) There = Mathf.MoveTowards(There, wanted, light.Passed / fade);
            }
            if (There > 0) kind = light.Kind(new ShadowLook { softness = edge == Edge.ByHeight ? 0 : softness * light.blur, blurWithDistance = blurWithDistance, darkness = 1, fine = edge == Edge.Fine, strength = darkness * Mathf.SmoothStep(0, 1, There) });
        }

        public override void Draw(FlashlightShadows light, CommandBuffer cmd)
        {
            if (There <= 0 || !light.Reaches(around)) return;
            cmd.SetGlobalVector(Foot, new Vector4(transform.position.x, transform.position.z, kind, 0));
            foreach (var (mesh, at) in still)
                if (at && at.gameObject.activeInHierarchy) light.DrawModel(cmd, mesh, at.localToWorldMatrix);
            foreach (var (skin, mesh) in moving)
            {
                if (!skin || !skin.gameObject.activeInHierarchy) continue;
                skin.BakeMesh(mesh, true);
                light.DrawModel(cmd, mesh, skin.transform.localToWorldMatrix);
            }
        }

        public override void Mark(List<Vector2> spots) { if (There > 0) spots.Add(new Vector2(around.center.x, around.center.z)); }

        static readonly Vector3[] corners = new Vector3[8];
        static Vector3[] Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++) corners[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 2) * 2 - 1));
            return corners;
        }
    }
}
