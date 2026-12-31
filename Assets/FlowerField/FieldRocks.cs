using UnityEngine;
using UnityEngine.Rendering;

namespace TRINL.Lighting
{
    /// A bank of river stones on the right (+x), made when Play starts and only seen as shadows. During its Shadow Clip
    /// ground outside the light turns into rocks; after the clip it turns back the same way.
    public sealed class FieldRocks : ShadowCaster
    {
        public Shader shadowShader;
        public int seed = 112;
        [Tooltip("Where the bank starts, in metres to the right of the room's centre (read when Play starts).")]
        public float bank = .9f;
        [Tooltip("Read when Play starts.")]
        [Range(0, 2)] public float rockAmount = 1;
        [Tooltip("No rock appears before the last one of these has gone. May stay empty.")]
        public ShadowCaster waitFor;
        [Tooltip("Flowers they lie among: they fade and end together with them. May stay empty.")]
        public FlowerField among;
        [Tooltip("Softest edge of a rock's shadow close to the visitor (metres); farther rocks are softer still.")]
        [Range(0, .3f)] public float rockSoftness = .022f;
        [Tooltip("How fast a rock's shadow blurs with distance from the flashlight.")]
        [Range(0, 2)] public float rockBlurWithDistance = 1;
        [Tooltip("How dark the stones on the ground are. The stones lying on top are always almost black, so below 1 you can see which lies in front.")]
        [Range(.4f, 1)] public float rockDarkness = .975f;

        Mesh[] rocks = new Mesh[0];
        DarkGround turned;
        Material mat;
        int look;
        static readonly int Look = Shader.PropertyToID("_Look");

        /// Share of the ground by the water that is rocks.
        public float Share { get; private set; }
        public override bool AnyThere => Share > 0;
        public override bool HasTop => Share > 0;
        public override Material Material => mat;
        /// Which ground has turned, for the flowers.
        public DarkGround Turned => turned;

        protected override void OnEnable()
        {
            base.OnEnable();
            mat = new Material(shadowShader);
            rocks = new FlowerFieldRocks(seed).Build(bank, rockAmount);
            turned = new DarkGround(new Rect(bank - .7f, -FlowerFieldRocks.Length * .5f, 5.4f, FlowerFieldRocks.Length), 1, .34f, 0); // its first column stays flowers
            Share = 0;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            foreach (var m in rocks) if (m) Destroy(m);
            rocks = new Mesh[0];
            turned?.Release();
            turned = null;
            Share = 0;
            if (mat) Destroy(mat);
        }

        public override void Prepare(FlashlightShadows light)
        {
            if (light.Restarted || (among && among.Gone)) turned.Clear();
            else if (!waitFor || !waitFor.AnyThere) turned.Turn(Cue > 0, light.Lamp, light.Dir, light.Seen, light.darkBeyond);
            Share = turned.Share;
            mat.SetTexture("_Bank", turned.Map);
            mat.SetVector("_BankPlace", turned.Place);
            if (Share > 0) look = light.Kind(new ShadowLook { softness = Mathf.Max(rockSoftness * light.blur, .001f), blurWithDistance = rockBlurWithDistance, darkness = rockDarkness, strength = among ? among.Strength : 1 });
        }

        public override void Draw(FlashlightShadows light, CommandBuffer cmd) => Stones(light, cmd, 0);
        // The stones lying on the others
        public override void DrawTop(FlashlightShadows light, CommandBuffer cmd) => Stones(light, cmd, FlowerFieldRocks.Length);

        void Stones(FlashlightShadows light, CommandBuffer cmd, int first)
        {
            if (Share <= 0) return;
            cmd.SetGlobalFloat(Look, look);
            for (int m = 0; m < FlowerFieldRocks.Length; m++)
            {
                var mesh = rocks[first + m];
                if (!mesh || !Row(light, m - FlowerFieldRocks.Length / 2 + .5f)) continue;
                cmd.DrawMesh(mesh, Matrix4x4.identity, mat, 0, 0);
                light.Triangles += (int)(mesh.GetIndexCount(0) / 3);
            }
        }

        // Whether the beam can touch this metre of the bank
        bool Row(FlashlightShadows light, float z)
        {
            for (float x = bank; x < bank + 5; x++) if (light.Reaches(new Vector2(x, z), .71f + .4f, light.reach - 1)) return true;
            return false;
        }

        public override float PlanAt(float x, float z) => turned != null && x > bank && turned.At(x, z) ? .58f : 0;
    }
}
