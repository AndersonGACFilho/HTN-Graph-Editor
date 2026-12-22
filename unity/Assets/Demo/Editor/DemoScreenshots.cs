namespace HtnGraph.Demo.Editor
{
    using System.IO;
    using System.Linq;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;

    /// <summary>Renders review screenshots of the demo scenes: -executeMethod HtnGraph.Demo.Editor.DemoScreenshots.CaptureAll (needs graphics).</summary>
    public static class DemoScreenshots
    {
        private const string Output = "../docs/images/demo";

        /// <summary>Renders the level overview, the patrol scene and a robot posed with each clip.</summary>
        [MenuItem("HTN Demo/Capture Screenshots")]
        public static void CaptureAll()
        {
            Directory.CreateDirectory(Output);
            var asyncShaders = EditorSettings.asyncShaderCompilation;
            EditorSettings.asyncShaderCompilation = false;
            EditorSceneManager.OpenScene("Assets/Demo/Scenes/DemoLevel.unity");
            Capture("warm-up.png", new Vector3(-30f, 38f, -30f), new Vector3(2f, 0f, 14f));
            File.Delete(Path.Combine(Output, "warm-up.png"));
            Capture("demo-level-overview.png", new Vector3(-30f, 38f, -30f), new Vector3(2f, 0f, 14f));
            Capture("demo-level-platforms.png", new Vector3(-9f, 7f, 18f), new Vector3(0f, 0f, 30f));
            EditorSceneManager.OpenScene("Assets/Demo/Scenes/DemoPatrol.unity");
            var robot = GameObject.Find("Robot 01");
            var clips = new[] { "Idle", "Walk", "Jump" }.Select(name => AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Demo/Animation/" + name + ".anim")).ToArray();
            var model = robot.GetComponentInChildren<Animator>().gameObject;
            for (var i = 0; i < clips.Length; i++)
            {
                var copy = Object.Instantiate(robot, robot.transform.position + new Vector3((i - 1) * 1.6f, 0f, 6f), Quaternion.identity);
                clips[i].SampleAnimation(copy.GetComponentInChildren<Animator>().gameObject, clips[i].length * 0.4f);
            }

            _ = model;
            Capture("demo-robot-clips.png", robot.transform.position + new Vector3(0f, 1.6f, 9.5f), robot.transform.position + new Vector3(0f, 0.6f, 6f));
            Capture("demo-patrol.png", new Vector3(0f, 22f, -34f), new Vector3(0f, 0f, -10f));
            EditorSettings.asyncShaderCompilation = asyncShaders;
            Debug.Log("[HTN Demo] Screenshots written to " + Path.GetFullPath(Output));
        }

        private static void Capture(string file, Vector3 from, Vector3 lookAt)
        {
            var go = new GameObject("Screenshot Camera");
            var camera = go.AddComponent<Camera>();
            camera.transform.position = from;
            camera.transform.LookAt(lookAt);
            camera.fieldOfView = 50f;
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = 250f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.62f, 0.8f, 0.95f);
            var target = new RenderTexture(1600, 900, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(Output, file), image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(go);
        }
    }
}
