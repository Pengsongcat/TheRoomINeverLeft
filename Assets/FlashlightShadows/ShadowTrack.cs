using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TRINL.Lighting
{
    /// Timeline track for one Shadow Spawner or Shadow Object: its shadows may be there during the Shadow Clips.
    [TrackColor(.35f, .35f, .4f)]
    [TrackClipType(typeof(ShadowClip))]
    [TrackBindingType(typeof(ShadowCaster))]
    public sealed class ShadowTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount) 
        {
            var mixer = ScriptPlayable<Mixer>.Create(graph, inputCount);
            mixer.GetBehaviour().clips = System.Linq.Enumerable.ToArray(GetClips());
            return mixer;
        }

        sealed class Mixer : PlayableBehaviour
        {
            public TimelineClip[] clips;
            ShadowCaster bound;

            public override void ProcessFrame(Playable playable, FrameData info, object playerData)
            {
                bound = playerData as ShadowCaster;
                if (!bound) return;
                float sum = 0;
                for (int i = 0; i < playable.GetInputCount(); i++) sum += playable.GetInputWeight(i);
                bound.Cue = Mathf.Clamp01(sum);
                double now = playable.GetTime();
                bound.CueNow = now;
                foreach (var c in clips)
                {
                    if (now < c.start || now >= c.end) continue;
                    bound.CueTime = (float)(now - c.start);
                    bound.CueLength = (float)c.duration;
                    bound.CueLeaving = c.easeOutDuration > 0 && now >= c.end - c.easeOutDuration;
                }
            }

            // The timeline has ended or was stopped
            public override void OnPlayableDestroy(Playable playable) { if (bound) bound.Cue = 0; }
        }
    }
}
