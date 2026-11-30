using Alkkagi.Bootstrap;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Config;
using Alkkagi.Gameplay.Feel;
using Alkkagi.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Alkkagi.Editor
{
    /// <summary>
    /// Rebuilds the Sandbox and Match scenes from code, so scene YAML never has to be edited by hand.
    /// Safe to run repeatedly: previously generated root objects are replaced.
    /// </summary>
    public static class GameSceneBuilder
    {
        private const string PhysicsConfigPath = "Assets/_Project/Data/Config/PhysicsConfig.asset";
        private const string GameConfigPath = "Assets/_Project/Data/Config/GameConfig.asset";
        private const string MaterialsFolder = "Assets/_Project/Data/Materials";
        private const string LineMaterialPath = MaterialsFolder + "/Line.mat";
        private const string LineShaderName = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

        private static readonly string[] GeneratedRoots =
            { "Board", "ShootController", "SandboxDebug", "Feedback", "Match", "Canvas", "EventSystem" };

        private const int SurfaceSortingOrder = -10;
        private const int LineSortingOrder = 10;
        private const float PullLineWidth = 0.04f;
        private const float AimLineWidth = 0.08f;

        private const float HudFontSize = 44f;
        private const float BannerFontSize = 64f;
        private const float ButtonFontSize = 40f;
        private static readonly Vector2 BannerSize = new Vector2(1000f, 460f);
        private static readonly Vector2 BannerButtonSize = new Vector2(360f, 96f);
        private static readonly Vector2 ExitButtonSize = new Vector2(200f, 80f);
        private static readonly Color TurnOutline = new Color(1f, 1f, 1f, 0.8f);
        private const float TurnOutlineWidth = 0.2f;

        [MenuItem("Alkkagi/Build Sandbox Scene")]
        public static void BuildSandbox() => Build(SceneBuildUtil.SandboxScenePath, isMatch: false);

        [MenuItem("Alkkagi/Build Match Scene")]
        public static void BuildMatch() => Build(SceneBuildUtil.MatchScenePath, isMatch: true);

        private static void Build(string scenePath, bool isMatch)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = SceneBuildUtil.OpenOrCreate(scenePath);

            // Load after opening: opening a scene unloads unreferenced assets, which would leave these references dead.
            var physicsConfig = AssetDatabase.LoadAssetAtPath<PhysicsConfig>(PhysicsConfigPath);
            var gameConfig = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (physicsConfig == null || gameConfig == null)
            {
                Debug.LogError($"[SceneBuilder] Missing config assets at {PhysicsConfigPath} / {GameConfigPath}");
                return;
            }

            SceneBuildUtil.RemoveRoots(scene, GeneratedRoots);

            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogError($"[SceneBuilder] {scenePath} has no Main Camera.");
                return;
            }
            camera.orthographic = true;
            camera.orthographicSize = gameConfig.BoardHalfSize + gameConfig.CameraPadding;

            var board = CreateBoard(gameConfig, physicsConfig, spawnSandboxOnStart: !isMatch);
            var shooter = CreateShootController(camera, board, physicsConfig, GetOrCreateLineMaterial());
            CreateFeedback(camera, gameConfig);

            if (isMatch) CreateMatch(board, shooter, gameConfig, physicsConfig);
            else CreateDebug(board);

            SceneBuildUtil.Save(scene);
            Debug.Log($"[SceneBuilder] Built {scenePath}.");
        }

        private static Board CreateBoard(GameConfig gameConfig, PhysicsConfig physicsConfig, bool spawnSandboxOnStart)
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
            so.FindProperty("_spawnSandboxOnStart").boolValue = spawnSandboxOnStart;
            so.ApplyModifiedPropertiesWithoutUndo();
            return board;
        }

        private static ShootController CreateShootController(Camera camera, Board board, PhysicsConfig physicsConfig, Material lineMaterial)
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
            return controller;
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

        private static void CreateMatch(Board board, ShootController shooter, GameConfig gameConfig, PhysicsConfig physicsConfig)
        {
            var go = new GameObject("Match");
            var match = go.AddComponent<MatchController>();
            var matchSo = new SerializedObject(match);
            matchSo.FindProperty("_board").objectReferenceValue = board;
            matchSo.FindProperty("_shooter").objectReferenceValue = shooter;
            matchSo.ApplyModifiedPropertiesWithoutUndo();

            var bot = go.AddComponent<BotPlayer>();
            var botSo = new SerializedObject(bot);
            botSo.FindProperty("_match").objectReferenceValue = match;
            botSo.FindProperty("_board").objectReferenceValue = board;
            botSo.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            botSo.FindProperty("_physicsConfig").objectReferenceValue = physicsConfig;
            botSo.ApplyModifiedPropertiesWithoutUndo();

            var bootstrap = go.AddComponent<MatchBootstrap>();
            var bootSo = new SerializedObject(bootstrap);
            bootSo.FindProperty("_match").objectReferenceValue = match;
            bootSo.FindProperty("_bot").objectReferenceValue = bot;
            bootSo.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            bootSo.FindProperty("_physicsConfig").objectReferenceValue = physicsConfig;
            bootSo.FindProperty("_augmentLibrary").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Alkkagi.Gameplay.Augments.AugmentLibrary>(AugmentAssetBuilder.LibraryPath);
            bootSo.ApplyModifiedPropertiesWithoutUndo();

            CreateHud(match, gameConfig);
        }

        private static void CreateHud(MatchController match, GameConfig gameConfig)
        {
            var canvas = UiFactory.CreateCanvas();
            UiFactory.CreateEventSystem();
            var root = canvas.transform;

            var score = UiFactory.CreateText(root, "Score", string.Empty, HudFontSize, TextAlignmentOptions.Top, new Vector2(1400f, 80f), bold: true);
            UiFactory.Anchor(score.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(1400f, 80f));

            var turn = UiFactory.CreateText(root, "Turn", string.Empty, HudFontSize, TextAlignmentOptions.Bottom, new Vector2(900f, 80f), bold: true);
            UiFactory.Anchor(turn.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(900f, 80f));
            // Outline keeps the dark P2 color readable on the dark background.
            turn.outlineColor = TurnOutline;
            turn.outlineWidth = TurnOutlineWidth;

            var exit = UiFactory.CreateButton(root, "ExitButton", "나가기", ExitButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)exit.transform, new Vector2(0f, 1f), new Vector2(24f, -24f), ExitButtonSize);

            var banner = UiFactory.CreateImage(root, "Banner", UiFactory.DimColor);
            UiFactory.Anchor(banner.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, BannerSize);

            var message = UiFactory.CreateText(banner.transform, "Message", string.Empty, BannerFontSize, TextAlignmentOptions.Center, new Vector2(940f, 240f), bold: true);
            UiFactory.Anchor(message.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(940f, 240f));

            var next = UiFactory.CreateButton(banner.transform, "NextButton", string.Empty, BannerButtonSize, ButtonFontSize, out var nextLabel);
            UiFactory.Anchor((RectTransform)next.transform, new Vector2(0.5f, 0.5f), new Vector2(-200f, -130f), BannerButtonSize);

            var menu = UiFactory.CreateButton(banner.transform, "MenuButton", "메인으로", BannerButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)menu.transform, new Vector2(0.5f, 0.5f), new Vector2(200f, -130f), BannerButtonSize);

            var hud = canvas.gameObject.AddComponent<MatchHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("_match").objectReferenceValue = match;
            so.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            so.FindProperty("_scoreText").objectReferenceValue = score;
            so.FindProperty("_turnText").objectReferenceValue = turn;
            so.FindProperty("_banner").objectReferenceValue = banner.gameObject;
            so.FindProperty("_bannerText").objectReferenceValue = message;
            so.FindProperty("_bannerButton").objectReferenceValue = next;
            so.FindProperty("_bannerButtonText").objectReferenceValue = nextLabel;
            so.FindProperty("_menuButton").objectReferenceValue = menu;
            so.FindProperty("_exitButton").objectReferenceValue = exit;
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
