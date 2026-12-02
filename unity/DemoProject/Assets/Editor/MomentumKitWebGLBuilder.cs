using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MomentumKit.Demo
{
    /// <summary>Command-line WebGL build, called by .github/workflows/build-unity-webgl.yml.</summary>
    public static class EditorWebGLBuilder
    {
        const string DefaultScene = "Assets/Scenes/Bare2D.unity";
        const string DefaultOutput = "webgl-build";

        public static void Build()
        {
            string output = ReadArgument("-buildOutput") ?? DefaultOutput;
            output = Path.GetFullPath(output);
            Directory.CreateDirectory(output);

            // The browser build ships one scene even though Build Settings lists all six.
            List<string> scenes = File.Exists(DefaultScene)
                ? new List<string> { DefaultScene }
                : EditorBuildSettings.scenes
                    .Where(scene => scene.enabled && File.Exists(scene.path))
                    .Select(scene => scene.path)
                    .ToList();

            if (scenes.Count == 0)
            {
                Debug.LogError($"No scene to build. Expected {DefaultScene} or a scene enabled in Build Settings.");
                EditorApplication.Exit(1);
                return;
            }

            // GitHub Pages serves plain static files, so no compression and no threads.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.threadsSupport = false;
            PlayerSettings.WebGL.memorySize = 128;
            PlayerSettings.productName = "Momentum Kit";
            PlayerSettings.companyName = "SleepyE5";

            PlayerSettings.WebGL.template = "PROJECT:MomentumKit";

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = output,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            Debug.Log($"Build {summary.result}: {summary.totalSize} bytes, {summary.totalTime.TotalSeconds:F1}s -> {output}");

            if (summary.result != BuildResult.Succeeded)
            {
                // BuildStep has no error flag, so read the messages.
                Debug.LogError($"Build failed: {summary.totalErrors} error(s), {summary.totalWarnings} warning(s).");
                foreach (BuildStep step in report.steps)
                {
                    foreach (BuildStepMessage message in step.messages)
                    {
                        if (message.type == LogType.Error || message.type == LogType.Exception)
                        {
                            Debug.LogError($"[{step.name}] {message.content}");
                        }
                    }
                }

                EditorApplication.Exit(1);
            }
        }

        static string ReadArgument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
