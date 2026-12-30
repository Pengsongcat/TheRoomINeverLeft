using System.Collections.Generic;
using UnityEngine;

namespace TRINL.Lighting
{
    /// Builds the rocky bank on the river's side of FlowerField (+x), at real size, one mesh per metre along the water.
    /// Low, rounded river stones: a few loose ones among the last flowers, packed side by side toward the water,
    /// with a second layer lying on top of them in uneven heaps, so the shadows cross each other.
    /// They go on beyond the room, so nobody reaches the end of them.
    sealed class FlowerFieldRocks
    {
        public const int Length = 20; // metres along the water, centred on the room
        const float Wide = 4.2f;
        const float Gap = .92f; // below 1, neighbouring stones touch here and there
        readonly System.Random rnd;

        public FlowerFieldRocks(int seed) => rnd = new System.Random(seed);

        // Where the bank starts at this point along the water: never a straight line
        public static float Edge(float start, float z) => start + .28f * Mathf.Sin(1.3f * z + .6f) + .14f * Mathf.Sin(3.1f * z + 2);

        /// One mesh per metre for the stones on the ground, then as many for those on top.
        public Mesh[] Build(float start, float amount)
        {
            var meshes = new Mesh[Length * 2];
            Sphere(out var ball, out var tris);
            var placed = new List<Vector3>(); // x, z, radius
            // Biggest first, smaller ones fill in between
            Scatter(placed, 10, start, amount, .15f, .21f);
            Scatter(placed, 150, start, amount, .09f, .15f);
            Scatter(placed, 260, start, amount, .05f, .09f);

            Meshes(placed, 0, start, ball, tris, meshes);
            placed.Clear();
            Scatter(placed, 5, start + .25f, amount, .12f, .16f, 1.1f); // solid to the ground, so few are enough
            Scatter(placed, 13, start + .25f, amount, .07f, .115f, 1.1f);
            Meshes(placed, 1, start, ball, tris, meshes);
            return meshes;
        }

        // How high the heaps are here: nothing at the flowers, more toward the water
        static float Heap(float start, float x, float z) => Mathf.SmoothStep(0, 1, (x - Edge(start, z)) / 1.6f)
            * (.04f + .025f * Mathf.Sin(2.3f * x + 1.1f * z) + .015f * Mathf.Sin(3.7f * z - 1.9f * x + 1));

        void Meshes(List<Vector3> placed, int layer, float start, Vector3[] ball, int[] tris, Mesh[] meshes)
        {
            for (int m = 0; m < Length; m++)
            {
                float z0 = m - Length / 2;
                var V = new List<Vector3>(); var axis = new List<Vector3>(); var info = new List<Vector4>(); var T = new List<int>();
                foreach (var p in placed)
                    if (p.y >= z0 && p.y < z0 + 1) Rock(p, layer * (.03f + Heap(start, p.x, p.y)), ball, tris, V, axis, info, T);
                if (T.Count == 0) continue;
                var mesh = new Mesh { name = $"Field rocks {layer} {m}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
                mesh.SetVertices(V); mesh.SetUVs(0, info); mesh.SetUVs(1, axis); mesh.SetTriangles(T, 0);
                mesh.UploadMeshData(true);
                meshes[layer * Length + m] = mesh;
            }
        }

        // Tries this many places per square metre
        void Scatter(List<Vector3> placed, int tries, float start, float amount, float small, float big, float gap = Gap)
        {
            var near = new List<Vector3>[Length]; // by metre, so each stone only looks at its neighbours
            for (int m = 0; m < Length; m++) near[m] = new List<Vector3>();
            foreach (var p in placed) near[Mathf.Clamp((int)(p.y + Length * .5f), 0, Length - 1)].Add(p);
            for (int i = 0; i < tries * Length * Wide; i++)
            {
                float z = R(-Length * .5f, Length * .5f), into = R(-.25f, Wide), x = Edge(start, z) + into, r = R(small, big);
                float packed = Mathf.SmoothStep(0, 1, (into + .25f) / 1.5f); // 0 where the flowers end, 1 on the bank
                if (R(0, 1) > Mathf.Lerp(.04f, 1, packed) * amount) continue;
                float room = Mathf.Lerp(1.5f, gap, packed);
                int at = Mathf.Clamp((int)(z + Length * .5f), 0, Length - 1);
                bool free = true;
                for (int m = Mathf.Max(at - 1, 0); m <= Mathf.Min(at + 1, Length - 1) && free; m++)
                    foreach (var p in near[m])
                        if (new Vector2(p.x - x, p.y - z).magnitude < (p.z + r) * room) { free = false; break; }
                if (!free) continue;
                var stone = new Vector3(x, z, r);
                placed.Add(stone); near[at].Add(stone);
            }
        }

        // A flattened ball worn smooth: a few shallow flat faces, partly sunk into the ground
        void Rock(Vector3 at, float lift, Vector3[] ball, int[] tris, List<Vector3> V, List<Vector3> axis, List<Vector4> info, List<int> T)
        {
            float r = at.z, tall = R(.45f, .65f), turn = R(0, 6.283f), stretch = R(.62f, 1);
            var cuts = new Vector4[11];
            for (int i = 0; i < cuts.Length; i++)
            {
                var n = new Vector3(R(-1, 1), R(-.5f, 1), R(-1, 1)).normalized;
                cuts[i] = new Vector4(n.x, n.y, n.z, R(.66f, .97f));
            }
            int o = V.Count;
            float order = R(0, 1), cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
            foreach (var d in ball)
            {
                float far = 1;
                foreach (var c in cuts) { float k = d.x * c.x + d.y * c.y + d.z * c.z; if (k > .05f) far = Mathf.Min(far, c.w / k); }
                var p = d * (far * r * 1.16f);
                float y = p.y * tall + r * .18f + lift;
                if (lift > 0 && d.y < 0)
                {
                    // Solid down to the ground: with a gap below it, the shadow lands away from the stone and the stone seems to float
                    float down = Mathf.Clamp01(-d.y / .6f), flat = Mathf.Sqrt(Mathf.Max(1 - d.y * d.y, .0001f));
                    p *= Mathf.Min(1 / flat, 3) * (1 + .05f * down);
                    y = Mathf.Lerp(r * .18f + lift, -.05f, down);
                }
                p = new Vector3(p.x, y, p.z * stretch);
                V.Add(new Vector3(at.x + p.x * cos - p.z * sin, p.y, at.y + p.x * sin + p.z * cos));
                axis.Add(new Vector3(at.x, order, at.y)); // order: when this rock appears among the others
                info.Add(new Vector4(at.x, at.y, r + .2f, 4));
            }
            foreach (int t in tris) T.Add(o + t);
        }

        static void Sphere(out Vector3[] points, out int[] tris)
        {
            float g = (1 + Mathf.Sqrt(5)) / 2;
            var p = new List<Vector3> { new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g), new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1) };
            var t = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int pass = 0; pass < 2; pass++)
            {
                var mid = new Dictionary<(int, int), int>();
                int Mid(int a, int b)
                {
                    var key = a < b ? (a, b) : (b, a);
                    if (!mid.TryGetValue(key, out int i)) { i = p.Count; p.Add((p[a].normalized + p[b].normalized) * .5f); mid[key] = i; }
                    return i;
                }
                var next = new List<int>();
                for (int i = 0; i < t.Count; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                t = next;
            }
            points = p.ConvertAll(v => v.normalized).ToArray();
            tris = t.ToArray();
        }

        float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
    }
}
