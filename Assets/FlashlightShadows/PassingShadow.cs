using UnityEngine;
using UnityEngine.Rendering;

namespace TRINL.Lighting
{
    /// A blurry block that drives past, such as a car, only seen where the flashlight shines. One at a time.
    /// It passes this object exactly in the middle of its Shadow Clip, so move the clip to move the moment.
    public sealed class PassingShadow : ShadowCaster
    {
        [Tooltip("Length and width (metres).")]
        public Vector2 size = new(4.5f, 1.8f);
        [Tooltip("Metres per second, from left to right; negative drives from right to left.")]
        [Range(-15, 15)] public float speed = 3;
        [Tooltip("How much its road is turned against the front wall (degrees).")]
        [Range(-45, 45)] public float turn = 8;
        [Tooltip("How far the block leans: metres its far side is ahead of its near side, for each metre of width.")]
        [Range(-1.5f, 1.5f)] public float skew = .55f;
        [Tooltip("Width of its soft edge close to the flashlight (metres); it gets softer farther away.")]
        [Range(.02f, 1)] public float blur = .13f;
        [Range(0, 1)] public float darkness = .97f;

        Vector2 Way => new(Mathf.Cos(turn * Mathf.Deg2Rad), Mathf.Sin(turn * Mathf.Deg2Rad));
        /// Its middle on the floor now.
        public Vector2 Centre => new Vector2(transform.position.x, transform.position.z) + Way * (speed * (CueTime - CueLength / 2));
        public override bool AnyThere => Cue > 0;

        public override void Prepare(FlashlightShadows light)
        {
            if (Cue > 0) light.block = new FlashlightShadows.Block { centre = Centre, way = Way, size = size, lean = skew, soft = blur, dark = darkness };
        }

        public override void Draw(FlashlightShadows light, CommandBuffer cmd) { } // the light draws it

#if UNITY_EDITOR
        // Its road, with the block where it passes in the middle of the clip
        void OnDrawGizmosSelected()
        {
            var at = new Vector3(transform.position.x, 0, transform.position.z);
            Vector3 way = new(Way.x, 0, Way.y), side = new(-Way.y, 0, Way.x), lean = way * skew;
            Vector3 P(float along, float across) => at + way * along + (side + lean) * across;
            float a = size.x / 2, b = size.y / 2;
            Gizmos.color = Color.white;
            Gizmos.DrawLine(P(-a, -b), P(a, -b)); Gizmos.DrawLine(P(a, -b), P(a, b)); Gizmos.DrawLine(P(a, b), P(-a, b)); Gizmos.DrawLine(P(-a, b), P(-a, -b));
            Gizmos.DrawLine(at - way * 6, at + way * 6);
        }
#endif
    }
}
