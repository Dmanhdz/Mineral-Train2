using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class WebGLBuildScript
{
    public static void ConfigureWebGLSettings()
    {
        PlayerSettings.runInBackground = true;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.template = "PROJECT:MineralTrain";
        PlayerSettings.defaultWebScreenWidth = 1080;
        PlayerSettings.defaultWebScreenHeight = 1920;
        AssetDatabase.SaveAssets();
        Debug.Log("[WebGLBuildScript] Configured WebGL template=PROJECT:MineralTrain, decompressionFallback=true, runInBackground=true.");
    }

    public static void ConfigureWebGLSettingsFromBatchmode()
    {
        ConfigureWebGLSettings();
    }

    [MenuItem("MineralTrain/Configure & Build WebGL App")]
    public static void BuildWebGL()
    {
        ConfigureWebGLSettings();

        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
        {
            Debug.LogWarning("[WebGLBuildScript] WebGL Build Support module is not installed in Unity Hub yet. Settings were configured cleanly; install WebGL Build Support to compile Build/WebGL.");
            return;
        }

        var enabledScenes = new List<string>();
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled && !scene.path.Contains("ModularPreview"))
                enabledScenes.Add(scene.path);
        }

        var options = new BuildPlayerOptions
        {
            scenes = enabledScenes.ToArray(),
            locationPathName = "Build/WebGL",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
            Debug.Log($"[WebGLBuildScript] WebGL build succeeded at Build/WebGL ({report.summary.totalSize} bytes).");
        else
            Debug.LogError($"[WebGLBuildScript] WebGL build finished with status: {report.summary.result}");
    }
}

