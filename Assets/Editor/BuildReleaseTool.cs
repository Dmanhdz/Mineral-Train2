using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildReleaseTool
{
    public static readonly string[] ProductionScenes =
    {
        "Assets/Scenes/Home.unity",
        "Assets/Scenes/LevelSelect.unity",
        "Assets/Scenes/Gameplay.unity"
    };

    [MenuItem("Tools/Mineral Train/Build WebGL (Build/WebGL)")]
    public static void BuildWebGL()
    {
        BuildTargetProject(
            BuildTarget.WebGL,
            "Build/WebGL",
            BuildOptions.None);
    }

    [MenuItem("Tools/Mineral Train/Build Windows 64-bit (Builds/Windows)")]
    public static void BuildWindows64()
    {
        BuildTargetProject(
            BuildTarget.StandaloneWindows64,
            "Builds/Windows/MineralTrain.exe",
            BuildOptions.None);
    }

    private static void BuildTargetProject(BuildTarget target, string locationPathName, BuildOptions options)
    {
        string fullTargetPath = Path.GetFullPath(locationPathName);
        string dir = target == BuildTarget.WebGL ? fullTargetPath : Path.GetDirectoryName(fullTargetPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        BuildPlayerOptions buildOptions = new BuildPlayerOptions
        {
            scenes = ProductionScenes,
            locationPathName = locationPathName,
            target = target,
            options = options
        };

        BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
        BuildSummary summary = report.summary;

        if (summary.result != BuildResult.Succeeded)
        {
            string msg = $"Build failed for {target}: {summary.result} (errors: {summary.totalErrors})";
            Debug.LogError(msg);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
            throw new InvalidOperationException(msg);
        }

        Debug.Log($"Build succeeded for {target} -> {fullTargetPath} ({summary.totalSize / (1024f * 1024f):0.0} MB in {summary.totalTime.TotalSeconds:0.0}s)");
    }
}

