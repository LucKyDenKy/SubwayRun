#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class DisplaySmokeTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Launch()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-verifyDisplay") >= 0)
            new GameObject("Display verification").AddComponent<DisplaySmokeTest>();
    }

    IEnumerator Start()
    {
        Application.runInBackground = true;
        yield return new WaitForSecondsRealtime(1);
        var pipeline = GraphicsSettings.currentRenderPipeline;
        Debug.Log($"Display test: {pipeline}, {SystemInfo.graphicsDeviceName}");
        bool ok = pipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset
                  && Camera.main != null;
        foreach (var mode in new[] { FullScreenMode.Windowed, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed })
        {
            bool window = mode == FullScreenMode.Windowed;
            Screen.SetResolution(window ? 1280 : Display.main.systemWidth,
                                 window ? 720 : Display.main.systemHeight, mode);
            yield return new WaitForSecondsRealtime(1);
            Debug.Log($"Display test: {Screen.fullScreenMode} {Screen.width}x{Screen.height}");
            ok &= Screen.fullScreenMode == mode && Screen.width > 0 && Screen.height > 0;
        }
        Application.Quit(ok ? 0 : 1);
    }
}
#endif
