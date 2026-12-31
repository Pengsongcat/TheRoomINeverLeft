using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TRINL.Lighting
{
    /// Real-time soft shadows on the floor, lit only by the visitor's flashlight. One per scene.
    /// Draws every ShadowCaster there is (ShadowObject for any model) into one picture of the floor seen from above,
    /// which the floor's material shows. Nothing but the shadow is ever drawn.
    public sealed class FlashlightShadows : MonoBehaviour
    {
        [Tooltip("Position and direction of the flashlight in the visitor's hand.")]
        public Transform flashlight;
        [Tooltip("The visitor's head; only its position on the floor is used.")]
        public Transform visitor;
        [Tooltip("What the coming and going of things goes by. Empty: the clock of the scene, if it has one, or the seconds since the start of Play.")]
        public SceneClock clock;
        public Shader shader;

        [Header("Flashlight")]
        [Range(1, 20)] public float hotCentre = 8.5f;
        [Range(5, 45)] public float beamHalfAngle = 25;
        [Range(.1f, 3)] public float brightness = .85f;
        [Range(3, 6.2f)] public float reach = 6.2f;
        [Tooltip("Beyond this distance the flashlight is too weak to show things changing (metres).")]
        [Range(2, 6)] public float darkBeyond = 4;

        [Header("Shadow")]
        [Tooltip("1 is the look chosen in the videos.")]
        [Range(.2f, 3)] public float blur = 1;
        [Tooltip("How fast the blur grows with distance from the flashlight.")]
        [Range(0, 1.5f)] public float blurWithDistance = .75f;
        [Tooltip("How much light the things in front take from everything behind them.")]
        [Range(0, 2)] public float blocking = .6f;
        [Tooltip("How fast shadows melt into the darkness around them with distance from the flashlight. 0: they keep their contrast, .17 the chosen look, 1 strong.")]
        [Range(0, 2)] public float paleWithDistance = .17f;
        [Tooltip("Centre-to-edge steepness of each shadow.")]
        [Range(.1f, 6)] public float steepness = 3;
        [Range(0, .06f)] public float unevenGround = .03f;

        [Header("Quality")]
        public int plantMap = 3072;
        public int groundMap = 1024;
        [Range(16, 96)] public int findSamples = 48;
        [Range(16, 128)] public int blurSamples = 64;
        [Tooltip("Smooths away the grain that would crawl while the visitor moves. 0: off, 1 the chosen look, higher is calmer but softer.")]
        [Range(0, 2)] public float calm = 1;

        const float Half = 3.6f; // metres of floor the picture shows to each side
        const int MostKinds = 16; // as in the shader
        Material mat;
        RenderTexture depth, upper, raw, smooth, lit;
        CommandBuffer cmd;
        readonly Vector4[] kinds = new Vector4[MostKinds];
        readonly float[] fades = new float[MostKinds];
        int kindCount;
        double before;
        bool drawn;

        /// The lit floor from above.
        public RenderTexture Light => lit;
        public int Triangles { get; set; }
        /// Where the flashlight is and where it points.
        public Vector3 Lamp { get; private set; }
        public Vector3 Dir { get; private set; }
        /// Where the visitor stands, x and z.
        public Vector2 Body { get; private set; }
        /// Seconds on the scene's clock, and how many went by since the last frame (0 after a jump back, never more than half a second).
        public double Now { get; private set; }
        public float Passed { get; private set; }
        /// The first frame, or the scene has started again: everything may change at once.
        public bool Restarted { get; private set; }
        /// Flat direction of the beam and how many degrees it covers to each side.
        public Vector2 Flat { get; private set; }
        public float Side { get; private set; }
        /// Half angle within which something may be seen changing.
        public float Seen => beamHalfAngle + 4;

        /// One blurry block that takes light away, such as a passing car.
        public struct Block
        {
            public Vector2 centre, way; // on the floor; the way its long side points
            public Vector2 size;        // length and width
            public float lean, soft;    // metres the far side is ahead for each metre of width; width of its soft edge
            public float dark;          // 0: none
        }
        /// Set it in Prepare; it is gone again the next frame.
        public Block block;

        void OnEnable()
        {
            if (!clock) clock = FindFirstObjectByType<SceneClock>();
            mat = new Material(shader);
            drawn = false;
            cmd = new CommandBuffer { name = "Flashlight shadows" };
            depth = Target(plantMap, RenderTextureFormat.RFloat, FilterMode.Point);
            upper = Target(plantMap * 2 / 3, RenderTextureFormat.RFloat, FilterMode.Point);
            raw = Target(groundMap, RenderTextureFormat.ARGBHalf, FilterMode.Bilinear);
            smooth = Target(groundMap, RenderTextureFormat.ARGBHalf, FilterMode.Bilinear);
            lit = Target(groundMap, RenderTextureFormat.ARGBHalf, FilterMode.Bilinear);
        }

        void OnDisable()
        {
            foreach (var t in new[] { depth, upper, raw, smooth, lit }) if (t) { t.Release(); Destroy(t); }
            if (mat) Destroy(mat);
            cmd?.Release();
            Shader.SetGlobalTexture("_FloorLight", Texture2D.blackTexture);
        }

        public static RenderTexture Target(int size, RenderTextureFormat format, FilterMode filter)
        {
            var t = new RenderTexture(size, size, 0, format, RenderTextureReadWrite.Linear) { filterMode = filter, wrapMode = TextureWrapMode.Clamp };
            t.Create();
            return t;
        }

        // After the visitor has moved this frame
        void LateUpdate() => Refresh();

        public void Refresh()
        {
            if (!flashlight || !visitor) return;
            Vector3 hand = flashlight.position, dir = flashlight.forward;
            Body = new Vector2(visitor.position.x, visitor.position.z);
            hand.y = Mathf.Max(hand.y, .3f);
            dir.y = Mathf.Min(dir.y, -.08f); // the light always meets the ground somewhere
            dir.Normalize();
            var flat = new Vector2(dir.x, dir.z);
            flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector2.up;

            // Flat angle the beam covers. Pointing steeply down, it lights the ground all around.
            float level = Mathf.Sqrt(1 - dir.y * dir.y), open = Mathf.Sin((beamHalfAngle + 1) * Mathf.Deg2Rad);
            float half = open < level * .98f ? Mathf.Asin(open / level) * Mathf.Rad2Deg + 3 : 180;
            float ahead = Mathf.Lerp(3.1f, .5f, Mathf.InverseLerp(.75f, .97f, -dir.y));
            Lamp = hand; Dir = dir; Flat = flat; Side = half;
            Now = clock ? clock.Now : Time.timeSinceLevelLoadAsDouble;
            Restarted = !drawn || Now < before;
            drawn = true;
            Passed = Mathf.Clamp((float)(Now - before), 0, .5f);
            before = Now;

            float px = 2 * Half / groundMap;
            var centre = new Vector2(hand.x, hand.z) + flat * ahead;
            centre = new Vector2(Mathf.Round(centre.x / px) * px, Mathf.Round(centre.y / px) * px); // whole steps, so shadows do not shimmer
            const float mapWidth = 2 * Half + 1;

            void Common(Material m)
            {
                m.SetVector("_Lamp", new Vector4(hand.x, hand.y, hand.z, .03f));
                m.SetVector("_Map", new Vector4(centre.x, centre.y, mapWidth, 1f / plantMap));
                m.SetVector("_View", new Vector4(centre.x, centre.y, Half, Half));
                m.SetVector("_Walk", Body);
                m.SetVector("_Ground", new Vector4(unevenGround, .8f, 0, 0));
            }
            Common(mat);
            mat.SetVector("_Wedge", new Vector4(flat.x, flat.y, Mathf.Cos(half * Mathf.Deg2Rad), reach + .5f));
            mat.SetVector("_Blur", new Vector4(8 * blur, .7f, .6f * blur, .016f * blur));
            mat.SetVector("_BlurFar", new Vector4(1, blurWithDistance, 8, 0));
            mat.SetVector("_Taps", new Vector4(findSamples, blurSamples, 0, 0));
            mat.SetFloat("_Smooth", .2f + .05f * calm);
            mat.SetFloat("_Least", 1.5f + .7f * calm);
            mat.SetVector("_Grain", new Vector4(Mathf.Repeat(Mathf.Round(centre.x / px), 4096), Mathf.Repeat(Mathf.Round(centre.y / px), 4096), 0, 0));
            var aim = hand + dir * (hand.y / -dir.y);
            mat.SetVector("_Aim", new Vector4(aim.x, aim.y, aim.z, brightness));
            mat.SetVector("_Torch", new Vector4(hotCentre, beamHalfAngle, .15f, 0));
            mat.SetVector("_Reach", new Vector4(reach * .48f, reach, .15f, 2.2f));
            mat.SetVector("_Shade", new Vector4(blocking, 1.8f, 4, Mathf.Min(steepness, .6f)));
            mat.SetFloat("_Steep", steepness);
            mat.SetFloat("_Pale", paleWithDistance);

            kindCount = 0;
            Kind(new ShadowLook { darkness = 1, strength = 1 }); // the first is always plain: soft by height
            block = default;
            Triangles = 0;
            bool top = false;
            foreach (var c in ShadowCaster.All)
            {
                if (c.Material) Common(c.Material);
                c.Prepare(this);
                top |= c.HasTop;
            }
            float fine = 0;
            bool fading = false;
            for (int i = 0; i < kindCount; i++)
            {
                fine = Mathf.Max(fine, kinds[i].w);
                fading |= fades[i] < 1;
            }
            mat.SetVectorArray("_Kinds", kinds);
            mat.SetFloatArray("_Fades", fades);
            mat.SetVector("_KindCount", new Vector4(kindCount, fine, top ? 1 : 0, fading ? 1 : 0));
            mat.SetTexture("_Upper", upper);
            mat.SetVector("_Block", new Vector4(block.centre.x, block.centre.y, block.way.x, block.way.y));
            mat.SetVector("_BlockSize", new Vector4(block.size.x / 2, block.size.y / 2, block.lean, block.soft));
            mat.SetFloat("_BlockDark", block.dark);

            cmd.Clear();
            cmd.SetRenderTarget(depth);
            cmd.ClearRenderTarget(false, true, new Color(32, 0, 0, 1));
            foreach (var c in ShadowCaster.All) c.Draw(this, cmd);
            if (top)
            {
                cmd.SetRenderTarget(upper);
                cmd.ClearRenderTarget(false, true, new Color(32, 0, 0, 1));
                foreach (var c in ShadowCaster.All) c.DrawTop(this, cmd);
            }
            Graphics.ExecuteCommandBuffer(cmd);

            var active = RenderTexture.active;
            Graphics.Blit(depth, raw, mat, 1);
            Graphics.Blit(raw, smooth, mat, 2);
            if (calm > 0) // a second, wider smoothing
            {
                mat.SetFloat("_Smooth", .35f * calm);
                Graphics.Blit(smooth, raw, mat, 2);
                Graphics.Blit(raw, lit, mat, 3);
            }
            else Graphics.Blit(smooth, lit, mat, 3);
            RenderTexture.active = active;
            Shader.SetGlobalTexture("_FloorLight", lit);
            Shader.SetGlobalVector("_FloorView", new Vector4(centre.x, centre.y, Half, Half));
        }

        /// The number to draw with for this look. Ask again every frame, in Prepare.
        public int Kind(ShadowLook look)
        {
            var k = look.softness > 0 ? new Vector4(look.softness, look.blurWithDistance, look.darkness, look.fine ? 1 : 0) : new Vector4(0, 0, 1, 0);
            float strength = look.softness > 0 ? look.strength : look.strength * look.darkness;
            int near = 0;
            float off = float.MaxValue;
            for (int i = 0; i < kindCount; i++)
            {
                float d = (kinds[i] - k).sqrMagnitude + (fades[i] - strength) * (fades[i] - strength);
                if (d < off) (off, near) = (d, i);
            }
            if (off > 0 && kindCount < MostKinds) // otherwise all are taken: the most similar one
            {
                near = kindCount++;
                kinds[near] = k;
                fades[near] = strength;
            }
            return near + (kinds[near].x > 0 ? MostKinds : 0); // plants win a tie against anything with an even edge
        }

        /// Draws a model that casts a shadow; ShadowObject has set what it looks like.
        internal void DrawModel(CommandBuffer cmd, Mesh mesh, Matrix4x4 at)
        {
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                cmd.DrawMesh(mesh, at, mat, s, 0);
                Triangles += (int)(mesh.GetIndexCount(s) / 3);
            }
        }

        /// Whether the flashlight is on this, near enough to be seen.
        public bool Touches(Bounds b)
        {
            float round = Mathf.Max(b.extents.x, b.extents.z);
            var to = new Vector3(b.center.x - Lamp.x, 0, b.center.z - Lamp.z);
            return to.magnitude < darkBeyond + round && DarkGround.Lit(to, Lamp.y, Dir, Seen, round, Mathf.Clamp(b.max.y, .01f, Lamp.y));
        }

        /// Whether the shadow of this can fall on ground the beam covers.
        public bool Reaches(Bounds b) => Reaches(new Vector2(b.center.x, b.center.z), new Vector2(b.extents.x, b.extents.z).magnitude + .1f, reach);

        public bool Reaches(Vector2 at, float round, float far)
        {
            var to = at - new Vector2(Lamp.x, Lamp.z);
            float d = to.magnitude;
            return d <= far + round && (d <= round || Vector2.Angle(to, Flat) <= Side + Mathf.Asin(round / d) * Mathf.Rad2Deg);
        }
    }
}
