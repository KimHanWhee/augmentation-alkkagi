using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Config;
using Alkkagi.Gameplay.Feel;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Alkkagi.Editor
{
    /// <summary>
    /// Rebuilds the M1 sandbox scene from code, so scene YAML never has to be edited by hand.
    /// Safe to run repeatedly: previously generated objects are replaced.
    /// </summary>
    public static class SandboxSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Sandbox.unity";
        private const string PhysicsConfigPath = "Assets/_Project/Data/Config/PhysicsConfig.asset";
        private const string GameConfigPath = "Assets/_Project/Data/Config/GameConfig.asset";
        private const string MaterialsFolder = "Assets/_Project/Data/Materials";
        private const string LineMaterialPath = MaterialsFolder + "/Line.mat";
        private const string LineShaderName = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

        private static readonly string[] GeneratedRoots = { "Board", "ShootController", "SandboxDebug", "Feedback" };

        private const int SurfaceSortingOrder = -10;
        private const int LineSortingOrder = 10;
        private const float PullLineWidth = 0.04f;
        private const float AimLineWidth = 0.08f;

        [MenuItem("Alkkagi/Build Sandbox Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Load after OpenScene: opening a scene unloads unreferenced assets, which would leave these references dead.
            var physicsConfig = AssetDatabase.LoadAssetAtPath<PhysicsConfig>(PhysicsConfigPath);
            var gameConfig = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (physicsConfig == null || gameConfig == null)
            {
                Debug.LogError($"[SandboxSceneBuilder] Missing config assets at {PhysicsConfigPath} / {GameConfigPath}");
                return;
            }
            foreach (var root in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(GeneratedRoots, root.name) >= 0) Object.DestroyImmediate(root);
            }

            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogError("[SandboxSceneBuilder] Sandbox scene has no Main Camera.");
                return;
            }
            camera.orthographic = true;
            camera.orthographicSize = gameConfig.BoardHalfSize + gameConfig.CameraPadding;

            var lineMaterial = GetOrCreateLineMaterial();

            var board = CreateBoard(gameConfig, physicsConfig);
            CreateShootController(camera, board, physicsConfig, lineMaterial);
            CreateDebug(board);
            CreateFeedback(camera, gameConfig);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SandboxSceneBuilder] Sandbox scene built.");
        }

        private static Board CreateBoard(GameConfig gameConfig, PhysicsConfig physicsConfig)
        {
            var boardGo = new GameObject("Board");
            var surfaceGo = new GameObject("Surface");
            surfaceGo.transform.SetParent(boardGo.transform, false);
            var surface = surfaceGo.AddComponent<SpriteRenderer>();
            surface.sortingOrder = SurfaceSortingOrder;

            var board = boardGo.AddComponent<Board>();
            var so = new SerializedObject(board);
            so.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            so.FindProperty("_physicsConfig").objectReferenceValue = physicsConfig;
            so.FindProperty("_surface").objectReferenceValue = surface;
            so.ApplyModifiedPropertiesWithoutUndo();
            return board;
        }

        private static void CreateShootController(Camera camera, Board board, PhysicsConfig physicsConfig, Material lineMaterial)
        {
            var go = new GameObject("ShootController");
            var pullLine = CreateLine(go.transform, "PullLine", lineMaterial, PullLineWidth);
            var aimLine = CreateLine(go.transform, "AimLine", lineMaterial, AimLineWidth);

            var controller = go.AddComponent<ShootController>();
            var so = new SerializedObject(controller);
            so.FindProperty("_camera").objectReferenceValue = camera;
            so.FindProperty("_board").objectReferenceValue = board;
            so.FindProperty("_physicsConfig").objectReferenceValue = physicsConfig;
            so.FindProperty("_pullLine").objectReferenceValue = pullLine;
            so.FindProperty("_aimLine").objectReferenceValue = aimLine;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static LineRenderer CreateLine(Transform parent, string name, Material material, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 4;
            line.sortingOrder = LineSortingOrder;
            line.enabled = false;
            return line;
        }

        private static void CreateDebug(Board board)
        {
            var go = new GameObject("SandboxDebug");
            var debug = go.AddComponent<SandboxDebug>();
            var so = new SerializedObject(debug);
            so.FindProperty("_board").objectReferenceValue = board;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateFeedback(Camera camera, GameConfig gameConfig)
        {
            if (!camera.TryGetComponent(out CameraShake shake)) shake = camera.gameObject.AddComponent<CameraShake>();

            var go = new GameObject("Feedback");
            var hitStop = go.AddComponent<HitStop>();
            var sound = go.AddComponent<ImpactSound>();
            var feedback = go.AddComponent<ImpactFeedback>();

            var so = new SerializedObject(feedback);
            so.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            so.FindProperty("_cameraShake").objectReferenceValue = shake;
            so.FindProperty("_hitStop").objectReferenceValue = hitStop;
            so.FindProperty("_impactSound").objectReferenceValue = sound;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material GetOrCreateLineMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(LineMaterialPath);
            if (material != null) return material;

            if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder("Assets/_Project/Data", "Materials");
            material = new Material(Shader.Find(LineShaderName)) { name = "Line" };
            AssetDatabase.CreateAsset(material, LineMaterialPath);
            AssetDatabase.SaveAssets();
            return material;
        }
    }
}
