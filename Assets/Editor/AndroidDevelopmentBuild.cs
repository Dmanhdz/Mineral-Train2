using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class AndroidDevelopmentBuild
{
    private const string OutputDirectory = "Build/Android";
    private const string OutputPath = OutputDirectory + "/MineralTrain2-dev.apk";
    private static readonly string[] Scenes =
    {
        "Assets/Scenes/Home.unity",
        "Assets/Scenes/LevelSelect.unity",
        "Assets/Scenes/Gameplay.unity"
    };

    [MenuItem("Tools/Mineral Train/Build/1. Android Development APK")]
    public static void BuildFromMenu()
    {
        BuildApk();
    }

    public static void BuildBatchMode()
    {
        try
        {
            BuildApk();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    private static void BuildApk()
    {
        if (BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None) == string.Empty)
            throw new BuildFailedException(
                "Android Build Support is not installed for this Unity Editor version.");

        Directory.CreateDirectory(OutputDirectory);
        PlayerSettings.companyName = "NMBGW";
        PlayerSettings.productName = "Mineral Train2";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.nmbgw.mineraltrain2");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.androidBuildType = AndroidBuildType.Debug;

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = Scenes,
            locationPathName = OutputPath,
            target = BuildTarget.Android,
            options = BuildOptions.Development | BuildOptions.AllowDebugging
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException(
                $"Android build failed: {report.summary.result}, " +
                $"errors={report.summary.totalErrors}, warnings={report.summary.totalWarnings}");

        string fullPath = Path.GetFullPath(OutputPath);
        Debug.Log($"Android Development APK built: {fullPath} ({report.summary.totalSize} bytes)");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
