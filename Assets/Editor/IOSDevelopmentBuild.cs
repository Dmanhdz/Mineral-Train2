using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class IOSDevelopmentBuild
{
    private const string OutputPath = "Build/iOS/MineralTrain2";
    private static readonly string[] Scenes =
    {
        "Assets/Scenes/LevelSelect.unity",
        "Assets/Scenes/Gameplay.unity"
    };

    [MenuItem("Tools/Mineral Train/Build/2. iOS Xcode Development Project")]
    public static void BuildFromMenu()
    {
        BuildXcodeProject();
    }

    public static void BuildBatchMode()
    {
        try
        {
            BuildXcodeProject();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    private static void BuildXcodeProject()
    {
        if (BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.iOS, BuildOptions.None) == string.Empty)
            throw new BuildFailedException(
                "iOS Build Support is not installed for this Unity Editor version.");

        Directory.CreateDirectory(OutputPath);
        PlayerSettings.companyName = "NMBGW";
        PlayerSettings.productName = "Mineral Train2";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.nmbgw.mineraltrain2");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = Scenes,
            locationPathName = OutputPath,
            target = BuildTarget.iOS,
            options = BuildOptions.Development | BuildOptions.AllowDebugging
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException(
                $"iOS Xcode export failed: {report.summary.result}, " +
                $"errors={report.summary.totalErrors}, warnings={report.summary.totalWarnings}");

        string fullPath = Path.GetFullPath(OutputPath);
        Debug.Log($"iOS Xcode Development project exported: {fullPath}");
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
