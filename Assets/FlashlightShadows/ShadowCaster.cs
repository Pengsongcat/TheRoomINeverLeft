using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TRINL.Lighting
{
    /// How a shadow looks. Things with the same look share one entry, and up to 16 different looks can be on the floor at once.
    public struct ShadowLook
    {
        /// Softest edge close to the visitor in metres. 0: soft by height, like flowers: the higher above the ground, the softer.
        public float softness;
        /// How fast that edge gets softer with distance from the flashlight.
        public float blurWithDistance;
        /// How dark it is, 0 to 1.
        public float darkness;
        /// Looks closer, so thin twigs and small leaves stay readable. Costs a little more.
        public bool fine;
        /// 1 there, 0 faded away.
        public float strength;
    }

    /// Something that throws a shadow in the light of FlashlightShadows. For a model use ShadowObject, for many copies ShadowSpawner; derive from this for something special.
    public abstract class ShadowCaster : MonoBehaviour
    {
        internal static readonly List<ShadowCaster> All = new();

        /// How much of it a Shadow Clip on a timeline lets be there: 0 nothing, 1 everything.
        public float Cue { get; internal set; }
        /// Time on that timeline, and in the running clip: seconds since its start, its length, and whether its ease out has begun.
        public double CueNow { get; internal set; }
        public float CueTime { get; internal set; }
        public float CueLength { get; internal set; }
        public bool CueLeaving { get; internal set; }

        /// Whether any of it stands somewhere now, so another group can wait for it to go.
        public virtual bool AnyThere => false;

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);

        /// A material of its own that needs to know the light, or null.
        public virtual Material Material => null;
        /// Whether something lies on top of the rest and should stand out from it.
        public virtual bool HasTop => false;
        /// Called first each frame: decide what is there and ask the light for a look.
        public abstract void Prepare(FlashlightShadows light);
        public abstract void Draw(FlashlightShadows light, CommandBuffer cmd);
        public virtual void DrawTop(FlashlightShadows light, CommandBuffer cmd) { }

        /// For the test map's ground plan: how bright this spot is, 0 for nothing, and single things to mark.
        public virtual float PlanAt(float x, float z) => 0;
        public virtual void Mark(List<Vector2> spots) { }
    }
}
