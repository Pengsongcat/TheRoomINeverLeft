using UnityEngine;

namespace TRINL.Lighting
{
    /// Fades the insects in as the field appears, keeps them and the breeze going after their recordings end, for as long as there are flowers,
    /// and fades them out once the whole field has gone.
    public sealed class FlowerFieldNature : MonoBehaviour
    {
        public FlowerField field;
        [Tooltip("Insects and breeze in a loop.")]
        public AK.Wwise.Event nature;
        [Tooltip("Where they sound from: the object the scene's own insects play on.")]
        public GameObject from;
        [Tooltip("Sound time in seconds at which they take over, just as the recordings begin to fade.")]
        public float takesOver = 71.5f;
        [Tooltip("Seconds the fade takes after the last flower has gone.")]
        [Range(0, 30)] public float fadeOut = 8;

        uint playing;
        bool finished;
        float volume = -1;

        void Update()
        {
            if (!field || !from) return;
            Volume(field.Coming);
            if (field.SoundTime < takesOver) // not there yet, or started again
            {
                Stop(.2f);
                finished = false;
                return;
            }
            if (playing == 0 && !finished) playing = nature.Post(from);
            if (playing != 0 && field.FieldGone)
            {
                Stop(fadeOut);
                finished = true;
            }
        }

        void OnDisable()
        {
            Stop(.2f);
            if (from) Volume(1);
            volume = -1;
        }

        // On top of the levels set in Wwise
        void Volume(float to)
        {
            if (Mathf.Approximately(to, volume)) return;
            if (AkUnitySoundEngine.IsInitialized() && AkUnitySoundEngine.SetGameObjectOutputBusVolume(from, null, to) == AKRESULT.AK_Success) volume = to;
        }

        void Stop(float seconds)
        {
            if (playing == 0) return;
            AkUnitySoundEngine.StopPlayingID(playing, (int)(seconds * 1000), AkCurveInterpolation.AkCurveInterpolation_Sine);
            playing = 0;
        }
    }
}
