using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TRINL.Lighting
{
    /// Real-time shadows of a flower field on the ground, lit only by the visitor's flashlight.
    /// Nothing but the shadow is ever drawn: the plants are built when Play starts and stay invisible.
    /// The field is a 4 x 4 m patch repeated without end, so it has no visible edge.
    public sealed class FlowerField : MonoBehaviour
    {
        [Tooltip("Position and direction of the flashlight in the visitor's hand.")]
        public Transform flashlight;
        [Tooltip("The visitor's head; only its position on the floor is used.")]
        public Transform visitor;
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
        [Range(0, .06f)] public float unevenGround = .03f;

        [Header("Shadow")]
        [Tooltip("1 is the look chosen in the videos.")]
        [Range(.2f, 3)] public float blur = 1;
        [Tooltip("How fast the blur grows with distance from the flashlight.")]
        [Range(0, 1.5f)] public float blurWithDistance = .75f;
        [Tooltip("How much light the front flowers take from everything behind them.")]
        [Range(0, 2)] public float blocking = .6f;
        [Tooltip("Centre-to-edge steepness of each shadow.")]
        [Range(.1f, 6)] public float steepness = 3;

        [Header("Flashlight")]
        [Range(3, 20)] public float hotCentre = 8.5f;
        [Range(15, 45)] public float beamHalfAngle = 25;
        [Range(.1f, 3)] public float brightness = .85f;
        [Range(3, 6.2f)] public float reach = 6.2f;

        [Header("Quality")]
        public int plantMap = 3072;
        public int groundMap = 1536;
        [Range(16, 96)] public int findSamples = 48;
        [Range(16, 128)] public int blurSamples = 64;

        const int Tile = 4; // metres
        const float Half = 3.6f;
        readonly Mesh[] grass = new Mesh[Tile * Tile], flowers = new Mesh[Tile * Tile];
        Material mat;
        RenderTexture depth, raw, smooth, lit;
        CommandBuffer cmd;
        public RenderTexture Light => lit;
        public int Triangles { get; private set; }

        void OnEnable()
        {
            mat = new Material(shadowShader);
            cmd = new CommandBuffer { name = "Flower field plants" };
            depth = Target(plantMap, RenderTextureFormat.RFloat, FilterMode.Point);
            raw = Target(groundMap, RenderTextureFormat.ARGBHalf, FilterMode.Bilinear);
            smooth = Target(groundMap, RenderTextureFormat.ARGBHalf, FilterMode.Bilinear);
            lit = Target(groundMap, RenderTextureFormat.ARGBHalf, FilterMode.Bilinear);
            new FlowerFieldPlants(seed, Tile).Build(flowersPerSquareMetre, grassPerSquareMetre, rapeseedPerSquareMetre, grass, flowers);
        }

        void OnDisable()
        {
            foreach (var t in new[] { depth, raw, smooth, lit }) if (t) { t.Release(); Destroy(t); }
            foreach (var set in new[] { grass, flowers }) foreach (var m in set) if (m) Destroy(m);
            if (mat) Destroy(mat);
            cmd?.Release();
            Shader.SetGlobalTexture("_FieldLight", Texture2D.blackTexture);
        }

        static RenderTexture Target(int size, RenderTextureFormat format, FilterMode filter)
        {
            var t = new RenderTexture(size, size, 0, format, RenderTextureReadWrite.Linear) { filterMode = filter, wrapMode = TextureWrapMode.Clamp };
            t.Create();
            return t;
        }

        // After the visitor has moved this frame
        void LateUpdate() => Refresh();

        public void Refresh()
        {
            Vector3 hand = flashlight.position, dir = flashlight.forward;
            var body = new Vector2(visitor.position.x, visitor.position.z);
            hand.y = Mathf.Max(hand.y, .3f);
            dir.y = Mathf.Min(dir.y, -.08f); // the light always meets the ground somewhere
            dir.Normalize();
            var flat = new Vector2(dir.x, dir.z);
            flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector2.up;

            // Flat angle the beam covers. Pointing steeply down, it lights the ground all around.
            float level = Mathf.Sqrt(1 - dir.y * dir.y), open = Mathf.Sin((beamHalfAngle + 1) * Mathf.Deg2Rad);
            float half = open < level * .98f ? Mathf.Asin(open / level) * Mathf.Rad2Deg + 3 : 180;
            float ahead = Mathf.Lerp(3.1f, .5f, Mathf.InverseLerp(.75f, .97f, -dir.y));

            float px = 2 * Half / groundMap;
            var centre = new Vector2(hand.x, hand.z) + flat * ahead;
            centre = new Vector2(Mathf.Round(centre.x / px) * px, Mathf.Round(centre.y / px) * px); // whole steps, so shadows do not shimmer
            const float mapWidth = 2 * Half + 1;

            mat.SetVector("_Lamp", new Vector4(hand.x, hand.y, hand.z, .03f));
            mat.SetVector("_Map", new Vector4(centre.x, centre.y, mapWidth, 1f / plantMap));
            mat.SetVector("_View", new Vector4(centre.x, centre.y, Half, Half));
            mat.SetVector("_Walk", body);
            mat.SetVector("_Ground", new Vector4(unevenGround, .8f, 0, 0));
            mat.SetVector("_Wind", new Vector4(wind * .94f, wind * .39f, Time.time, 0));
            mat.SetVector("_Wedge", new Vector4(flat.x, flat.y, Mathf.Cos(half * Mathf.Deg2Rad), reach + .5f));
            mat.SetVector("_Flowers", new Vector4(flowerDistance - .4f, flowerDistance + .4f, 0, 0));
            mat.SetVector("_Blur", new Vector4(8 * blur, .7f, .6f * blur, .016f * blur));
            mat.SetVector("_BlurFar", new Vector4(1, blurWithDistance, 8, 0));
            mat.SetVector("_Taps", new Vector4(findSamples, blurSamples, 0, 0));
            mat.SetFloat("_Smooth", .2f);
            var aim = hand + dir * (hand.y / -dir.y);
            mat.SetVector("_Aim", new Vector4(aim.x, aim.y, aim.z, brightness));
            mat.SetVector("_Torch", new Vector4(hotCentre, beamHalfAngle, .15f, 0));
            mat.SetVector("_Reach", new Vector4(reach * .48f, reach, .15f, 2.2f));
            mat.SetVector("_Shade", new Vector4(blocking, 1.8f, 4, Mathf.Min(steepness, .6f)));
            mat.SetFloat("_Steep", steepness);

            cmd.Clear();
            cmd.SetRenderTarget(depth);
            cmd.ClearRenderTarget(false, true, new Color(32, 0, 0, 1));
            Triangles = 0;
            Plants(grass, reach - 1, hand, flat, half);
            Plants(flowers, flowerDistance + .4f, hand, flat, half);
            Graphics.ExecuteCommandBuffer(cmd);

            var before = RenderTexture.active;
            Graphics.Blit(depth, raw, mat, 1);
            Graphics.Blit(raw, smooth, mat, 2);
            Graphics.Blit(smooth, lit, mat, 3);
            RenderTexture.active = before;
            Shader.SetGlobalTexture("_FieldLight", lit);
            Shader.SetGlobalVector("_FieldView", new Vector4(centre.x, centre.y, Half, Half));
        }

        // Only the square metres the beam can touch
        void Plants(Mesh[] set, float far, Vector3 hand, Vector2 flat, float half)
        {
            const float round = .71f + .5f; // a square's corner, plus leaning plants and blur
            var at = new Vector2(hand.x, hand.z);
            for (int x = Mathf.FloorToInt(at.x - far) - 1; x <= at.x + far + 1; x++)
                for (int z = Mathf.FloorToInt(at.y - far) - 1; z <= at.y + far + 1; z++)
                {
                    var to = new Vector2(x + .5f, z + .5f) - at;
                    float d = to.magnitude;
                    if (d > far + round) continue;
                    if (d > round && Vector2.Angle(to, flat) > half + Mathf.Asin(round / d) * Mathf.Rad2Deg) continue;
                    int cx = ((x % Tile) + Tile) % Tile, cz = ((z % Tile) + Tile) % Tile;
                    var mesh = set[cz * Tile + cx];
                    if (!mesh) continue;
                    cmd.DrawMesh(mesh, Matrix4x4.Translate(new Vector3(x - cx, 0, z - cz)), mat, 0, 0);
                    Triangles += (int)(mesh.GetIndexCount(0) / 3);
                }
        }
    }
}
