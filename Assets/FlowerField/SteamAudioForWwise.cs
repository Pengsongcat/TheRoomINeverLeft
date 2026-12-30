using SteamAudio;
using UnityEngine;

namespace TRINL.Lighting
{
    /// Lets the 3D Wwise sounds of this scene play. The project's Steam Audio setting is Unity audio, which other
    /// scenes need; this switches it to Wwise while the scene plays and puts it back afterwards. The asset is not saved.
    [DefaultExecutionOrder(-1000)]
    public sealed class SteamAudioForWwise : MonoBehaviour
    {
        AudioEngineType before;
        bool changed;

        void Awake()
        {
            before = SteamAudioSettings.Singleton.audioEngine;
            if (before == AudioEngineType.Wwise) return;
            changed = true;
            var old = FindFirstObjectByType<SteamAudioManager>();
            if (old)
            {
                SteamAudioManager.ShutDown();
                DestroyImmediate(old.gameObject); // or it would shut down a second time on exit
            }
            SteamAudioSettings.Singleton.audioEngine = AudioEngineType.Wwise;
            SteamAudioManager.Initialize(ManagerInitReason.Playing);
        }

        void OnDestroy()
        {
            if (changed) SteamAudioSettings.Singleton.audioEngine = before;
        }
    }
}
