using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEditor.Build.Reporting;

public static class WindowsBuild
{
    [MenuItem("Build/Windows x64")]
    public static void Run()
    {
        PlayerSettings.bundleVersion = "1.0.0";
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.enableFrameTimingStats = true;
        PlayerSettings.defaultScreenWidth = 1920;
        PlayerSettings.defaultScreenHeight = 1080;
        var mark=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/TransitMark.png");
        if(!mark)throw new System.Exception("Missing application icon");
        foreach(var target in new[]{NamedBuildTarget.Unknown,NamedBuildTarget.Standalone}){
            var sizes=PlayerSettings.GetIconSizes(target,IconKind.Application);
            if(sizes.Length==0)continue;
            var icons=new Texture2D[sizes.Length];
            for(int i=0;i<icons.Length;i++)icons[i]=mark;
            PlayerSettings.SetIcons(target,icons,IconKind.Application);
        }
        AssetDatabase.SaveAssets();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { "Assets/Scenes/SampleScene.unity" },
            locationPathName = "Builds/Windows/SubwayRun.exe",
            target = BuildTarget.StandaloneWindows64
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new System.Exception(report.summary.result.ToString());
    }
}
