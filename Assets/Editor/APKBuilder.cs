using UnityEditor;
using UnityEngine;
using System.Linq;

public class APKBuilder
{
    [MenuItem("Build/Android APK (Oto)")]
    public static void BuildAPK()
    {
        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        string buildPath = "Builds/MyGame.apk";
        
        System.IO.Directory.CreateDirectory("Builds");

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = buildPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(options);
        
        if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            Debug.Log($"[APK_BUILD_SUCCESS] APK successfully built at: {buildPath}");
        }
        else
        {
            Debug.LogError($"[APK_BUILD_FAILED] APK build failed! Result: {report.summary.result}");
            foreach (var step in report.steps)
            {
                foreach (var msg in step.messages)
                {
                    if (msg.type == LogType.Error || msg.type == LogType.Exception)
                    {
                        Debug.LogError(msg.content);
                    }
                }
            }
        }
    }
}
