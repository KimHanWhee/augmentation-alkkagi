using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Alkkagi.Editor
{
    /// <summary>Scene plumbing shared by the scene builders.</summary>
    internal static class SceneBuildUtil
    {
        public const string MainMenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        public const string MatchScenePath = "Assets/_Project/Scenes/Match.unity";
        public const string SandboxScenePath = "Assets/_Project/Scenes/Sandbox.unity";

        private static readonly Color CameraBackground = new Color(0.12f, 0.12f, 0.14f);

        /// <summary>Opens the scene, creating it with an orthographic camera and a global 2D light if missing.</summary>
        public static Scene OpenOrCreate(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                return EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = CameraBackground;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            EditorApplication.ExecuteMenuItem("GameObject/Light/Global Light 2D");
            Selection.activeGameObject = null;
            EditorSceneManager.SaveScene(scene, path);
            return scene;
        }

        public static void RemoveRoots(Scene scene, string[] names)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(names, root.name) >= 0) Object.DestroyImmediate(root);
            }
        }

        public static void Save(Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EnsureBuildOrder();
        }

        /// <summary>Main menu is the entry point; Sandbox stays in the build for feel tuning.</summary>
        private static void EnsureBuildOrder()
        {
            var list = new List<EditorBuildSettingsScene>();
            foreach (var path in new[] { MainMenuScenePath, MatchScenePath, SandboxScenePath })
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) list.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
