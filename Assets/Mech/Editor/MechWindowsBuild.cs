using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Mech.EditorTools
{
    /// <summary>
    /// Makes the Windows build of the game, the one <c>Tools/test-online-windows.ps1</c> starts twice to try
    /// online rooms on one machine. Needs the Windows Build Support module of the editor.
    /// </summary>
    public static class MechWindowsBuild
    {
        /// <summary>Where the game lands when no <c>-windowsBuildPath</c> argument is given.</summary>
        public const string DefaultOutput = "Builds/Windows/AimlessMech.exe";

        const string OutputArgument = "-windowsBuildPath";

        [MenuItem("Mech/Build Windows Player")]
        public static void BuildFromMenu()
        {
            string output = Build(DefaultOutput);
            EditorUtility.RevealInFinder(output);
        }

        /// <summary>Entry point for <c>-batchmode -executeMethod</c>, with an optional <c>-windowsBuildPath</c>.</summary>
        public static void BuildFromCommandLine()
        {
            string output = DefaultOutput;
            string[] arguments = Environment.GetCommandLineArgs();
            for (int i = 0; i < arguments.Length - 1; i++)
                if (arguments[i] == OutputArgument) output = arguments[i + 1];

            Build(output);
        }

        /// <summary>Builds the Windows player and returns the full path of its .exe.</summary>
        public static string Build(string output)
        {
            foreach (string scene in MechWebBuild.Scenes)
                if (!File.Exists(scene)) throw new FileNotFoundException($"The scene {scene} is missing, build it first.");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new InvalidOperationException(
                    "This editor cannot make Windows builds. Add the Windows Build Support module in Unity Hub.");

            var options = new BuildPlayerOptions
            {
                scenes = MechWebBuild.Scenes,
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };

            BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;
            if (summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException(
                    $"The Windows build ended as {summary.result} with {summary.totalErrors} errors.");

            Debug.Log($"Windows build done: {summary.totalSize / (1024f * 1024f):0.0} MB in {summary.outputPath}");
            return Path.GetFullPath(output);
        }
    }
}
