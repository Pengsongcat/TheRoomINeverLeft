using System.Collections.Generic;
using UnityEngine;

namespace TRINL.Lighting
{
    /// Builds the plants of FlowerField at real size, one mesh per square metre.
    /// Every vertex also carries its plant's root and the stem point it belongs to, so the shader can
    /// shorten a plant near the visitor without squashing its flowers.
    sealed class FlowerFieldPlants
    {
        readonly System.Random rnd;
        readonly int tile;
        List<Vector3> V, axis;
        List<Vector4> plant;
        List<int> T;
        Vector4 current;

        sealed class Bin { public readonly List<Vector3> V = new(), axis = new(); public readonly List<Vector4> plant = new(); public readonly List<int> T = new(); }

        public FlowerFieldPlants(int seed, int tile) { rnd = new System.Random(seed); this.tile = tile; }

        public void Build(float flowerDensity, float grassDensity, float rapeDensity, Mesh[] grass, Mesh[] flowers)
        {
            Bin[] g = Bins(), f = Bins();
            Spread(grassDensity, 0, 1, (x, z) =>
            {
                Begin(g, x, z, .42f, R(0, 1) < .5f ? 0 : 3);
                Tuft(x, z, R(.36f, .66f) * (.6f + .8f * Mathf.PerlinNoise((x + 7) * .55f + 20, z * .55f + 9)), 15);
            });
            Spread(rapeDensity, 0, 1, (x, z) =>
            {
                int n = rnd.Next(2, 5);
                for (int i = 0; i < n; i++)
                {
                    float px = Mathf.Clamp(x + R(-.13f, .13f), 0, tile - .001f), pz = Mathf.Clamp(z + R(-.13f, .13f), 0, tile - .001f);
                    Begin(f, px, pz, .8f, 2);
                    Rape(px, pz, R(.4f, .85f));
                }
            });
            Spread(flowerDensity, .2f, .8f, (x, z) => { Begin(f, x, z, .46f, 1); Cosmos(x, z, R(.55f, 1)); });
            Finish(g, grass, "grass");
            Finish(f, flowers, "flowers");
        }

        Bin[] Bins() { var b = new Bin[tile * tile]; for (int i = 0; i < b.Length; i++) b[i] = new Bin(); return b; }

        // One plant per square of an even grid, moved about inside it
        void Spread(float density, float a, float b, System.Action<float, float> put)
        {
            if (density <= 0) return;
            int n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(density) * tile));
            float cell = (float)tile / n;
            for (int x = 0; x < n; x++) for (int z = 0; z < n; z++) put(Mathf.Min((x + R(a, b)) * cell, tile - .001f), Mathf.Min((z + R(a, b)) * cell, tile - .001f));
        }

        void Begin(Bin[] bins, float x, float z, float clear, int kind)
        {
            var b = bins[(int)z * tile + (int)x];
            V = b.V; axis = b.axis; plant = b.plant; T = b.T;
            current = new Vector4(x, z, clear, kind);
        }

        static void Finish(Bin[] bins, Mesh[] to, string name)
        {
            for (int i = 0; i < bins.Length; i++)
            {
                if (bins[i].T.Count == 0) { to[i] = null; continue; }
                var m = new Mesh { name = $"Field {name} {i}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
                m.SetVertices(bins[i].V); m.SetUVs(0, bins[i].plant); m.SetUVs(1, bins[i].axis); m.SetTriangles(bins[i].T, 0);
                m.UploadMeshData(true);
                to[i] = m;
            }
        }

        float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
        static Vector3 V3(float x, float y, float z) => new(x, y, z);
        static Vector3 Dir(float a) => new(Mathf.Cos(a), 0, Mathf.Sin(a));
        void Put(Vector3 p, Vector3 onAxis) { V.Add(p); axis.Add(onAxis); plant.Add(current); }

        void Stalk(Vector3 a, Vector3 b, float ra, float rb)
        {
            int s = V.Count;
            var d = (b - a).normalized;
            var u = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized;
            var w = Vector3.Cross(d, u);
            for (int i = 0; i < 3; i++) { float t = i * Mathf.PI * 2 / 3; var o = u * Mathf.Cos(t) + w * Mathf.Sin(t); Put(a + o * ra, a); Put(b + o * rb, b); }
            for (int i = 0; i < 3; i++) { int p = s + 2 * i, q = s + 2 * ((i + 1) % 3); Tri(p, q, p + 1); Tri(q, q + 1, p + 1); }
        }

        void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }

        // A flat strip through points, wide at the bottom and tapering, or leaf-shaped
        void Strip(Vector3[] p, Vector3 side, float w, bool leaf)
        {
            int o = V.Count, n = p.Length;
            for (int i = 0; i < n; i++)
            {
                float a = (float)i / (n - 1), k = leaf ? Mathf.Sin(Mathf.PI * (.12f + .88f * a)) + .05f : (a < .34f ? .42f + 1.7f * a : 1) * (1 - .9f * a * a);
                Put(p[i] - side * w * k * .5f, p[i]); Put(p[i] + side * w * k * .5f, p[i]);
            }
            for (int i = 0; i < n - 1; i++) { int q = o + 2 * i; Tri(q, q + 1, q + 2); Tri(q + 1, q + 3, q + 2); }
        }

        void Tuft(float x, float z, float h, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var o = Dir(R(0, 6.283f)) * R(.01f, .09f);
                var f = V3(x + o.x, -.01f, z + o.z);
                float bh = h * R(.45f, 1.05f), w = R(.010f, .017f), b = bh * R(.12f, .95f);
                var d = Dir(R(0, 6.283f));
                Strip(new[] { f, f + d * b * .10f + V3(0, bh * .36f, 0), f + d * b * .42f + V3(0, bh * .72f, 0), f + d * b + V3(0, bh * (1.02f - .38f * b / bh) * R(.92f, 1), 0) }, Dir(R(0, 3.14f)), w, false);
            }
            for (int i = 0; i < 3; i++) // a few taller stems with seed heads
            {
                float q = h * R(1.05f, 1.5f);
                var d = Dir(R(0, 6.283f));
                Vector3 a = V3(x, 0, z), b = a + d * q * .12f + V3(0, q * .7f, 0), c = a + d * q * .30f + V3(0, q, 0);
                Stalk(a, b, .0028f, .0022f); Stalk(b, c, .0022f, .0016f);
                Vector3 e = c + d * .05f + V3(0, .015f, 0), t = c + d * .10f - V3(0, .01f, 0), m = (c + e) * .5f + V3(0, .008f, 0);
                Strip(new[] { c, m, e, t }, Vector3.Cross(d, Vector3.up), .016f, true); Strip(new[] { c, m, e, t }, Vector3.up, .016f, true);
            }
        }

        void Bloom(Vector3 c, Vector3 n, int petals, float r, float wide, bool disc)
        {
            n.Normalize();
            var u = Vector3.Cross(n, V3(.3f, .2f, .9f)).normalized;
            var v = Vector3.Cross(n, u);
            float a0 = R(0, 6.283f);
            if (disc)
            {
                int q = V.Count; Put(c, c);
                for (int i = 0; i < 8; i++) Put(c + (u * Mathf.Cos(i * .7854f) + v * Mathf.Sin(i * .7854f)) * r * .27f, c);
                for (int i = 0; i < 8; i++) Tri(q, q + 1 + i, q + 1 + (i + 1) % 8);
            }
            for (int i = 0; i < petals; i++)
            {
                float a = a0 + i * 6.2832f / petals;
                Vector3 d = u * Mathf.Cos(a) + v * Mathf.Sin(a), e = u * -Mathf.Sin(a) + v * Mathf.Cos(a);
                int o = V.Count;
                Put(c + d * r * .1f, c); Put(c + d * r * .62f - e * r * wide, c); Put(c + d * r * .62f + e * r * wide, c);
                Put(c + d * r * .96f - e * r * wide * .6f, c); Put(c + d * r * .96f + e * r * wide * .6f, c);
                Tri(o, o + 1, o + 2); Tri(o + 1, o + 3, o + 2); Tri(o + 2, o + 3, o + 4);
            }
        }

        // Open flowers on thin stems, built facing -z; the shader turns them toward the visitor
        void Cosmos(float x, float z, float h)
        {
            var f = V3(x, 0, z);
            int n = rnd.Next(1, 4);
            for (int i = 0; i < n; i++)
            {
                float q = h * (i == 0 ? 1 : R(.6f, .95f));
                var ln = Dir(R(0, 6.283f)) * q * R(.05f, .25f);
                Vector3 m = f + ln * .3f + V3(0, q * .55f, 0), top = f + ln + V3(0, q, 0);
                Stalk(f, m, .0045f, .004f); Stalk(m, top, .004f, .003f);
                Bloom(top, V3(R(-.35f, .35f), R(.15f, .6f), -1), rnd.Next(5, 7), R(.045f, .056f), .27f, true);
                for (int j = 0; j < 7; j++)
                {
                    var a = Vector3.Lerp(f, m, R(.15f, .75f));
                    Stalk(a, a + Dir(R(0, 6.283f)) * R(.04f, .08f) + V3(0, R(.02f, .06f), 0), .0008f, .0005f);
                }
            }
        }

        // Rapeseed: branching stem, leaves low down, loose heads of four-petalled flowers
        void Rape(float x, float z, float h)
        {
            var f = V3(x, 0, z);
            var ln = Dir(R(0, 6.283f)) * h * R(0, .10f);
            Vector3 m = f + ln * .35f + V3(0, h * .5f, 0), top = f + ln + V3(0, h - .08f, 0);
            Stalk(f, m, .0055f, .004f); Stalk(m, top, .004f, .002f); Stalk(top, top + V3(0, .07f, 0), .002f, .001f); Head(top, .085f);
            int branches = rnd.Next(2, 5);
            for (int i = 0; i < branches; i++)
            {
                var a = Vector3.Lerp(m, top, (R(.42f, .78f) - .4f) / .6f);
                var e = a + Dir(i * 2.2f + R(0, 1)) * h * R(.10f, .17f) + V3(0, h * R(.12f, .24f), 0);
                if (e.y > top.y) e.y = top.y - .02f;
                Stalk(a, e, .0024f, .0014f); Head(e, .065f);
            }
            for (int i = 0; i < 7; i++)
            {
                float k = R(.02f, .5f), l = .16f * (1 - k) + .05f;
                var a = f + ln * .35f * k + V3(0, h * k, 0);
                var o = Dir(i * 2.4f + R(0, 1));
                Strip(new[] { a, a + o * l * .25f + V3(0, l * .5f, 0), a + o * l * .5f + V3(0, l * .85f, 0), a + o * l * .75f + V3(0, l, 0) }, Vector3.Cross(o, Vector3.up), l * .16f, true);
            }
        }

        void Head(Vector3 p, float s)
        {
            int n = (int)R(20, 30);
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / n;
                if (k >= .8f) break;
                var o = Dir(i * 2.4f + R(-.3f, .3f));
                Bloom(p + V3(0, s * .95f * k, 0) + o * s * (.52f - .40f * k), o + V3(0, .9f, 0), 4, .0115f, .5f, false);
            }
        }
    }
}
