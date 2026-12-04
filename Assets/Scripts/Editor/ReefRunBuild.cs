using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Headless Windows build:
///   Unity.exe -batchmode -quit -projectPath . -buildTarget Win64 -executeMethod ReefRunBuild.BuildWindows [-reefrun-out &lt;dir&gt;]
/// Builds every enabled scene to Builds/ReefRun_&lt;date&gt;/Reef Run.exe and exits non-zero on failure.
/// </summary>
public static class ReefRunBuild
{
    [MenuItem("Reef Run/Build Windows")]
    public static void BuildWindows()
    {
        string outDir = ArgValue("-reefrun-out")
                        ?? Path.Combine("Builds", "ReefRun_" + DateTime.Now.ToString("yyyy-MM-dd"));
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(outDir, PlayerSettings.productName + ".exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });

        var s = report.summary;
        Debug.Log($"[ReefRunBuild] {s.result} in {s.totalTime} -> {s.outputPath} ({s.totalSize / (1024 * 1024)} MB, " +
                  $"{s.totalErrors} errors, {s.totalWarnings} warnings)");
        if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    static string ArgValue(string name)
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
