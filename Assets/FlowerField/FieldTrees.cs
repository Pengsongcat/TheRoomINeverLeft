using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TRINL.Lighting
{
    /// Slim trees at real size, made when Play starts and only seen as shadows. During their Shadow Clip they stand:
    /// outside the light they are simply there, in the light they slowly grow. After the clip they go the same way.
    public sealed class FieldTrees : ShadowCaster
    {
        public Shader shadowShader;
        [Tooltip("Where each tree stands, from this object: x to the right, y to the front, z the radius of its trunk (metres). At most 10. Read when Play starts.")]
        public Vector3[] places =
        {
            new(-.45f, 1.20f, .105f), new(-1.50f, 1.05f, .13f), new(.15f, -.35f, .09f), new(-1.30f, -1.00f, .10f), new(-2.20f, .40f, .115f),
            new(-1.00f, 2.25f, .12f), new(-2.45f, -1.20f, .10f), new(-3.3f, 1.3f, .13f), new(-2.3f, 2.2f, .11f), new(-3.6f, -.4f, .10f),
        };
        public int seed = 213;
        [Tooltip("Flowers they stand among: they fade together with them. May stay empty.")]
        public FlowerField among;
        [Tooltip("Seconds a tree in the light takes to grow.")]
        [Range(1, 12)] public float treeGrows = 6;
        [Tooltip("Seconds a tree in the light takes to shrink back.")]
        [Range(.5f, 8)] public float treeShrinks = 3.5f;
        [Tooltip("Softest edge of a tree's shadow close to the visitor (metres); farther trees are softer still.")]
        [Range(0, .3f)] public float treeSoftness = .006f;
        [Tooltip("How fast a tree's shadow blurs with distance from the flashlight: crisp leaves close by, soft spots of light farther away.")]
        [Range(0, 3)] public float treeBlurWithDistance = 1.6f;
        [Range(0, .3f)] public float wind = .09f;

        FlowerFieldTrees trees;
        Material mat;
        int look;
        static readonly int Look = Shader.PropertyToID("_Look"), TreeGrown = Shader.PropertyToID("_TreeGrown");

        /// How many are standing now.
        public int Count => trees == null ? 0 : trees.Count;
        public override bool AnyThere => Count > 0;
        public override Material Material => mat;
        /// For the flowers: x, z and how far each has grown.
        public Vector4[] Shade => trees?.Shade;

        protected override void OnEnable()
        {
            base.OnEnable();
            mat = new Material(shadowShader);
            var at = new Vector3[Mathf.Min(places.Length, FlowerFieldTrees.Length)];
            for (int i = 0; i < at.Length; i++) at[i] = places[i] + new Vector3(transform.position.x, transform.position.z, 0);
            trees = new FlowerFieldTrees(seed, at);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            trees?.Release();
            trees = null;
            if (mat) Destroy(mat);
        }

        public override void Prepare(FlashlightShadows light)
        {
            bool come = Cue > 0;
            if (light.Restarted) trees.Clear();
            trees.Turn(come, light.Restarted ? 1 : light.Passed / (come ? treeGrows : treeShrinks), light.Lamp, light.Dir, light.Seen, light.darkBeyond);
            mat.SetVector("_Wind", new Vector4(wind * .94f, wind * .39f, Time.time, 0));
            if (Count > 0) look = light.Kind(new ShadowLook { softness = Mathf.Max(treeSoftness * light.blur, .001f), blurWithDistance = treeBlurWithDistance, darkness = 1, fine = true, strength = among ? among.Strength : 1 });
        }

        public override void Draw(FlashlightShadows light, CommandBuffer cmd)
        {
            if (Count == 0) return;
            cmd.SetGlobalFloat(Look, look);
            for (int i = 0; i < FlowerFieldTrees.Length; i++)
            {
                if (!trees[i] || !light.Reaches(trees.At(i), FlowerFieldTrees.Around + .1f, light.reach)) continue;
                cmd.SetGlobalFloat(TreeGrown, trees.Grown(i));
                cmd.DrawMesh(trees[i], Matrix4x4.identity, mat, 0, 0);
                light.Triangles += (int)(trees[i].GetIndexCount(0) / 3);
            }
        }

        public override void Mark(List<Vector2> spots) { for (int i = 0; trees != null && i < FlowerFieldTrees.Length; i++) if (trees[i]) spots.Add(trees.At(i)); }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            UnityEditor.Handles.color = Color.white;
            foreach (var p in places) UnityEditor.Handles.DrawSolidDisc(new Vector3(transform.position.x + p.x, 0, transform.position.z + p.y), Vector3.up, p.z);
        }
#endif
    }
}
