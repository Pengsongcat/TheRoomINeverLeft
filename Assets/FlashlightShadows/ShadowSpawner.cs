using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TRINL.Lighting
{
    /// Fills an area of the floor with copies of 3D models that are only seen as shadows in the visitor's flashlight.
    /// A Shadow Clip on a timeline says from when to when they may be there; each one then waits until the light is off it,
    /// so nobody sees it pop up. Move and turn the object itself to place the area; its scale is not used.
    public sealed class ShadowSpawner : ShadowCaster
    {
        public enum Shape { Box, Circle }
        public enum Change
        {
            [Tooltip("Comes and goes only while the flashlight is not on it, so nobody sees it happen.")] OnlyInTheDark,
            [Tooltip("Outside the light at once; in the light it slowly grows or shrinks.")] GrowsInTheLight
        }
        [System.Serializable] public struct Model
        {
            [Tooltip("A model or prefab. It needs few triangles, because it is drawn many times.")]
            public GameObject model;
            [Tooltip("How often it is picked compared with the others. 0 counts as 1.")]
            [Min(0)] public float share;
        }

        [Header("What")]
        public Model[] models = new Model[0];
        [Tooltip("How many. Fewer if the area has no room left for them at this spacing.")]
        [Range(1, 500)] public int amount = 20;
        [Tooltip("Least distance between the middles of two (metres).")]
        [Range(0, 5)] public float spacing = .5f;
        [Tooltip("Smallest and biggest size; 1 is the size of the model.")]
        public Vector2 sizes = new(.9f, 1.1f);
        [Tooltip("Each one is turned its own way. Off: all face the same way as this object.")]
        public bool randomTurn = true;
        [Tooltip("Another number gives another layout. The same number always gives the same one, in every show.")]
        public int seed = 1;

        [Header("Where (drag the handles in the Scene view)")]
        public Shape shape = Shape.Box;
        [Tooltip("Width and depth of the area (metres); a circle uses the width.")]
        public Vector2 area = new(3, 3);

        [Header("When")]
        [Tooltip("On: only there during a Shadow Clip on a timeline. Off: always there.")]
        public bool onTimeline = true;
        public Change change = Change.OnlyInTheDark;
        [Tooltip("Seconds one of them takes to grow or shrink in the light.")]
        [Range(.1f, 20)] public float grows = 4;
        [Tooltip("None of these appears before the last one of that group has gone.")]
        public ShadowCaster waitFor;

        [Header("Look")]
        public ShadowObject.Edge edge = ShadowObject.Edge.Even;
        [Tooltip("Softest edge close to the visitor (metres). Not used by height.")]
        [Range(.001f, .3f)] public float softness = .03f;
        [Tooltip("How fast the edge gets softer with distance from the flashlight. Not used by height.")]
        [Range(0, 3)] public float blurWithDistance = 1;
        [Range(0, 1)] public float darkness = 1;

        [Header("Movement")]
        [Tooltip("How far the wind bends them. 0: they stand still; the flower field uses .09.")]
        [Range(0, .3f)] public float sway = 0;
        [Tooltip("Those closer to the visitor than this shrink away (metres). 0: they stay.")]
        [Range(0, 2)] public float makeRoom = 0;

        /// One of them: where it stands in the area (x, z), its size, its turn in degrees, and which model it is.
        public struct Spot { public Vector2 at; public float size, turn; public int model; }
        public IReadOnlyList<Spot> Spots { get { if (stale) Layout(); return spots; } }
        /// How many stand now, also half grown.
        public int Standing { get; private set; }
        public override bool AnyThere => Standing > 0;

        sealed class Built
        {
            public readonly List<(Mesh mesh, Matrix4x4 at)> parts = new();
            public readonly List<Mesh> own = new();
            public float radius, height;
            public int triangles;
        }

        readonly List<Spot> spots = new();
        readonly List<Built> built = new();
        float[] there = new float[0]; // 0 not there, 1 fully grown
        bool stale = true, atOnce;
        int kind;
        static readonly int Foot = Shader.PropertyToID("_Foot"), Sway = Shader.PropertyToID("_Sway");
        /// From here on one group slows the shadows down noticeably.
        public const int ManyTriangles = 500000;

        void OnValidate()
        {
            area = Vector2.Max(area, Vector2.one * .1f);
            sizes = Vector2.Max(sizes, Vector2.one * .01f);
            stale = true;
        }

        /// Lays them out again after a change from outside the Inspector.
        public void Refit() => stale = true;

        void Layout()
        {
            stale = false;
            spots.Clear();
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
            float all = 0;
            foreach (var m in models) if (m.model) all += Share(m);
            if (all <= 0) return;
            for (int i = 0; i < amount; i++)
                for (int tries = 0; tries < 60; tries++)
                {
                    var at = new Vector2(R(-.5f, .5f), R(-.5f, .5f));
                    if (shape == Shape.Circle && at.sqrMagnitude > .25f) continue;
                    at = Vector2.Scale(at, shape == Shape.Circle ? Vector2.one * area.x : area);
                    if (spots.Exists(s => (s.at - at).sqrMagnitude < spacing * spacing)) continue;
                    float pick = R(0, all);
                    int which = -1;
                    for (int m = 0; m < models.Length; m++)
                    {
                        if (!models[m].model) continue;
                        which = m;
                        if ((pick -= Share(models[m])) < 0) break;
                    }
                    spots.Add(new Spot { at = at, size = R(sizes.x, sizes.y), turn = randomTurn ? R(0, 360) : 0, model = which });
                    break;
                }
        }

        static float Share(Model m) => m.share > 0 ? m.share : 1;

        /// Where this one stands in the room.
        public Vector3 At(Spot s)
        {
            var p = transform.position + Quaternion.Euler(0, transform.eulerAngles.y, 0) * new Vector3(s.at.x, 0, s.at.y);
            return new Vector3(p.x, 0, p.z); // always on the floor
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            var box = new GameObject("Shadow models") { hideFlags = HideFlags.HideAndDontSave };
            box.SetActive(false); // so nothing in a copied prefab ever starts
            foreach (var m in models) built.Add(Build(m.model, box.transform));
            Destroy(box);
            stale = true;
            Standing = 0;
            there = new float[0];
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            foreach (var b in built) foreach (var m in b.own) Destroy(m);
            built.Clear();
            Standing = 0;
        }

        static Built Build(GameObject model, Transform box)
        {
            var b = new Built();
            if (!model) return b;
            var copy = Instantiate(model, box);
            var home = Matrix4x4.Translate(-copy.transform.position);
            float low = float.MaxValue, high = float.MinValue;
            void Part(Mesh mesh, Matrix4x4 at)
            {
                at = home * at;
                b.parts.Add((mesh, at));
                for (int s = 0; s < mesh.subMeshCount; s++) if (mesh.GetTopology(s) == MeshTopology.Triangles) b.triangles += (int)(mesh.GetIndexCount(s) / 3);
                var e = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = at.MultiplyPoint3x4(e.center + Vector3.Scale(e.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 2) * 2 - 1)));
                    low = Mathf.Min(low, p.y); high = Mathf.Max(high, p.y);
                    b.radius = Mathf.Max(b.radius, new Vector2(p.x, p.z).magnitude);
                }
            }
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || !Shown(r.transform, copy.transform)) continue;
                if (r is SkinnedMeshRenderer s && s.sharedMesh) // in the pose it was saved in
                {
                    var mesh = new Mesh { hideFlags = HideFlags.DontSave };
                    s.BakeMesh(mesh, true);
                    b.own.Add(mesh);
                    Part(mesh, s.transform.localToWorldMatrix);
                }
                else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh) Part(f.sharedMesh, f.transform.localToWorldMatrix);
            }
            if (b.parts.Count == 0) { Debug.LogWarning($"{model.name} has no mesh, so it throws no shadow.", model); return b; }
            var lift = Matrix4x4.Translate(Vector3.up * -low); // whatever its pivot is, it stands on the floor
            for (int i = 0; i < b.parts.Count; i++) b.parts[i] = (b.parts[i].mesh, lift * b.parts[i].at);
            b.height = high - low;
            return b;
        }

        static bool Shown(Transform t, Transform top)
        {
            for (; t && t != top; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        void Fresh()
        {
            Layout();
            there = new float[spots.Count];
            atOnce = true;
            long n = 0;
            foreach (var s in spots) n += built[s.model].triangles;
            if (n > ManyTriangles) Debug.LogWarning($"{name}: {spots.Count} shadows with {n / 1000:N0}k triangles together. Use simpler models or fewer of them, or the frame rate may drop.", this);
        }

        Bounds Around(Spot s, float size)
        {
            var b = built[s.model];
            float round = b.radius * size, high = b.height * size;
            return new Bounds(At(s) + Vector3.up * (high * .5f), new Vector3(round * 2, high, round * 2));
        }

        // How big it is now, 0 while it is not there
        float Size(int i, Vector2 visitor)
        {
            if (there[i] <= 0) return 0;
            float size = spots[i].size * Mathf.SmoothStep(0, 1, there[i]);
            if (makeRoom <= 0) return size;
            var p = At(spots[i]);
            return size * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(makeRoom * .5f, makeRoom, Vector2.Distance(visitor, new Vector2(p.x, p.z))));
        }

        public override void Prepare(FlashlightShadows light)
        {
            if (stale || there.Length != spots.Count) Fresh();
            bool now = light.Restarted || atOnce, blocked = !now && waitFor && waitFor != this && waitFor.AnyThere;
            atOnce = false;
            float part = onTimeline ? Cue : 1;
            Standing = 0;
            for (int i = 0; i < spots.Count; i++)
            {
                float wanted = (i + .5f) / spots.Count < part ? 1 : 0; // while a clip fades in, one after the other may come
                if (there[i] != wanted && !(blocked && wanted > 0 && there[i] <= 0))
                {
                    if (now || !light.Touches(Around(spots[i], spots[i].size))) there[i] = wanted;
                    else if (change == Change.GrowsInTheLight) there[i] = Mathf.MoveTowards(there[i], wanted, light.Passed / grows);
                }
                if (there[i] > 0) Standing++;
            }
            if (Standing > 0) kind = light.Kind(new ShadowLook { softness = edge == ShadowObject.Edge.ByHeight ? 0 : softness * light.blur, blurWithDistance = blurWithDistance, darkness = 1, fine = edge == ShadowObject.Edge.Fine, strength = darkness });
        }

        public override void Draw(FlashlightShadows light, CommandBuffer cmd)
        {
            if (Standing == 0) return;
            cmd.SetGlobalVector(Sway, new Vector4(sway * .94f, sway * .39f, Time.time, 0));
            float yaw = transform.eulerAngles.y;
            for (int i = 0; i < spots.Count; i++)
            {
                float size = Size(i, light.Body);
                if (size < .01f || !light.Reaches(Around(spots[i], size))) continue;
                var p = At(spots[i]);
                var at = Matrix4x4.TRS(p, Quaternion.Euler(0, yaw + spots[i].turn, 0), Vector3.one * size);
                cmd.SetGlobalVector(Foot, new Vector4(p.x, p.z, kind, 0));
                foreach (var (mesh, part) in built[spots[i].model].parts) light.DrawModel(cmd, mesh, at * part);
            }
            cmd.SetGlobalVector(Sway, Vector4.zero);
        }

        public override void Mark(List<Vector2> marks)
        {
            for (int i = 0; i < there.Length && i < spots.Count; i++)
                if (there[i] > 0) { var p = At(spots[i]); marks.Add(new Vector2(p.x, p.z)); }
        }

#if UNITY_EDITOR
        // The area, and where each one will stand
        void OnDrawGizmosSelected()
        {
            var floor = new Vector3(transform.position.x, 0, transform.position.z);
            UnityEditor.Handles.matrix = Matrix4x4.TRS(floor, Quaternion.Euler(0, transform.eulerAngles.y, 0), Vector3.one);
            UnityEditor.Handles.color = new Color(1, 1, 1, .8f);
            if (shape == Shape.Circle) UnityEditor.Handles.DrawWireDisc(Vector3.zero, Vector3.up, area.x * .5f);
            else UnityEditor.Handles.DrawWireCube(Vector3.zero, new Vector3(area.x, 0, area.y));
            foreach (var s in Spots) UnityEditor.Handles.DrawSolidDisc(new Vector3(s.at.x, 0, s.at.y), Vector3.up, .05f * s.size);
            UnityEditor.Handles.matrix = Matrix4x4.identity;
        }
#endif
    }
}
