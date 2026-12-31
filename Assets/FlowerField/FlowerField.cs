using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TRINL.Lighting
{
    /// A flower field, only seen as shadows in the light of FlashlightShadows. The plants are built when Play starts.
    /// It is there during its Shadow Clip: Ease In is how long it takes to get dense, Ease Out how long it takes to thin out and fade.
    /// The field is a 4 x 4 m patch repeated without end, so it has no visible edge.
    public sealed class FlowerField : ShadowCaster
    {
        public Shader shadowShader;

        [Header("Field (read when Play starts)")]
        [Range(10, 80)] public float flowersPerSquareMetre = 50;
        [Range(0, 20)] public float grassPerSquareMetre = 12;
        [Range(0, 3)] public float rapeseedPerSquareMetre = .8f;
        public int seed = 11;

        [Header("Field")]
        [Tooltip("Flowers stand up to about this far from the visitor (metres).")]
        [Range(1, 5)] public float flowerDistance = 3.4f;
        [Range(0, .3f)] public float wind = .09f;

        [Header("Among the flowers (may stay empty)")]
        [Tooltip("Under these trees the flowers get fewer and the grass shorter.")]
        public FieldTrees trees;
        [Tooltip("Where these rocks lie most flowers end and the grass gets taller.")]
        public FieldRocks rocks;

        [Header("Path to the narrator (each time she stops)")]
        [Tooltip("Off: there is never a path, whatever is set below.")]
        public bool pathToNarrator = false;
        [Tooltip("Where she is.")]
        public Transform narrator;
        [Tooltip("While she stands, a visitor farther than this from her (metres) for the seconds below gets a path: plants and stones go down from the visitor to her. Once for each stop; it stays as it is until she walks again.")]
        [Range(.3f, 5)] public float nearHer = 1;
        [Tooltip("Seconds the visitor must stay that far away, counted from when she stops, before the path opens.")]
        [Range(0, 20)] public float farFor = 3;
        [Tooltip("Seconds the path takes to open.")]
        [Range(.2f, 8)] public float roadOpens = 5;
        [Tooltip("Seconds until everything stands again once she walks on.")]
        [Range(.2f, 30)] public float traceFades = 7;
        [Tooltip("Width of the path (metres).")]
        [Range(.1f, 1.5f)] public float traceWidth = .7f;

        const int Tile = 4; // metres
        readonly Mesh[] grass = new Mesh[Tile * Tile], flowers = new Mesh[Tile * Tile];
        DarkGround grown;
        readonly Vector4[] trace = new Vector4[2]; // both ends of the road
        Vector2 stop; // where she stands
        const float Stopped = 1; // seconds without a step
        double roadTime;
        float stood, far; // seconds she has been standing, and the visitor has been away from her meanwhile
        /// Whether a path leads to the narrator now.
        public bool RoadOpen { get; private set; }
        public RenderTexture RoadMap => path;
        Material mat;
        RenderTexture path, pathNext;
        int look;
        static readonly int Look = Shader.PropertyToID("_Look");
        /// Share of the ground where the field has grown.
        public float Grown => grown == null ? 0 : grown.Share;

        /// Bare ground: before its clip and after it.
        public bool Gone => Cue <= 0;
        float Missing => 1 - Cue;
        /// How dark its shadows are; they get paler too while there are few.
        public float Strength => 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.65f, 1, Missing));
        float Thinned => Mathf.Pow(Missing, 1.6f); // the first and the last flowers are seen for longer

        public override bool AnyThere => Grown > 0;

        /// Brightness on the test map.
        public override float PlanAt(float x, float z) => grown != null && grown.At(x, z) && (Missing <= 0 || Mathf.Repeat(Mathf.Sin(Mathf.Floor(x * 5) * 127.1f + Mathf.Floor(z * 5) * 311.7f) * 43758.5f, 1) > Thinned) ? .34f : 0;

        protected override void OnEnable()
        {
            base.OnEnable();
            mat = new Material(shadowShader);
            path = FlashlightShadows.Target(256, RenderTextureFormat.RHalf, FilterMode.Bilinear);
            pathNext = FlashlightShadows.Target(256, RenderTextureFormat.RHalf, FilterMode.Bilinear);
            Wipe(path);
            roadTime = stood = far = 0;
            new FlowerFieldPlants(seed, Tile).Build(flowersPerSquareMetre, grassPerSquareMetre, rapeseedPerSquareMetre, grass, flowers);
            grown = new DarkGround(new Rect(-9, -9, 18, 18), 0, .45f, .9f); // all ground the light can reach from inside the room
            RoadOpen = false;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            foreach (var t in new[] { path, pathNext }) if (t) { t.Release(); Destroy(t); }
            foreach (var set in new[] { grass, flowers }) foreach (var m in set) if (m) Destroy(m);
            grown?.Release();
            if (mat) Destroy(mat);
            Shader.SetGlobalFloat("_PathOn", 0);
        }

        public override Material Material => mat;

        public override void Prepare(FlashlightShadows light)
        {
            mat.SetVector("_Wind", new Vector4(wind * .94f, wind * .39f, Time.time, 0));
            mat.SetVector("_Flowers", new Vector4(flowerDistance - .4f, flowerDistance + .4f, 0, 0));
            if (Gone) grown.Clear();
            else grown.Turn(true, light.Lamp, light.Dir, 0, 0);
            // Each plant fades at its own moment, so the field gets denser at the start and sparser at the end
            mat.SetFloat("_Thin", Thinned);
            mat.SetTexture("_Grown", grown.Map);
            mat.SetVector("_GrownPlace", grown.Place);
            look = light.Kind(new ShadowLook { darkness = 1, strength = Strength });
            Path(light.Body);
        }

        public override void Draw(FlashlightShadows light, CommandBuffer cmd)
        {
            if (Grown <= 0) return;
            // Only now have the trees and rocks made up their minds for this frame
            mat.SetVectorArray("_Trees", trees && trees.Shade != null ? trees.Shade : noTrees);
            bool bank = rocks && rocks.Turned != null;
            mat.SetTexture("_Bank", bank ? rocks.Turned.Map : Texture2D.blackTexture);
            mat.SetVector("_BankPlace", bank ? rocks.Turned.Place : Vector4.zero);
            mat.SetFloat("_BankStart", bank ? rocks.bank : 0);
            cmd.SetGlobalFloat(Look, look);
            Plants(light, cmd, grass, light.reach - 1);
            Plants(light, cmd, flowers, flowerDistance + .4f);
        }
        static readonly Vector4[] noTrees = new Vector4[FlowerFieldTrees.Length];

        // While the narrator stands and the visitor stays away: once, a straight path to her from where the visitor is, until she walks again
        void Path(Vector2 body)
        {
            double now = CueNow;
            float passed = (float)(now - roadTime);
            roadTime = now;
            if (passed < 0 || passed > 1) // the timeline jumped
            {
                RoadOpen = false;
                stood = far = 0;
                Wipe(path);
                passed = 0;
            }
            var she = narrator ? new Vector2(narrator.position.x, narrator.position.z) : Vector2.zero;
            bool here = pathToNarrator && narrator && narrator.position != Vector3.zero && Mathf.Abs(she.x) < 2.6f && Mathf.Abs(she.y) < 2.6f && !Gone && !CueLeaving;
            if (!here || Vector2.Distance(she, stop) > (stood >= Stopped ? .25f : .1f)) // she walks
            {
                stop = she;
                stood = far = 0;
                RoadOpen = false;
            }
            else
            {
                stood += passed;
                far = Vector2.Distance(body, she) > nearHer ? far + passed : 0;
            }
            if (!RoadOpen && stood >= Stopped && far >= farFor && far > 0)
            {
                RoadOpen = true;
                trace[0] = body;
                trace[1] = she;
            }
            mat.SetVectorArray("_Trace", trace);
            mat.SetVector("_TraceSize", new Vector4(RoadOpen ? 2 : 0, traceWidth / 2, passed / roadOpens, passed / traceFades));
            const float wide = 10;
            Shader.SetGlobalVector("_PathPlace", new Vector4(-wide / 2, -wide / 2, 1 / wide, 1 / wide));
            if (passed > 0)
            {
                var target = RenderTexture.active;
                Graphics.Blit(path, pathNext, mat, 1);
                RenderTexture.active = target;
                (path, pathNext) = (pathNext, path);
            }
            Shader.SetGlobalTexture("_Path", path); // the rocks need it too
            Shader.SetGlobalFloat("_PathOn", pathToNarrator ? 1 : 0);
        }

        static void Wipe(RenderTexture t)
        {
            var before = RenderTexture.active;
            RenderTexture.active = t;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = before;
        }

        // Only the square metres the beam can touch
        void Plants(FlashlightShadows light, CommandBuffer cmd, Mesh[] set, float far)
        {
            const float round = .71f + .5f; // a square's corner, plus leaning plants and blur
            var at = new Vector2(light.Lamp.x, light.Lamp.z);
            for (int x = Mathf.FloorToInt(at.x - far) - 1; x <= at.x + far + 1; x++)
                for (int z = Mathf.FloorToInt(at.y - far) - 1; z <= at.y + far + 1; z++)
                {
                    if (!light.Reaches(new Vector2(x + .5f, z + .5f), round, far)) continue;
                    int cx = ((x % Tile) + Tile) % Tile, cz = ((z % Tile) + Tile) % Tile;
                    var mesh = set[cz * Tile + cx];
                    if (!mesh) continue;
                    cmd.DrawMesh(mesh, Matrix4x4.Translate(new Vector3(x - cx, 0, z - cz)), mat, 0, 0);
                    light.Triangles += (int)(mesh.GetIndexCount(0) / 3);
                }
        }
    }
}
