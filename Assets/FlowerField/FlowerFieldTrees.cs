using System.Collections.Generic;
using UnityEngine;

namespace TRINL.Lighting
{
    /// A few slim trees among the flowers, at real size, where the birds sing. Only what stands below the flashlight
    /// can throw a shadow on the ground, so a tree is a slim trunk, long low branches and leaves, all at real size.
    /// Outside the light a tree is simply there or gone. In the light it slowly grows out from its trunk, or shrinks back.
    sealed class FlowerFieldTrees
    {
        const float Tall = 1.25f;   // the hand never rises above this
        public const float Around = 1.2f; // branches reach this far from the trunk
        // Around a clearing at (-1, .2) in the left half of the room, below the birds, then on past the wall: x, z, trunk radius
        static readonly Vector3[] Places = // as many as Length, and as _Trees in the shader
        {
            new(-.45f, 1.20f, .105f), new(-1.50f, 1.05f, .13f), new(.15f, -.35f, .09f), new(-1.30f, -1.00f, .10f), new(-2.20f, .40f, .115f),
            new(-1.00f, 2.25f, .12f), new(-2.45f, -1.20f, .10f), new(-3.3f, 1.3f, .13f), new(-2.3f, 2.2f, .11f), new(-3.6f, -.4f, .10f),
        };

        readonly Mesh[] meshes = new Mesh[Places.Length];
        readonly float[] stands = new float[Places.Length]; // 0 not there, 1 fully grown
        readonly System.Random rnd;
        readonly List<Vector3> V = new(), axis = new();
        readonly List<Vector4> info = new();
        readonly List<int> T = new();
        Vector4 current;

        /// For the shader: x, z, how far it has grown.
        public readonly Vector4[] Shade = new Vector4[Places.Length];
        public int Count { get; private set; }
        public const int Length = 10;
        /// The tree's mesh, or null while it is not there.
        public Mesh this[int i] => stands[i] > 0 ? meshes[i] : null;
        /// 0 to 1, evenly in time; the shader makes it a tree growing from the trunk to the tips.
        public float Grown(int i) => stands[i];
        public static Vector2 At(int i) => new(Places[i].x, Places[i].y);

        public FlowerFieldTrees(int seed)
        {
            rnd = new System.Random(seed);
            for (int i = 0; i < Places.Length; i++)
            {
                V.Clear(); axis.Clear(); info.Clear(); T.Clear();
                current = new Vector4(Places[i].x, Places[i].y, 0, 5);
                Tree(new Vector3(Places[i].x, 0, Places[i].y), Places[i].z);
                var m = new Mesh { name = $"Field tree {i}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
                m.SetVertices(V); m.SetUVs(0, info); m.SetUVs(1, axis); m.SetTriangles(T, 0);
                m.UploadMeshData(true);
                meshes[i] = m;
            }
        }

        public void Clear() { System.Array.Clear(stands, 0, stands.Length); System.Array.Clear(Shade, 0, Shade.Length); Count = 0; }

        /// Lets every tree outside the beam come (or go) at once, and those in the beam by this step.
        public void Turn(bool come, float step, Vector3 lamp, Vector3 dir, float halfAngle, float darkBeyond)
        {
            for (int i = 0; i < stands.Length; i++)
            {
                float end = come ? 1 : 0, was = stands[i];
                if (was == end) continue;
                var to = new Vector3(Places[i].x - lamp.x, 0, Places[i].y - lamp.z);
                bool lit = to.magnitude < darkBeyond + Around && Lit(to, lamp.y, dir, halfAngle);
                stands[i] = lit ? Mathf.MoveTowards(was, end, step) : end;
                Shade[i] = new Vector4(Places[i].x, Places[i].y, Mathf.SmoothStep(0, 1, stands[i]), 0);
                Count += (stands[i] > 0 ? 1 : 0) - (was > 0 ? 1 : 0);
            }
        }

        // Looks at the trunk and at two rings of spots around it, so a visitor standing among the trees can still look away from one
        static bool Lit(Vector3 to, float lampHeight, Vector3 dir, float halfAngle)
        {
            const float apart = .33f;
            if (FlowerFieldBank.Lit(to, lampHeight, dir, halfAngle, apart, Tall)) return true;
            for (int s = 0; s < 8; s++)
                if (FlowerFieldBank.Lit(to + Dir(s * Mathf.PI / 4) * (Around - .25f), lampHeight, dir, halfAngle, apart, Tall) ||
                    FlowerFieldBank.Lit(to + Dir((s + .5f) * Mathf.PI / 4) * .5f, lampHeight, dir, halfAngle, apart, Tall)) return true;
            return false;
        }

        public void Release() { foreach (var m in meshes) if (m) Object.Destroy(m); }

        float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
        static Vector3 Dir(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));

        void Tree(Vector3 foot, float r)
        {
            // One or two real trunks from one foot, with long branches, twigs and leaves held high, close below the hand
            float turn = R(0, 6.283f);
            int stems = rnd.Next(1, 3);
            for (int i = 0; i < stems; i++)
            {
                var d = (Dir(turn + i * 6.283f / stems + R(-.4f, .4f)) * (i == 0 ? R(.03f, .15f) : R(.25f, .45f)) + Vector3.up).normalized;
                Branch(foot, foot + new Vector3(d.x, 0, d.z) * r * .5f - Vector3.up * .03f, d, 1.05f, r * (i == 0 ? .42f : R(.2f, .3f)), 0);
            }
        }

        // One branch in short bends; smaller ones leave it on alternating sides, and the last ones carry the leaves
        void Branch(Vector3 foot, Vector3 p, Vector3 d, float len, float r, int order)
        {
            int bends = order == 0 ? 6 : 4;
            float side = R(0, 6.283f), step = len / bends;
            for (int k = 0; k < bends; k++)
            {
                float shrink = order == 0 ? .4f : .75f, thin = 1 - shrink * (k + 1) / bends;
                d = (d + (order == 0 ? new Vector3(R(-.06f, .06f), 0, R(-.06f, .06f)) : new Vector3(R(-.2f, .2f), R(-.16f, .1f), R(-.2f, .2f)))).normalized;
                var q = p + d * step;
                // The crown stays round, and below the hand, where it can throw a shadow
                var out_ = new Vector2(q.x - foot.x, q.z - foot.z);
                if (out_.magnitude > Around - .06f) { out_ = out_.normalized * (Around - .06f); q.x = foot.x + out_.x; q.z = foot.z + out_.y; }
                if (q.y > 1) { q.y = 1; d.y = -.1f; }
                if (order > 0 && q.y < .26f) { q.y = .26f; d.y = .1f; }
                Limb(p, q, r * (thin + shrink / bends), r * thin, order == 0 ? 8 : order == 1 ? 5 : 3);
                side += 2.4f + R(-.4f, .4f);
                if (order < 3 && (k > 0 || order > 0) && (order == 0 || R(0, 1) < .9f))
                {
                    int n = order == 0 ? 2 : 1;
                    for (int i = 0; i < n; i++)
                    {
                        var o = Dir(side + i * 2.8f);
                        var b = (d * R(.35f, .8f) + o * R(.6f, 1) + Vector3.up * R(-.2f, .25f)).normalized;
                        Branch(foot, Vector3.Lerp(p, q, R(.3f, 1)), b, len * (order == 0 ? R(.6f, .95f) : R(.42f, .62f)), Mathf.Max(r * thin * (order == 0 ? .3f : .55f), .002f), order + 1);
                    }
                }
                if (order >= 2) // leaves gather toward the tips and leave holes of light between the twigs
                    for (int l = R(0, 1) < .75f ? 1 : 0; l > 0; l--)
                        Leaf(Vector3.Lerp(p, q, R(0, 1)), (d * .7f + new Vector3(R(-1, 1), R(-.8f, .5f), R(-1, 1))).normalized, R(.045f, .078f));
                p = q;
            }
        }

        void Put(Vector3 p, Vector3 onAxis) { V.Add(p); axis.Add(onAxis); info.Add(current); }
        void Quad(int a, int b, int c, int d) { T.Add(a); T.Add(b); T.Add(c); T.Add(b); T.Add(d); T.Add(c); }

        void Limb(Vector3 a, Vector3 b, float ra, float rb, int sides)
        {
            int s = V.Count;
            var d = (b - a).normalized;
            var u = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized;
            var w = Vector3.Cross(d, u);
            for (int i = 0; i < sides; i++) { float t = i * Mathf.PI * 2 / sides; var o = u * Mathf.Cos(t) + w * Mathf.Sin(t); Put(a + o * ra, a); Put(b + o * rb, b); }
            for (int i = 0; i < sides; i++) Quad(s + 2 * i, s + 2 * ((i + 1) % sides), s + 2 * i + 1, s + 2 * ((i + 1) % sides) + 1);
        }

        void Leaf(Vector3 at, Vector3 d, float len)
        {
            var side = Vector3.Cross(d, new Vector3(R(-1, 1), R(-1, 1), R(-1, 1))).normalized * len * .25f;
            int o = V.Count;
            Put(at, at); Put(at + d * len * .3f - side, at); Put(at + d * len * .3f + side, at);
            Put(at + d * len * .65f - side * .8f, at); Put(at + d * len * .65f + side * .8f, at); Put(at + d * len, at);
            foreach (int i in new[] { 0, 1, 2, 1, 3, 2, 2, 3, 4, 3, 5, 4 }) T.Add(o + i);
        }
    }
}
