namespace HtnGraph.NativeProof.Editor
{
    using System;
    using System.IO;
    using UnityEditor;
    using UnityEditor.Build;
    using UnityEditor.Build.Reporting;
    using UnityEditor.SceneManagement;
    using UnityEngine;

    /// <summary>
    /// Builds the native player proofs of #146 and #152: development players whose only script plans
    /// conformance fixture 01 through the native core and logs the result. Run with
    /// <c>-executeMethod HtnGraph.NativeProof.Editor.NativeProofBuild.BuildWebGL -nativeProofOutput &lt;folder&gt;</c>,
    /// <c>-executeMethod HtnGraph.NativeProof.Editor.NativeProofBuild.BuildAndroid -nativeProofOutput &lt;file.apk&gt;</c>
    /// or <c>-executeMethod HtnGraph.NativeProof.Editor.NativeProofBuild.BuildLinux -nativeProofOutput &lt;file.x86_64&gt;</c>.
    /// Every player setting a build changes is restored afterwards, as is the active build target.
    /// </summary>
    public static class NativeProofBuild
    {
        /// <summary>The empty scene the proof player loads.</summary>
        public const string ScenePath = "Assets/NativeProof/NativeProof.unity";

        /// <summary>Scripting define that compiles the proof runner into the player.</summary>
        public const string Define = "HTN_NATIVE_PROOF";

        /// <summary>Application identifier of the Android proof APK (the project sets none for Android).</summary>
        public const string AndroidIdentifier = "com.andersongacfilho.htngraph.nativeproof";

        /// <summary>Builds the WebGL proof into the folder given by <c>-nativeProofOutput</c> and exits.</summary>
        public static void BuildWebGL()
        {
            var previousCompression = PlayerSettings.WebGL.compressionFormat;
            Build(
                BuildTarget.WebGL,
                BuildTargetGroup.WebGL,
                () => PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled,
                () => PlayerSettings.WebGL.compressionFormat = previousCompression);
        }

        /// <summary>
        /// Builds the Android proof (IL2CPP, ARM64 only, APK) into the file given by
        /// <c>-nativeProofOutput</c> and exits.
        /// </summary>
        public static void BuildAndroid()
        {
            var android = NamedBuildTarget.Android;
            var previousBackend = PlayerSettings.GetScriptingBackend(android);
            var previousArchitectures = PlayerSettings.Android.targetArchitectures;
            var previousIdentifier = PlayerSettings.GetApplicationIdentifier(android);
            var previousAppBundle = EditorUserBuildSettings.buildAppBundle;
            Build(
                BuildTarget.Android,
                BuildTargetGroup.Android,
                () =>
                {
                    PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
                    PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                    PlayerSettings.SetApplicationIdentifier(android, AndroidIdentifier);
                    EditorUserBuildSettings.buildAppBundle = false;
                },
                () =>
                {
                    PlayerSettings.SetScriptingBackend(android, previousBackend);
                    PlayerSettings.Android.targetArchitectures = previousArchitectures;
                    PlayerSettings.SetApplicationIdentifier(android, previousIdentifier);
                    EditorUserBuildSettings.buildAppBundle = previousAppBundle;
                });
        }

        /// <summary>
        /// Builds the Linux x86_64 proof (Mono) into the executable given by <c>-nativeProofOutput</c>
        /// and exits.
        /// </summary>
        public static void BuildLinux()
        {
            var standalone = NamedBuildTarget.Standalone;
            var previousBackend = PlayerSettings.GetScriptingBackend(standalone);
            Build(
                BuildTarget.StandaloneLinux64,
                BuildTargetGroup.Standalone,
                () => PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.Mono2x),
                () => PlayerSettings.SetScriptingBackend(standalone, previousBackend));
        }

        private static void Build(BuildTarget target, BuildTargetGroup group, Action apply, Action restore)
        {
            var output = Argument("-nativeProofOutput");
            if (string.IsNullOrEmpty(output))
            {
                Debug.LogError("NativeProofBuild: pass -nativeProofOutput <path>.");
                EditorApplication.Exit(2);
                return;
            }

            var previousTarget = EditorUserBuildSettings.activeBuildTarget;
            var previousGroup = BuildPipeline.GetBuildTargetGroup(previousTarget);
            var code = 1;
            try
            {
                EnsureScene();
                apply();
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = Path.GetFullPath(output),
                    target = target,
                    targetGroup = group,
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
                restore();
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
