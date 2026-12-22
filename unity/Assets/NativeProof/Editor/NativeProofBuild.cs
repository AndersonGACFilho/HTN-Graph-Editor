namespace HtnGraph.NativeProof.Editor
{
    using System;
    using System.IO;
    using UnityEditor;
    using UnityEditor.Build.Reporting;
    using UnityEditor.SceneManagement;
    using UnityEngine;

    /// <summary>
    /// Builds the #146 player proof: a WebGL (IL2CPP + Emscripten) development player whose only
    /// script plans conformance fixture 01 through the native core and logs the result. Run with
    /// <c>-executeMethod HtnGraph.NativeProof.Editor.NativeProofBuild.BuildWebGL -nativeProofOutput &lt;folder&gt;</c>.
    /// </summary>
    public static class NativeProofBuild
    {
        /// <summary>The empty scene the proof player loads.</summary>
        public const string ScenePath = "Assets/NativeProof/NativeProof.unity";

        /// <summary>Scripting define that compiles the proof runner into the player.</summary>
        public const string Define = "HTN_NATIVE_PROOF";

        /// <summary>Builds the WebGL proof into the folder given by <c>-nativeProofOutput</c> and exits.</summary>
        public static void BuildWebGL()
        {
            var output = Argument("-nativeProofOutput");
            if (string.IsNullOrEmpty(output))
            {
                Debug.LogError("NativeProofBuild: pass -nativeProofOutput <folder>.");
                EditorApplication.Exit(2);
                return;
            }

            var previousTarget = EditorUserBuildSettings.activeBuildTarget;
            var previousGroup = BuildPipeline.GetBuildTargetGroup(previousTarget);
            var previousCompression = PlayerSettings.WebGL.compressionFormat;
            var code = 1;
            try
            {
                EnsureScene();
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = Path.GetFullPath(output),
                    target = BuildTarget.WebGL,
                    targetGroup = BuildTargetGroup.WebGL,
                    options = BuildOptions.Development,
                    extraScriptingDefines = new[] { Define },
                };
                var report = BuildPipeline.BuildPlayer(options);
                Debug.Log("NativeProofBuild: " + report.summary.result + ", " + report.summary.totalErrors
                    + " errors, " + report.summary.totalSize + " bytes, output " + options.locationPathName);
                code = report.summary.result == BuildResult.Succeeded ? 0 : 1;
            }
            catch (Exception exception)
            {
                Debug.LogError("NativeProofBuild: " + exception);
            }
            finally
            {
                PlayerSettings.WebGL.compressionFormat = previousCompression;
                if (EditorUserBuildSettings.activeBuildTarget != previousTarget)
                {
                    EditorUserBuildSettings.SwitchActiveBuildTarget(previousGroup, previousTarget);
                }
            }

            EditorApplication.Exit(code);
        }

        private static void EnsureScene()
        {
            if (File.Exists(ScenePath))
            {
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
