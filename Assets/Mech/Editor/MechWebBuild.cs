using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Mech.EditorTools
{
    /// <summary>
    /// Makes the Web build of the game, the one that gets uploaded to Unity Play.
    /// </summary>
    public static class MechWebBuild
    {
        /// <summary>Where the build lands when no <c>-webBuildPath</c> argument is given.</summary>
        public const string DefaultOutput = "Builds/Web";

        const string OutputArgument = "-webBuildPath";

        /// <summary>The scenes of the game itself, main menu first. The template's tutorial scene stays out.</summary>
        public static readonly string[] Scenes =
        {
            "Assets/Scenes/MechMenu.unity",
            "Assets/Scenes/MechLobby.unity",
            "Assets/Scenes/MechPrototype.unity",
            "Assets/Scenes/MechDesert.unity",
            "Assets/Scenes/MechRift.unity",
            "Assets/Scenes/MechColosseum.unity",
            "Assets/Scenes/MechBasin.unity",
        };

        [MenuItem("Mech/Build Web Player")]
        public static void BuildFromMenu()
        {
            string output = Build(DefaultOutput);
            EditorUtility.RevealInFinder(output);
        }

        /// <summary>Entry point for <c>-batchmode -executeMethod</c>, with an optional <c>-webBuildPath</c>.</summary>
        public static void BuildFromCommandLine()
        {
            string output = DefaultOutput;
            string[] arguments = Environment.GetCommandLineArgs();
            for (int i = 0; i < arguments.Length - 1; i++)
                if (arguments[i] == OutputArgument) output = arguments[i + 1];

            Build(output);
        }

        /// <summary>Builds the Web player into a folder and returns the folder's full path.</summary>
        public static string Build(string output)
        {
            foreach (string scene in Scenes)
                if (!File.Exists(scene)) throw new FileNotFoundException($"The scene {scene} is missing, build it first.");

            // Hosts such as Unity Play do not promise the Content-Encoding header a compressed build needs, so the
            // loader carries its own decompressor. Gzip is the format it unpacks fastest.
            WebGLCompressionFormat oldFormat = PlayerSettings.WebGL.compressionFormat;
            bool oldFallback = PlayerSettings.WebGL.decompressionFallback;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;

            // Unity adds to the folder without clearing it, so an earlier build would end up in the zip next to
            // this one. Unity Play rejects such a zip as an invalid build, and it doubles the size.
            if (Directory.Exists(output)) Directory.Delete(output, true);

            try
            {
                var options = new BuildPlayerOptions
                {
                    scenes = Scenes,
                    locationPathName = output,
                    target = BuildTarget.WebGL,
                    targetGroup = BuildTargetGroup.WebGL,
                    options = BuildOptions.None,
                };

                BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;
                if (summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException($"The Web build ended as {summary.result} with {summary.totalErrors} errors.");

                Debug.Log($"Web build done: {summary.totalSize / (1024f * 1024f):0.0} MB in {summary.outputPath}");
                return Path.GetFullPath(output);
            }
            finally
            {
                PlayerSettings.WebGL.compressionFormat = oldFormat;
                PlayerSettings.WebGL.decompressionFallback = oldFallback;
            }
        }
    }
}
