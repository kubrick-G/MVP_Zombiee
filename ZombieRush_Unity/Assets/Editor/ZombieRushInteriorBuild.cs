using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

[InitializeOnLoad]
internal static class ZombieRushInteriorBuild
{
    private static readonly string ProjectPath = Directory.GetParent(Application.dataPath).FullName;
    private static readonly string RequestPath = Path.Combine(ProjectPath, "SmokeCompile", "BUILD_INTERIOR_REQUEST.txt");
    private static readonly string ResultPath = Path.Combine(ProjectPath, "SmokeCompile", "BUILD_INTERIOR_RESULT.txt");

    static ZombieRushInteriorBuild()
    {
        EditorApplication.delayCall += BuildIfRequested;
    }

    private static void BuildIfRequested()
    {
        if (!File.Exists(RequestPath)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.delayCall += BuildIfRequested;
            return;
        }

        File.Move(RequestPath, RequestPath + "." + DateTime.UtcNow.Ticks + ".started");
        string output = Path.Combine(ProjectPath, "BuildOutput_SolidPillars", "ZombieRush_Unity.exe");
        try
        {
            WorkplaceToolsMaterialSetup.ConvertMaterials();
            var scenes = Array.FindAll(EditorBuildSettings.scenes, scene => scene.enabled);
            string[] scenePaths = Array.ConvertAll(scenes, scene => scene.path);
            if (scenePaths.Length == 0) throw new InvalidOperationException("No enabled build scenes");
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenePaths,
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            string result = $"{report.summary.result}; errors={report.summary.totalErrors}; warnings={report.summary.totalWarnings}; output={output}";
            File.WriteAllText(ResultPath, result);
            Debug.Log("Zombie Rush garage tools build: " + result);
        }
        catch (Exception error)
        {
            File.WriteAllText(ResultPath, error.ToString());
            Debug.LogError("Zombie Rush garage tools build failed: " + error);
        }
    }
}
