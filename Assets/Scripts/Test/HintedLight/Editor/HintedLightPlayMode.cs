using UnityEditor;
using UnityEditor.XR.Management;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
static class HintedLightPlayMode
{
    const string RestoreXR = "TRINL.HintedLight.RestoreXR";
    const string TestScenes = "Assets/Scenes/Light Experience Tests/";

    static HintedLightPlayMode() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            string path = SceneManager.GetActiveScene().path;
            if (path != TestScenes + "Archive/test Hinted Light Sequence Desktop.unity" &&
                !(path.StartsWith(TestScenes + "test Light Flow ") && !path.EndsWith(" Headset.unity")) &&
                path != TestScenes + "Archive/test Projected Spotlights.unity" &&
                path != TestScenes + "Archive/test Projected Spot Shadow.unity")
                return;

            var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            if (settings == null || !settings.InitManagerOnStart) return;
            SessionState.SetBool(RestoreXR, true);
            settings.InitManagerOnStart = false;
        }
        else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(RestoreXR, false))
        {
            var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            if (settings != null) settings.InitManagerOnStart = true;
            SessionState.EraseBool(RestoreXR);
        }
    }
}
