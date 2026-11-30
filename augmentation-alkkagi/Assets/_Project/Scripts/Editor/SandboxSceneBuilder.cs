using Alkkagi.Bootstrap;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Config;
using Alkkagi.Gameplay.Feel;
using Alkkagi.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Alkkagi.Editor
{
    /// <summary>
    /// Rebuilds the Sandbox and Match scenes from code, so scene YAML never has to be edited by hand.
    /// Safe to run repeatedly: previously generated root objects are replaced.
    /// </summary>
    public static class SandboxSceneBuilder
    {
        private const string SandboxScenePath = "Assets/_Project/Scenes/Sandbox.unity";
        private const string MatchScenePath = "Assets/_Project/Scenes/Match.unity";
        private const string PhysicsConfigPath = "Assets/_Project/Data/Config/PhysicsConfig.asset";
        private const string GameConfigPath = "Assets/_Project/Data/Config/GameConfig.asset";
        private const string MaterialsFolder = "Assets/_Project/Data/Materials";
        private const string LineMaterialPath = MaterialsFolder + "/Line.mat";
        private const string LineShaderName = "Universal Render Pipeline/2D/Sprite-Unlit-Default";
        private const string BuiltinFontName = "LegacyRuntime.ttf";

        private static readonly string[] GeneratedRoots =
            { "Board", "ShootController", "SandboxDebug", "Feedback", "Match", "Canvas", "EventSystem" };

        private const int SurfaceSortingOrder = -10;
        private const int LineSortingOrder = 10;
        private const float PullLineWidth = 0.04f;
        private const float AimLineWidth = 0.08f;
        private static readonly Color CameraBackground = new Color(0.12f, 0.12f, 0.14f);

        private static readonly Vector2 ReferenceResolution = new Vector2(1920, 1080);
        private const int HudFontSize = 40;
        private const int BannerFontSize = 56;
        private const int ButtonFontSize = 40;
        private static readonly Color BannerColor = new Color(0f, 0f, 0f, 0.75f);
        private static readonly Color ButtonColor = new Color(0.95f, 0.85f, 0.55f);
        private static readonly Color TextOutline = new Color(1f, 1f, 1f, 0.6f);

        [MenuItem("Alkkagi/Build Sandbox Scene")]
        public static void BuildSandbox() => Build(SandboxScenePath, isMatch: false);

        [MenuItem("Alkkagi/Build Match Scene")]
        public static void BuildMatch() => Build(MatchScenePath, isMatch: true);

        private static void Build(string scenePath, bool isMatch)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = OpenOrCreateScene(scenePath);

            // Load after opening: opening a scene unloads unreferenced assets, which would leave these references dead.
            var physicsConfig = AssetDatabase.LoadAssetAtPath<PhysicsConfig>(PhysicsConfigPath);
            var gameConfig = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (physicsConfig == null || gameConfig == null)
            {
                Debug.LogError($"[SceneBuilder] Missing config assets at {PhysicsConfigPath} / {GameConfigPath}");
                return;
            }

            foreach (var root in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(GeneratedRoots, root.name) >= 0) Object.DestroyImmediate(root);
            }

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

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EnsureInBuildSettings();
            Debug.Log($"[SceneBuilder] Built {scenePath}.");
        }

        private static Scene OpenOrCreateScene(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                return EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = CameraBackground;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            EditorApplication.ExecuteMenuItem("GameObject/Light/Global Light 2D");
            Selection.activeGameObject = null;
            EditorSceneManager.SaveScene(scene, path);
            return scene;
        }

        private static void EnsureInBuildSettings()
        {
            // Match is the real game entry; Sandbox stays available for feel tuning.
            var scenes = new[] { MatchScenePath, SandboxScenePath };
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            foreach (var path in scenes)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) list.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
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

            var bootstrap = go.AddComponent<MatchBootstrap>();
            var bootSo = new SerializedObject(bootstrap);
            bootSo.FindProperty("_match").objectReferenceValue = match;
            bootSo.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            bootSo.FindProperty("_physicsConfig").objectReferenceValue = physicsConfig;
            bootSo.ApplyModifiedPropertiesWithoutUndo();

            CreateHud(match, gameConfig);
        }

        private static void CreateHud(MatchController match, GameConfig gameConfig)
        {
            var font = Resources.GetBuiltinResource<Font>(BuiltinFontName);

            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Input System only project: the legacy StandaloneInputModule would throw every frame.
            var eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<InputSystemUIInputModule>();

            var scoreText = CreateText(canvasGo.transform, "Score", font, HudFontSize, TextAnchor.UpperCenter);
            Anchor(scoreText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(1200f, 60f));

            var turnText = CreateText(canvasGo.transform, "Turn", font, HudFontSize, TextAnchor.LowerCenter);
            Anchor(turnText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(800f, 60f));
            // Outline keeps the dark P2 color readable on the dark background.
            turnText.gameObject.AddComponent<Outline>().effectColor = TextOutline;

            var bannerGo = new GameObject("Banner", typeof(RectTransform));
            bannerGo.transform.SetParent(canvasGo.transform, false);
            bannerGo.AddComponent<Image>().color = BannerColor;
            Anchor((RectTransform)bannerGo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 420f));

            var bannerText = CreateText(bannerGo.transform, "Message", font, BannerFontSize, TextAnchor.MiddleCenter);
            Anchor(bannerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(860f, 220f));

            var buttonGo = new GameObject("Button", typeof(RectTransform));
            buttonGo.transform.SetParent(bannerGo.transform, false);
            var buttonImage = buttonGo.AddComponent<Image>();
            buttonImage.color = ButtonColor;
            var button = buttonGo.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            Anchor((RectTransform)buttonGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(360f, 90f));

            var buttonText = CreateText(buttonGo.transform, "Label", font, ButtonFontSize, TextAnchor.MiddleCenter);
            buttonText.color = Color.black;
            Stretch(buttonText.rectTransform);

            var hud = canvasGo.AddComponent<MatchHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("_match").objectReferenceValue = match;
            so.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            so.FindProperty("_scoreText").objectReferenceValue = scoreText;
            so.FindProperty("_turnText").objectReferenceValue = turnText;
            so.FindProperty("_banner").objectReferenceValue = bannerGo;
            so.FindProperty("_bannerText").objectReferenceValue = bannerText;
            so.FindProperty("_bannerButton").objectReferenceValue = button;
            so.FindProperty("_bannerButtonText").objectReferenceValue = buttonText;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Text CreateText(Transform parent, string name, Font font, int size, TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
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
