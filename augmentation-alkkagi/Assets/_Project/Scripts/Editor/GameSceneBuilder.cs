using Alkkagi.Bootstrap;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Config;
using Alkkagi.Gameplay.Feel;
using Alkkagi.Net;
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
        private const string AimArrowArtPath = "Assets/_Project/Art/Match/aim_arrow.png";
        // aim_arrow.png (tools/art/make_aim_arrow.py): 192px tall, drawn 0.42 units tall; tail and head are the slice borders.
        private const float AimArrowPixelsPerUnit = 457f;
        private static readonly Vector4 AimArrowBorder = new Vector4(110f, 0f, 248f, 0f);

        private static readonly string[] GeneratedRoots =
            { "Backdrop", "Board", "ShootController", "SandboxDebug", "Feedback", "Match", "Canvas", "EventSystem" };

        private const string BoardArtPath = "Assets/_Project/Art/Match/board_5.png";
        // One board per GameConfig board size (tools/art/make_board.py <wood> board_<half>.png <half>).
        private const string BoardArtPattern = "Assets/_Project/Art/Match/board_{0}.png";
        private const string BackdropArtPath = "Assets/_Project/Art/Match/backdrop.png";
        private const string FrozenArtPath = "Assets/_Project/Art/Match/effect_frozen.png";
        // Per seat, matching GameConfig player colors.
        private static readonly string[] StoneArtPaths =
        {
            "Assets/_Project/Art/Match/stone_white.png", "Assets/_Project/Art/Match/stone_black.png",
            "Assets/_Project/Art/Match/stone_red.png", "Assets/_Project/Art/Match/stone_blue.png",
        };
        private const string MenuBackgroundPath = "Assets/_Project/Art/UI/menu_background.png";
        private const int BackdropSortingOrder = -20;
        private static readonly Vector3 BoardShadowOffset = new Vector3(0.008f, -0.014f, 0f);
        private static readonly Color BoardShadowColor = new Color(0.12f, 0.17f, 0.32f, 0.22f);
        // Widest screen the backdrop must still cover (21:9).
        private const float WidestAspect = 21f / 9f;
        private static readonly Color BackdropFallback = new Color(0.83f, 0.94f, 0.92f);
        private static readonly Color SelectDimColor = new Color(0.12f, 0.17f, 0.32f, 0.55f);

        private const int SurfaceSortingOrder = -10;

        private const float HudFontSize = 44f;
        private const float LabelFontSize = 40f;
        private const float BannerFontSize = 64f;
        private const float ButtonFontSize = 40f;
        private static readonly Vector2 BannerSize = new Vector2(1000f, 460f);
        private static readonly Vector2 BannerButtonSize = new Vector2(360f, 96f);
        private static readonly Vector2 ExitButtonSize = new Vector2(200f, 80f);
        private const float TitleOutlineWidth = 0.25f;
        private static readonly Vector2 TurnBadgeSize = new Vector2(700f, 84f);
        private static readonly Vector2 RoundTextSize = new Vector2(400f, 80f);
        // Just under the turn pill, over the top of the board: target hint and end-vote prompt.
        private const float UnderPillY = -110f;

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
            camera.backgroundColor = BackdropFallback;
            CreateBackdrop(camera, gameConfig);

            var board = CreateBoard(gameConfig, physicsConfig, spawnSandboxOnStart: !isMatch);
            var shooter = CreateShootController(camera, board, physicsConfig);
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

            // Soft drop shadow so the borderless board still lifts off the tabletop. A child of the surface,
            // so it follows the board's size; the offset is in surface-local units (the surface is scaled to the board).
            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(surfaceGo.transform, false);
            shadowGo.transform.localPosition = BoardShadowOffset;
            var shadow = shadowGo.AddComponent<SpriteRenderer>();
            shadow.sprite = UiFactory.LoadWorldSprite(BoardArtPath);
            shadow.color = BoardShadowColor;
            shadow.sortingOrder = SurfaceSortingOrder - 1;

            var board = boardGo.AddComponent<Board>();
            var so = new SerializedObject(board);
            so.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            so.FindProperty("_physicsConfig").objectReferenceValue = physicsConfig;
            so.FindProperty("_surface").objectReferenceValue = surface;
            so.FindProperty("_spawnSandboxOnStart").boolValue = spawnSandboxOnStart;
            var arts = so.FindProperty("_surfaceArts");
            arts.arraySize = gameConfig.BoardSizes.Count;
            for (int i = 0; i < gameConfig.BoardSizes.Count; i++)
            {
                float half = gameConfig.BoardSizes[i];
                var element = arts.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("HalfSize").floatValue = half;
                element.FindPropertyRelative("Sprite").objectReferenceValue =
                    UiFactory.LoadWorldSprite(string.Format(BoardArtPattern, half.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }
            so.FindProperty("_frozenOverlay").objectReferenceValue = UiFactory.LoadWorldSprite(FrozenArtPath);
            so.FindProperty("_levelFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UiFactory.BoldFontPath);
            var stones = so.FindProperty("_stoneSprites");
            stones.arraySize = StoneArtPaths.Length;
            for (int i = 0; i < StoneArtPaths.Length; i++)
                stones.GetArrayElementAtIndex(i).objectReferenceValue = UiFactory.LoadWorldSprite(StoneArtPaths[i]);
            so.ApplyModifiedPropertiesWithoutUndo();
            return board;
        }

        /// <summary>Tabletop art behind the board, scaled to cover the camera view up to the widest supported screen.</summary>
        private static void CreateBackdrop(Camera camera, GameConfig gameConfig)
        {
            var sprite = UiFactory.LoadWorldSprite(BackdropArtPath);
            var go = new GameObject("Backdrop");
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = BackdropSortingOrder;
            // Cover the view at the largest board size: the camera zooms out for bigger boards.
            float largest = gameConfig.BoardHalfSize;
            foreach (float half in gameConfig.BoardSizes) largest = Mathf.Max(largest, half);
            float viewHeight = largest * gameConfig.CameraScale * 2f;
            Vector2 size = sprite.bounds.size;
            float scale = Mathf.Max(viewHeight / size.y, viewHeight * WidestAspect / size.x);
            // A child of the camera so it stays upright when an online view rolls the board (BoardView).
            go.transform.SetParent(camera.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, -camera.transform.position.z);
            go.transform.localScale = Vector3.one * scale;
        }

        private static ShootController CreateShootController(Camera camera, Board board, PhysicsConfig physicsConfig)
        {
            var go = new GameObject("ShootController");
            var indicator = go.AddComponent<AimIndicator>();
            var aim = new SerializedObject(indicator);
            aim.FindProperty("_arrowSprite").objectReferenceValue = LoadAimArrow();
            aim.FindProperty("_font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UiFactory.BoldFontPath);
            aim.ApplyModifiedPropertiesWithoutUndo();

            var controller = go.AddComponent<ShootController>();
            var so = new SerializedObject(controller);
            so.FindProperty("_camera").objectReferenceValue = camera;
            so.FindProperty("_board").objectReferenceValue = board;
            so.FindProperty("_physicsConfig").objectReferenceValue = physicsConfig;
            so.FindProperty("_indicator").objectReferenceValue = indicator;
            so.ApplyModifiedPropertiesWithoutUndo();
            return controller;
        }

        // A sliced sprite needs its borders and a full-rect mesh; set them on import so a fresh clone builds the same.
        private static Sprite LoadAimArrow()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(AimArrowArtPath);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            bool changed = importer.textureType != TextureImporterType.Sprite
                || importer.spriteImportMode != SpriteImportMode.Single
                || !Mathf.Approximately(importer.spritePixelsPerUnit, AimArrowPixelsPerUnit)
                || importer.spriteBorder != AimArrowBorder
                || settings.spriteMeshType != SpriteMeshType.FullRect;
            if (changed)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = AimArrowPixelsPerUnit;
                importer.spriteBorder = AimArrowBorder;
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(AimArrowArtPath);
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
            matchSo.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            matchSo.ApplyModifiedPropertiesWithoutUndo();

            var music = go.AddComponent<Alkkagi.Gameplay.Audio.MatchMusic>();
            var musicSo = new SerializedObject(music);
            musicSo.FindProperty("_library").objectReferenceValue = MusicLibraryBuilder.LoadOrCreate();
            musicSo.FindProperty("_match").objectReferenceValue = match;
            musicSo.FindProperty("_board").objectReferenceValue = board;
            musicSo.ApplyModifiedPropertiesWithoutUndo();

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

            var canvas = CreateHud(match, gameConfig);
            // Sibling order is draw order: panels and skills under the pick overlay, menus above, tooltip on top.
            CreatePlayerPanels(canvas.transform, match, gameConfig);
            CreateSkillBar(canvas.transform, match);
            CreateEmotes(canvas.transform, match);
            CreateAugmentHud(canvas.transform, match);
            CreateAugmentPopups(canvas.transform, Camera.main);
            // Above the round-end card so a decided throw stays readable as the round ends.
            CreateStandoff(canvas.transform, match);
            CreateInGameMenu(canvas.transform, match);
            // Covers the HUD while it is open.
            CreateWaitingRoom(canvas.transform, match, gameConfig);
            CreateTooltip(canvas.transform);
        }

        private static readonly Color WaitingRoomBackground = new Color(0.1f, 0.1f, 0.12f, 1f);
        private const float RoomTitleSize = 64f;
        private const float RoomHeadingSize = 44f;
        private const float RoomTextSize = 36f;
        // Everything in the room is laid out in this frame, which ScaleToFit shrinks to the screen as one piece.
        private static readonly Vector2 RoomFrameSize = new Vector2(1600f, 900f);
        private static readonly Vector2 RoomColumnSize = new Vector2(700f, 72f);
        private static readonly Vector2 RoomCardSize = new Vector2(760f, 500f);
        private const float RoomCardY = 0f;
        private static readonly Vector2 ArrowSize = new Vector2(76f, 64f);
        private static readonly Vector2 RoomActionSize = new Vector2(340f, 84f);
        private static readonly Vector2 CopyButtonSize = new Vector2(140f, 60f);
        private static readonly Vector2 AugmentSettingsButtonSize = new Vector2(480f, 76f);
        // Just right of the centered "방 코드  XXXXXX" text.
        private const float CopyButtonX = 300f;
        private const float LeftColumnX = -400f;
        private const float RightColumnX = 400f;

        private static readonly Vector2 AugmentModalSize = new Vector2(1040f, 820f);
        private static readonly Vector2 AugmentRowSize = new Vector2(940f, 124f);
        private static readonly Vector2 AugmentRowCheckSize = new Vector2(52f, 52f);
        private static readonly Vector2 AugmentRowIconSize = new Vector2(76f, 76f);
        private static readonly Color AugmentRowColor = new Color(0.95f, 0.96f, 0.98f, 1f);
        private const float AugmentRowSpacing = 10f;
        private const float AugmentScrollSensitivity = 40f;

        private static void CreateWaitingRoom(Transform canvas, MatchController match, GameConfig gameConfig)
        {
            var panel = UiFactory.CreateImage(canvas, "WaitingRoom", WaitingRoomBackground);
            UiFactory.Stretch(panel.rectTransform);
            // Clip the cover-fitted illustration to the screen.
            panel.gameObject.AddComponent<RectMask2D>();
            var art = UiFactory.CreateImage(panel.transform, "Art", Color.white);
            art.sprite = UiFactory.LoadSprite(MenuBackgroundPath);
            art.raycastTarget = false;
            var fitter = art.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = art.sprite.rect.width / art.sprite.rect.height;

            var root = CreateFittedFrame(panel.transform, "Frame");
            float top = RoomFrameSize.y / 2f;

            // Header: 대기방 + room code.
            RoomCard(root, "HeaderCard", new Vector2(0f, top - 95f), new Vector2(900f, 170f));
            RoomText(root, "Title", "대기방", RoomTitleSize, new Vector2(0f, top - 60f), new Vector2(800f, 80f), bold: true);
            var code = RoomText(root, "Code", string.Empty, RoomHeadingSize, new Vector2(0f, top - 135f), new Vector2(800f, 64f), bold: true);
            var copy = UiFactory.CreateButton(root, "CopyCodeButton", "복사", CopyButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)copy.transform, new Vector2(0.5f, 0.5f), new Vector2(CopyButtonX, top - 135f), CopyButtonSize);

            // Two cards side by side, same height.
            RoomCard(root, "PlayersCard", new Vector2(LeftColumnX, RoomCardY), RoomCardSize);
            RoomCard(root, "SettingsCard", new Vector2(RightColumnX, RoomCardY), RoomCardSize);
            float cardTop = RoomCardY + RoomCardSize.y / 2f;
            float cardBottom = RoomCardY - RoomCardSize.y / 2f;

            // Left: players, board size at the bottom.
            RoomText(root, "PlayersHeading", "참가자", RoomHeadingSize, new Vector2(LeftColumnX, cardTop - 50f), RoomColumnSize, bold: true);
            var players = RoomText(root, "Players", string.Empty, RoomTextSize, new Vector2(LeftColumnX, cardTop - 225f), new Vector2(RoomColumnSize.x, 260f), bold: false);
            players.alignment = TextAlignmentOptions.TopLeft;
            var board = SettingRow(root, "Board", "판 크기", cardBottom + 60f, out var boardPrev, out var boardNext, LeftColumnX);

            // Right: settings rows, then the augment pool button.
            RoomText(root, "SettingsHeading", "설정", RoomHeadingSize, new Vector2(RightColumnX, cardTop - 50f), RoomColumnSize, bold: true);
            var turn = SettingRow(root, "Turn", "턴 시간제한", cardTop - 130f, out var turnPrev, out var turnNext);
            var pick = SettingRow(root, "Pick", "증강 선택 시간", cardTop - 210f, out var pickPrev, out var pickNext);
            var target = SettingRow(root, "Target", "목표 점수", cardTop - 290f, out var targetPrev, out var targetNext);
            var hideToggleSize = new Vector2(RoomColumnSize.x, 52f);
            var hideAugments = UiFactory.CreateToggle(root, "HideAugments", "증강 비공개 (서로의 증강 숨기기)", hideToggleSize, RoomTextSize * 0.9f, UiFactory.InkColor);
            UiFactory.Anchor((RectTransform)hideAugments.transform, new Vector2(0.5f, 0.5f), new Vector2(RightColumnX, cardTop - 370f), hideToggleSize);
            var augmentSettings = UiFactory.CreateButton(root, "AugmentSettingsButton", "증강 설정", AugmentSettingsButtonSize, ButtonFontSize, out var augmentSettingsLabel);
            UiFactory.Anchor((RectTransform)augmentSettings.transform, new Vector2(0.5f, 0.5f), new Vector2(RightColumnX, cardBottom + 60f), AugmentSettingsButtonSize);

            // Bottom: status line, then ready / start.
            float bottom = -RoomFrameSize.y / 2f;
            RoomCard(root, "StatusCard", new Vector2(0f, bottom + 155f), new Vector2(1400f, 70f));
            var status = RoomText(root, "Status", string.Empty, RoomTextSize, new Vector2(0f, bottom + 155f), new Vector2(1360f, 64f), bold: false);
            var ready = UiFactory.CreateButton(root, "ReadyButton", "준비", RoomActionSize, ButtonFontSize, out var readyLabel);
            UiFactory.Anchor((RectTransform)ready.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, bottom + 60f), RoomActionSize);
            var start = UiFactory.CreateButton(root, "StartButton", "시작", RoomActionSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)start.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, bottom + 60f), RoomActionSize);

            // The screen corner, not the frame: it stays reachable however small the frame gets.
            var leave = UiFactory.CreateButton(panel.transform, "LeaveButton", "나가기", ExitButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)leave.transform, new Vector2(0f, 1f), new Vector2(24f, -24f), ExitButtonSize);

            var modal = CreateAugmentModal(panel.transform, out var modalHint, out var rowTemplate, out var modalClose);

            var hud = canvas.gameObject.AddComponent<WaitingRoomHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("_match").objectReferenceValue = match;
            so.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            so.FindProperty("_panel").objectReferenceValue = panel.gameObject;
            so.FindProperty("_codeText").objectReferenceValue = code;
            so.FindProperty("_copyCodeButton").objectReferenceValue = copy;
            so.FindProperty("_playersText").objectReferenceValue = players;
            so.FindProperty("_turnValueText").objectReferenceValue = turn;
            so.FindProperty("_turnPrevButton").objectReferenceValue = turnPrev;
            so.FindProperty("_turnNextButton").objectReferenceValue = turnNext;
            so.FindProperty("_pickValueText").objectReferenceValue = pick;
            so.FindProperty("_pickPrevButton").objectReferenceValue = pickPrev;
            so.FindProperty("_pickNextButton").objectReferenceValue = pickNext;
            so.FindProperty("_targetValueText").objectReferenceValue = target;
            so.FindProperty("_targetPrevButton").objectReferenceValue = targetPrev;
            so.FindProperty("_targetNextButton").objectReferenceValue = targetNext;
            so.FindProperty("_hideAugmentsToggle").objectReferenceValue = hideAugments;
            so.FindProperty("_boardValueText").objectReferenceValue = board;
            so.FindProperty("_boardPrevButton").objectReferenceValue = boardPrev;
            so.FindProperty("_boardNextButton").objectReferenceValue = boardNext;
            so.FindProperty("_augmentSettingsButton").objectReferenceValue = augmentSettings;
            so.FindProperty("_augmentSettingsLabel").objectReferenceValue = augmentSettingsLabel;
            so.FindProperty("_augmentModal").objectReferenceValue = modal;
            so.FindProperty("_augmentModalHint").objectReferenceValue = modalHint;
            so.FindProperty("_augmentModalCloseButton").objectReferenceValue = modalClose;
            so.FindProperty("_augmentToggleTemplate").objectReferenceValue = rowTemplate;
            so.FindProperty("_readyButton").objectReferenceValue = ready;
            so.FindProperty("_readyLabel").objectReferenceValue = readyLabel;
            so.FindProperty("_startButton").objectReferenceValue = start;
            so.FindProperty("_leaveButton").objectReferenceValue = leave;
            so.FindProperty("_statusText").objectReferenceValue = status;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform CreateFittedFrame(Transform parent, string name)
        {
            var frame = UiFactory.CreateRect(parent, name);
            UiFactory.Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, RoomFrameSize);
            frame.gameObject.AddComponent<ScaleToFit>();
            return frame;
        }

        /// <summary>
        /// Dimmed overlay with a scrolling list of augment rows (check, icon, name, description). Rows are copied from
        /// the returned template, one per augment, by WaitingRoomHud. Starts hidden.
        /// </summary>
        private static GameObject CreateAugmentModal(Transform parent, out TextMeshProUGUI hint, out Toggle rowTemplate, out Button close)
        {
            var dim = UiFactory.CreateImage(parent, "AugmentModal", UiFactory.DimColor);
            UiFactory.Stretch(dim.rectTransform);
            var frame = CreateFittedFrame(dim.transform, "Frame");

            var card = UiFactory.CreateRoundedImage(frame, "Card", Color.white);
            UiFactory.Anchor(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, AugmentModalSize);
            var shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = UiFactory.ShadowColor;
            shadow.effectDistance = new Vector2(0f, -8f);

            float half = AugmentModalSize.y / 2f;
            RoomText(card.transform, "Title", "증강 설정", RoomTitleSize * 0.8f, new Vector2(0f, half - 55f), new Vector2(900f, 70f), bold: true);
            hint = RoomText(card.transform, "Hint", string.Empty, RoomTextSize * 0.8f, new Vector2(0f, half - 110f), new Vector2(900f, 44f), bold: false);

            var viewport = UiFactory.CreateImage(card.transform, "Viewport", new Color(1f, 1f, 1f, 0f));
            float listTop = 140f;
            float listBottom = 120f;
            viewport.rectTransform.anchorMin = Vector2.zero;
            viewport.rectTransform.anchorMax = Vector2.one;
            viewport.rectTransform.offsetMin = new Vector2(40f, listBottom);
            viewport.rectTransform.offsetMax = new Vector2(-40f, -listTop);
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = UiFactory.CreateRect(viewport.transform, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = AugmentRowSpacing;
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandHeight = false;
            var sizeFitter = content.gameObject.AddComponent<ContentSizeFitter>();
            sizeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = AugmentScrollSensitivity;

            rowTemplate = CreateAugmentRow(content);
            rowTemplate.gameObject.SetActive(false);

            close = UiFactory.CreateButton(card.transform, "CloseButton", "닫기", RoomActionSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0f, 20f), RoomActionSize);

            dim.gameObject.SetActive(false);
            return dim.gameObject;
        }

        /// <summary>One augment row; the whole row toggles. Children the HUD fills: Icon, Label (name), Description.</summary>
        private static Toggle CreateAugmentRow(Transform parent)
        {
            var toggle = UiFactory.CreateToggle(parent, "AugmentTemplate", string.Empty, AugmentRowSize, RoomTextSize, UiFactory.InkColor);
            var row = (RectTransform)toggle.transform;
            var background = row.gameObject.AddComponent<Image>();
            background.sprite = UiFactory.RoundedSprite();
            background.type = Image.Type.Sliced;
            background.color = AugmentRowColor;

            var box = (RectTransform)row.Find("Background");
            UiFactory.Anchor(box, new Vector2(0f, 0.5f), new Vector2(24f, 0f), AugmentRowCheckSize);

            var icon = UiFactory.CreateImage(row, "Icon", Color.white);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            float iconX = 24f + AugmentRowCheckSize.x + 20f;
            UiFactory.Anchor(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(iconX, 0f), AugmentRowIconSize);

            float textLeft = iconX + AugmentRowIconSize.x + 20f;
            var name = row.Find("Label").GetComponent<TextMeshProUGUI>();
            name.fontStyle = FontStyles.Bold;
            name.alignment = TextAlignmentOptions.BottomLeft;
            name.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            name.rectTransform.anchorMax = new Vector2(1f, 1f);
            name.rectTransform.offsetMin = new Vector2(textLeft, 0f);
            name.rectTransform.offsetMax = new Vector2(-20f, -8f);
            name.raycastTarget = false;

            var description = UiFactory.CreateText(row, "Description", string.Empty, RoomTextSize * 0.65f, TextAlignmentOptions.TopLeft, AugmentRowSize, color: UiFactory.InkColor);
            description.rectTransform.anchorMin = Vector2.zero;
            description.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            description.rectTransform.offsetMin = new Vector2(textLeft, 6f);
            description.rectTransform.offsetMax = new Vector2(-20f, -2f);
            description.enableAutoSizing = true;
            description.fontSizeMin = RoomTextSize * 0.45f;
            description.fontSizeMax = RoomTextSize * 0.65f;
            description.raycastTarget = false;
            return toggle;
        }

        private static void RoomCard(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var card = UiFactory.CreateRoundedImage(parent, name, UiFactory.CardColor);
            card.raycastTarget = false;
            UiFactory.Anchor(card.rectTransform, new Vector2(0.5f, 0.5f), position, size);
            var shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = UiFactory.ShadowColor;
            shadow.effectDistance = new Vector2(0f, -8f);
        }

        private static TextMeshProUGUI RoomText(Transform parent, string name, string text, float size, Vector2 position, Vector2 box, bool bold)
        {
            var tmp = UiFactory.CreateText(parent, name, text, size, TextAlignmentOptions.Center, box, bold, UiFactory.InkColor);
            UiFactory.Anchor(tmp.rectTransform, new Vector2(0.5f, 0.5f), position, box);
            return tmp;
        }

        /// <summary>"label   [<] value [>]" in the right column; returns the value text.</summary>
        private static TextMeshProUGUI SettingRow(Transform parent, string name, string label, float y,
            out Button prev, out Button next, float columnX = RightColumnX)
        {
            const float labelWidth = 320f;
            const float valueWidth = 220f;
            float left = columnX - RoomColumnSize.x / 2f;

            var labelText = RoomText(parent, name + "Label", label, RoomTextSize, new Vector2(left + labelWidth / 2f, y), new Vector2(labelWidth, ArrowSize.y), bold: false);
            labelText.alignment = TextAlignmentOptions.MidlineLeft;

            float x = left + labelWidth + ArrowSize.x / 2f;
            prev = UiFactory.CreateButton(parent, name + "Prev", "<", ArrowSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)prev.transform, new Vector2(0.5f, 0.5f), new Vector2(x, y), ArrowSize);
            x += ArrowSize.x / 2f + valueWidth / 2f;
            var value = RoomText(parent, name + "Value", string.Empty, RoomTextSize, new Vector2(x, y), new Vector2(valueWidth, ArrowSize.y), bold: true);
            x += valueWidth / 2f + ArrowSize.x / 2f;
            next = UiFactory.CreateButton(parent, name + "Next", ">", ArrowSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)next.transform, new Vector2(0.5f, 0.5f), new Vector2(x, y), ArrowSize);
            return value;
        }

        private static Canvas CreateHud(MatchController match, GameConfig gameConfig)
        {
            var canvas = UiFactory.CreateCanvas();
            UiFactory.CreateEventSystem();
            var root = canvas.transform;

            var score = UiFactory.CreateText(root, "Score", string.Empty, HudFontSize, TextAlignmentOptions.TopLeft, RoundTextSize, bold: true);
            UiFactory.Ink(score);
            UiFactory.Anchor(score.rectTransform, new Vector2(0f, 1f), new Vector2(PanelMargin, -24f), RoundTextSize);

            // A pill in the current player's color carries the turn text (MatchHud picks a readable text color).
            var turnBadge = UiFactory.CreateRoundedImage(root, "TurnBadge", Color.white);
            UiFactory.Anchor(turnBadge.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -12f), TurnBadgeSize);
            turnBadge.raycastTarget = false;
            var badgeOutline = turnBadge.gameObject.AddComponent<Outline>();
            badgeOutline.effectColor = UiFactory.InkColor;
            badgeOutline.effectDistance = new Vector2(3f, 3f);
            var badgeShadow = turnBadge.gameObject.AddComponent<Shadow>();
            badgeShadow.effectColor = UiFactory.ShadowColor;
            badgeShadow.effectDistance = new Vector2(0f, -6f);
            var turn = UiFactory.CreateText(turnBadge.transform, "Turn", string.Empty, HudFontSize, TextAlignmentOptions.Center, TurnBadgeSize, bold: true);
            UiFactory.Stretch(turn.rectTransform);

            // Brief notices (turn passed, augment refused) on a white pill just under the turn pill,
            // so they stay readable over the board's grid. MatchHud shows/hides the pill with the text.
            var noticeSize = new Vector2(900f, 64f);
            var noticePill = UiFactory.CreateRoundedImage(root, "NoticePill", Color.white);
            UiFactory.Anchor(noticePill.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, UnderPillY), noticeSize);
            noticePill.raycastTarget = false;
            var noticeOutline = noticePill.gameObject.AddComponent<Outline>();
            noticeOutline.effectColor = UiFactory.ButtonOutlineColor;
            noticeOutline.effectDistance = new Vector2(3f, 3f);
            var notice = UiFactory.CreateText(noticePill.transform, "Notice", string.Empty, LabelFontSize * 0.85f, TextAlignmentOptions.Center, noticeSize, bold: true, color: UiFactory.InkColor);
            UiFactory.Stretch(notice.rectTransform);
            notice.raycastTarget = false;
            noticePill.gameObject.SetActive(false);


            var banner = UiFactory.CreateRoundedImage(root, "Banner", UiFactory.CardColor);
            UiFactory.Anchor(banner.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, BannerSize);
            var bannerShadow = banner.gameObject.AddComponent<Shadow>();
            bannerShadow.effectColor = UiFactory.ShadowColor;
            bannerShadow.effectDistance = new Vector2(0f, -10f);

            var message = UiFactory.CreateText(banner.transform, "Message", string.Empty, BannerFontSize, TextAlignmentOptions.Center, new Vector2(940f, 240f), bold: true, color: UiFactory.InkColor);
            UiFactory.Anchor(message.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(940f, 240f));

            var next = UiFactory.CreateButton(banner.transform, "NextButton", string.Empty, BannerButtonSize, ButtonFontSize, out var nextLabel);
            UiFactory.Anchor((RectTransform)next.transform, new Vector2(0.5f, 0.5f), new Vector2(-200f, -130f), BannerButtonSize);

            var menu = UiFactory.CreateButton(banner.transform, "MenuButton", "메인으로", BannerButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)menu.transform, new Vector2(0.5f, 0.5f), new Vector2(200f, -130f), BannerButtonSize);

            // Which augment decided the round. MatchHud grows the card by this box's height when it shows.
            var reasonSize = new Vector2(880f, 210f);
            var reasonBox = UiFactory.CreateRoundedImage(banner.transform, "Reason", UiFactory.TrackColor);
            UiFactory.Anchor(reasonBox.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), reasonSize);
            reasonBox.raycastTarget = false;
            var reasonTitle = UiFactory.CreateText(reasonBox.transform, "Title", string.Empty, LabelFontSize, TextAlignmentOptions.Center, new Vector2(840f, 60f), bold: true, color: UiFactory.InkColor);
            UiFactory.Anchor(reasonTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(840f, 60f));
            reasonTitle.enableAutoSizing = true;
            reasonTitle.fontSizeMin = LabelFontSize * 0.6f;
            reasonTitle.fontSizeMax = LabelFontSize;
            var reasonDescription = UiFactory.CreateText(reasonBox.transform, "Description", string.Empty, LabelFontSize * 0.7f, TextAlignmentOptions.Top, new Vector2(840f, 110f), color: UiFactory.InkColor);
            UiFactory.Anchor(reasonDescription.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(840f, 110f));
            reasonDescription.enableAutoSizing = true;
            reasonDescription.fontSizeMin = LabelFontSize * 0.45f;
            reasonDescription.fontSizeMax = LabelFontSize * 0.7f;
            reasonBox.gameObject.SetActive(false);

            CreateScreenShatter(root);

            var hud = canvas.gameObject.AddComponent<MatchHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("_match").objectReferenceValue = match;
            so.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            so.FindProperty("_scoreText").objectReferenceValue = score;
            so.FindProperty("_turnText").objectReferenceValue = turn;
            so.FindProperty("_turnBadge").objectReferenceValue = turnBadge;
            so.FindProperty("_noticeText").objectReferenceValue = notice;
            so.FindProperty("_darkTextColor").colorValue = UiFactory.InkColor;
            so.FindProperty("_banner").objectReferenceValue = banner.gameObject;
            so.FindProperty("_bannerText").objectReferenceValue = message;
            so.FindProperty("_bannerButton").objectReferenceValue = next;
            so.FindProperty("_bannerButtonText").objectReferenceValue = nextLabel;
            so.FindProperty("_menuButton").objectReferenceValue = menu;
            so.FindProperty("_reasonBox").objectReferenceValue = reasonBox.gameObject;
            so.FindProperty("_reasonTitle").objectReferenceValue = reasonTitle;
            so.FindProperty("_reasonDescription").objectReferenceValue = reasonDescription;
            so.ApplyModifiedPropertiesWithoutUndo();

            var warning = new SerializedObject(canvas.gameObject.AddComponent<TurnWarningHud>());
            warning.FindProperty("_match").objectReferenceValue = match;
            warning.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            warning.FindProperty("_turnBadge").objectReferenceValue = turnBadge.rectTransform;
            warning.ApplyModifiedPropertiesWithoutUndo();
            return canvas;
        }

        /// <summary>Full-screen layer for the rewind's breaking screen; first child so every HUD element draws over it.</summary>
        private static void CreateScreenShatter(Transform canvas)
        {
            var layer = UiFactory.CreateRect(canvas, "ScreenShatter");
            UiFactory.Stretch(layer);
            layer.SetAsFirstSibling();
            layer.gameObject.AddComponent<CanvasRenderer>();
            var shards = layer.gameObject.AddComponent<ShatterGraphic>();
            shards.raycastTarget = false;
            var crack = UiFactory.CreateImage(layer, "Crack", Color.white);
            UiFactory.Stretch(crack.rectTransform);
            crack.raycastTarget = false;

            var hud = layer.gameObject.AddComponent<ScreenShatterHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("_camera").objectReferenceValue = Camera.main;
            so.FindProperty("_shards").objectReferenceValue = shards;
            so.FindProperty("_crack").objectReferenceValue = crack;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private const int AugmentCardCount = 4;
        private static readonly Vector2 CardSize = new Vector2(380f, 440f);
        private const float CardSpacing = 32f;
        private const float CardNameSize = 52f;
        private const float CardDescriptionSize = 32f;
        private static readonly Vector2 CardIconSize = new Vector2(124f, 124f);

        private static void FitText(TMP_Text text, float min, float max)
        {
            text.enableAutoSizing = true;
            text.fontSizeMin = min;
            text.fontSizeMax = max;
            text.overflowMode = TextOverflowModes.Ellipsis;
        }

        /// <summary>The augment pick overlay with up to four cards and a reroll button.</summary>
        private static void CreateAugmentHud(Transform canvas, MatchController match)
        {
            var panel = UiFactory.CreateImage(canvas, "AugmentSelect", SelectDimColor);
            UiFactory.Stretch(panel.rectTransform);
            var title = UiFactory.CreateText(panel.transform, "Title", string.Empty, BannerFontSize, TextAlignmentOptions.Center, new Vector2(1600f, 120f), bold: true);
            title.outlineColor = UiFactory.InkColor;
            title.outlineWidth = TitleOutlineWidth;
            UiFactory.Anchor(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1600f, 120f));

            var row = UiFactory.CreateRect(panel.transform, "Cards");
            UiFactory.Anchor(row, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1700f, CardSize.y));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = CardSpacing;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var cards = new Button[AugmentCardCount];
            var icons = new Image[AugmentCardCount];
            var names = new TextMeshProUGUI[AugmentCardCount];
            var descriptions = new TextMeshProUGUI[AugmentCardCount];
            for (int i = 0; i < AugmentCardCount; i++)
            {
                cards[i] = UiFactory.CreateButton(row, $"Card{i}", string.Empty, CardSize, CardNameSize, out names[i]);
                // Icon on top, then the name, then the description.
                icons[i] = UiFactory.CreateImage(cards[i].transform, "Icon", Color.white);
                UiFactory.Anchor(icons[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -18f), CardIconSize);
                icons[i].preserveAspect = true;
                icons[i].raycastTarget = false;
                icons[i].enabled = false;
                UiFactory.Anchor(names[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -152f), new Vector2(CardSize.x - 40f, 76f));
                // Some augment names and descriptions are long; shrink to fit the card instead of spilling over.
                FitText(names[i], CardNameSize * 0.55f, CardNameSize);
                descriptions[i] = UiFactory.CreateText(cards[i].transform, "Description", string.Empty, CardDescriptionSize,
                    TextAlignmentOptions.Top, new Vector2(CardSize.x - 48f, 280f));
                descriptions[i].color = UiFactory.ButtonTextColor;
                UiFactory.Anchor(descriptions[i].rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -232f), new Vector2(CardSize.x - 48f, 194f));
                FitText(descriptions[i], CardDescriptionSize * 0.7f, CardDescriptionSize);
            }

            var reroll = UiFactory.CreateButton(panel.transform, "Reroll", "리롤", BannerButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)reroll.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -320f), BannerButtonSize);

            var hud = canvas.gameObject.AddComponent<AugmentHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("_match").objectReferenceValue = match;
            so.FindProperty("_selectPanel").objectReferenceValue = panel.gameObject;
            so.FindProperty("_selectTitle").objectReferenceValue = title;
            SetArray(so, "_cards", cards);
            SetArray(so, "_cardNames", names);
            SetArray(so, "_cardDescriptions", descriptions);
            SetArray(so, "_cardIcons", icons);
            so.FindProperty("_rerollButton").objectReferenceValue = reroll;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- Player panels ----

        private const int PanelSeats = 4;
        // Board edge is at x≈530 of 1920: margin + panel + bubble offset + bubble stay short of it, so a sent
        // emote never covers the board.
        private static readonly Vector2 PlayerPanelSize = new Vector2(380f, 600f);
        private const float PanelMargin = 20f;
        private const float PanelPadding = 22f;
        private static readonly Vector2 PanelStoneSize = new Vector2(72f, 72f);
        private const float PanelNameSize = 40f;
        // Long nicknames shrink down to this before the ellipsis cuts them (the full name is in the hover tooltip).
        private const float PanelNameMinSize = 24f;
        private const float PanelWinsSize = 40f;
        private const float PanelPlacingSize = 48f;
        private static readonly Vector2 PanelPlacingBox = new Vector2(90f, 72f);
        private const float PanelLabelSize = 28f;
        private static readonly Vector2 AugmentTileSize = new Vector2(92f, 92f);
        private const float AugmentTileSpacing = 12f;
        private const float AugmentTileLabelSize = 24f;
        private const float AugmentTileLabelMinSize = 14f;
        private static readonly Vector2 ChargeBadgeSize = new Vector2(34f, 34f);
        private static readonly Color TurnHighlightColor = new Color(0.93f, 0.52f, 0.13f);
        private static readonly Vector2 TurnHighlightDistance = new Vector2(6f, 6f);

        private static void CreatePlayerPanels(Transform canvas, MatchController match, GameConfig gameConfig)
        {
            var root = UiFactory.CreateRect(canvas, "PlayerPanels");
            UiFactory.Stretch(root);

            var hud = canvas.gameObject.AddComponent<PlayerPanelsHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("_match").objectReferenceValue = match;
            so.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
            var panels = so.FindProperty("_panels");
            panels.arraySize = PanelSeats;
            for (int seat = 0; seat < PanelSeats; seat++)
            {
                // PlayerPanelsHud re-lays these out for the real player count; this is the 2-player layout.
                bool left = seat == 0 || seat == 2;
                var card = UiFactory.CreateRoundedImage(root, $"Player{seat + 1}", UiFactory.CardColor);
                var anchor = new Vector2(left ? 0f : 1f, 0.5f);
                UiFactory.Anchor(card.rectTransform, anchor, new Vector2(left ? PanelMargin : -PanelMargin, 0f), PlayerPanelSize);
                card.raycastTarget = false;
                var shadow = card.gameObject.AddComponent<Shadow>();
                shadow.effectColor = UiFactory.ShadowColor;
                shadow.effectDistance = new Vector2(0f, -8f);
                var highlight = card.gameObject.AddComponent<Outline>();
                highlight.effectColor = TurnHighlightColor;
                highlight.effectDistance = TurnHighlightDistance;
                highlight.enabled = false;

                var stone = UiFactory.CreateImage(card.transform, "Stone", Color.white);
                stone.sprite = UiFactory.LoadWorldSprite(StoneArtPaths[seat]);
                stone.preserveAspect = true;
                stone.raycastTarget = false;
                UiFactory.Anchor(stone.rectTransform, new Vector2(0f, 1f), new Vector2(PanelPadding, -PanelPadding), PanelStoneSize);

                float textLeft = PanelPadding * 2f + PanelStoneSize.x;
                var nameSize = new Vector2(PlayerPanelSize.x - textLeft - PanelPadding - PanelPlacingBox.x, PanelStoneSize.y);
                var name = UiFactory.CreateText(card.transform, "Name", string.Empty, PanelNameSize, TextAlignmentOptions.MidlineLeft, nameSize, bold: true, color: UiFactory.InkColor);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.overflowMode = TextOverflowModes.Ellipsis;
                name.enableAutoSizing = true;
                name.fontSizeMin = PanelNameMinSize;
                name.fontSizeMax = PanelNameSize;
                UiFactory.Anchor(name.rectTransform, new Vector2(0f, 1f), new Vector2(textLeft, -PanelPadding), nameSize);

                var group = card.gameObject.AddComponent<CanvasGroup>();
                // Top right corner, over the name's free space: short ("2등").
                var placing = UiFactory.CreateText(card.transform, "Placing", string.Empty, PanelPlacingSize, TextAlignmentOptions.MidlineRight, PanelPlacingBox, bold: true, color: TurnHighlightColor);
                UiFactory.Anchor(placing.rectTransform, new Vector2(1f, 1f), new Vector2(-PanelPadding, -PanelPadding), PanelPlacingBox);

                var winsSize = new Vector2(PlayerPanelSize.x - PanelPadding * 2f, 56f);
                var wins = UiFactory.CreateText(card.transform, "Wins", string.Empty, PanelWinsSize, TextAlignmentOptions.MidlineLeft, winsSize, bold: true);
                UiFactory.Anchor(wins.rectTransform, new Vector2(0f, 1f), new Vector2(PanelPadding, -PanelPadding * 2f - PanelStoneSize.y), winsSize);

                var labelSize = new Vector2(PlayerPanelSize.x - PanelPadding * 2f, 40f);
                var label = UiFactory.CreateText(card.transform, "AugmentsLabel", "증강", PanelLabelSize, TextAlignmentOptions.MidlineLeft, labelSize, bold: true, color: UiFactory.InkColor);
                UiFactory.Anchor(label.rectTransform, new Vector2(0f, 1f), new Vector2(PanelPadding, -PanelPadding * 3f - PanelStoneSize.y - winsSize.y), labelSize);

                var grid = UiFactory.CreateRect(card.transform, "Augments");
                float gridTop = PanelPadding * 4f + PanelStoneSize.y + winsSize.y + labelSize.y;
                // Stretches with the panel: 3-4 player rooms use shorter panels.
                grid.anchorMin = Vector2.zero;
                grid.anchorMax = Vector2.one;
                grid.pivot = new Vector2(0f, 1f);
                grid.offsetMin = new Vector2(PanelPadding, PanelPadding);
                grid.offsetMax = new Vector2(-PanelPadding, -gridTop);
                var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
                layout.cellSize = AugmentTileSize;
                layout.spacing = new Vector2(AugmentTileSpacing, AugmentTileSpacing);
                layout.childAlignment = TextAnchor.UpperLeft;

                var panel = panels.GetArrayElementAtIndex(seat);
                panel.FindPropertyRelative("Root").objectReferenceValue = card.gameObject;
                panel.FindPropertyRelative("TurnHighlight").objectReferenceValue = highlight;
                panel.FindPropertyRelative("Name").objectReferenceValue = name;
                panel.FindPropertyRelative("Wins").objectReferenceValue = wins;
                panel.FindPropertyRelative("Placing").objectReferenceValue = placing;
                panel.FindPropertyRelative("Group").objectReferenceValue = group;
                panel.FindPropertyRelative("TileGrid").objectReferenceValue = grid;
            }

            so.FindProperty("_tileTemplate").objectReferenceValue = CreateAugmentTile(root, "AugmentTileTemplate", AugmentTileSize);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Placeholder augment tile until icons exist: rounded box, name, charge badge. Left inactive as a template.</summary>
        private static GameObject CreateAugmentTile(Transform parent, string name, Vector2 size)
        {
            var tile = UiFactory.CreateRoundedImage(parent, name, Color.white);
            tile.rectTransform.sizeDelta = size;
            var outline = tile.gameObject.AddComponent<Outline>();
            outline.effectColor = UiFactory.ButtonOutlineColor;
            outline.effectDistance = new Vector2(2f, 2f);

            var label = UiFactory.CreateText(tile.transform, "Label", string.Empty, AugmentTileLabelSize, TextAlignmentOptions.Center, size, bold: true, color: UiFactory.InkColor);
            UiFactory.Stretch(label.rectTransform);
            label.margin = new Vector4(6f, 6f, 6f, 6f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = AugmentTileLabelMinSize;
            label.fontSizeMax = AugmentTileLabelSize;

            CreateIcon(tile.transform, IconInset);
            CreateChargeBadge(tile.transform, AugmentTileLabelSize);

            tile.gameObject.SetActive(false);
            return tile.gameObject;
        }

        private const float IconInset = 6f;

        /// <summary>Augment icon filling its parent minus an inset; under the badges, hidden until a sprite is set.</summary>
        private static Image CreateIcon(Transform parent, float inset, float topInset = -1f)
        {
            var icon = UiFactory.CreateImage(parent, "Icon", Color.white);
            UiFactory.Stretch(icon.rectTransform);
            icon.rectTransform.offsetMin = new Vector2(inset, inset);
            icon.rectTransform.offsetMax = new Vector2(-inset, -(topInset < 0f ? inset : topInset));
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = false;
            return icon;
        }

        /// <summary>Navy dot in the top-right corner holding a white count. Toggle the count's parent to show or hide it.</summary>
        private static TextMeshProUGUI CreateChargeBadge(Transform parent, float fontSize)
        {
            var badge = UiFactory.CreateRoundedImage(parent, "ChargeBadge", UiFactory.InkColor);
            badge.raycastTarget = false;
            UiFactory.Anchor(badge.rectTransform, new Vector2(1f, 1f), new Vector2(8f, 8f), ChargeBadgeSize);
            var count = UiFactory.CreateText(badge.transform, "Count", string.Empty, fontSize, TextAlignmentOptions.Center, ChargeBadgeSize, bold: true);
            UiFactory.Stretch(count.rectTransform);
            return count;
        }

        // ---- Skill bar ----

        private const int SkillSlotCount = 5;
        private static readonly string[] SkillKeys = { "Q", "W", "E", "R", "T" };
        private static readonly Vector2 SkillSlotSize = new Vector2(88f, 88f);
        private const float SkillSlotSpacing = 10f;
        private const float SkillBarBottom = 10f;
        private static readonly Color EmptySlotTint = new Color(1f, 1f, 1f, 0.45f);
        private const float SkillKeySize = 26f;
        private const float SkillNameSize = 24f;
        private static readonly Vector2 CancelButtonSize = new Vector2(240f, 80f);

        private static void CreateSkillBar(Transform canvas, MatchController match)
        {
            var bar = UiFactory.CreateRect(canvas, "SkillBar");
            float width = SkillSlotCount * SkillSlotSize.x + (SkillSlotCount - 1) * SkillSlotSpacing;
            UiFactory.Anchor(bar, new Vector2(0.5f, 0f), new Vector2(0f, SkillBarBottom), new Vector2(width, SkillSlotSize.y));

            var slots = new Button[SkillSlotCount];
            var icons = new Image[SkillSlotCount];
            var names = new TextMeshProUGUI[SkillSlotCount];
            var charges = new TextMeshProUGUI[SkillSlotCount];
            for (int i = 0; i < SkillSlotCount; i++)
            {
                slots[i] = UiFactory.CreateButton(bar, $"Slot{SkillKeys[i]}", string.Empty, SkillSlotSize, SkillNameSize, out names[i]);
                UiFactory.Anchor((RectTransform)slots[i].transform, new Vector2(0f, 0f), new Vector2(i * (SkillSlotSize.x + SkillSlotSpacing), 0f), SkillSlotSize);
                names[i].margin = new Vector4(6f, 18f, 6f, 6f);
                names[i].textWrappingMode = TextWrappingModes.NoWrap;
                names[i].enableAutoSizing = true;
                names[i].fontSizeMin = AugmentTileLabelMinSize;
                names[i].fontSizeMax = SkillNameSize;

                // Empty or unusable slots fade instead of turning the default muddy disabled tint.
                var colors = slots[i].colors;
                colors.disabledColor = EmptySlotTint;
                slots[i].colors = colors;

                // Below the key letter and badge; leaves room at the top for the key.
                icons[i] = CreateIcon(slots[i].transform, 8f, 22f);
                var key = UiFactory.CreateText(slots[i].transform, "Key", SkillKeys[i], SkillKeySize, TextAlignmentOptions.TopLeft, new Vector2(40f, 34f), bold: true, color: UiFactory.InkColor);
                UiFactory.Anchor(key.rectTransform, new Vector2(0f, 1f), new Vector2(8f, -4f), new Vector2(40f, 34f));

                charges[i] = CreateChargeBadge(slots[i].transform, SkillNameSize);
            }

            var cancel = UiFactory.CreateButton(canvas, "CancelTarget", "취소", CancelButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)cancel.transform, new Vector2(0.5f, 0f),
                new Vector2(width / 2f + 20f + CancelButtonSize.x / 2f, SkillBarBottom + (SkillSlotSize.y - CancelButtonSize.y) / 2f), CancelButtonSize);
            var hint = UiFactory.CreateText(canvas, "TargetHint", string.Empty, HudFontSize, TextAlignmentOptions.Center, new Vector2(1400f, 80f), bold: true);
            UiFactory.Ink(hint);
            UiFactory.Anchor(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, UnderPillY), new Vector2(1400f, 80f));

            var hud = canvas.gameObject.AddComponent<SkillBarHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("_match").objectReferenceValue = match;
            so.FindProperty("_bar").objectReferenceValue = bar.gameObject;
            SetArray(so, "_slots", slots);
            SetArray(so, "_slotIcons", icons);
            SetArray(so, "_slotNames", names);
            SetArray(so, "_slotCharges", charges);
            so.FindProperty("_cancelTargetButton").objectReferenceValue = cancel;
            so.FindProperty("_hintText").objectReferenceValue = hint;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- Emotes (online) ----

        private const string EmoteArtFolder = "Assets/_Project/Art/Emotes/";
        private static readonly Vector2 EmoteButtonSize = new Vector2(110f, 110f);
        private const float EmoteIconInset = 10f;
        private const float EmoteSpacing = 12f;
        private static readonly Vector2 EmoteBubbleSize = new Vector2(110f, 110f);
        private static readonly Vector2 EmoteBubbleIconSize = new Vector2(92f, 92f);
        private static readonly Vector2 EmoteTailSize = new Vector2(30f, 30f);
        private static readonly Vector2 EmoteOutlineDistance = new Vector2(3f, -3f);

        private static void CreateEmotes(Transform canvas, MatchController match)
        {
            var icons = new Sprite[EmoteIds.All.Count];
            for (int i = 0; i < icons.Length; i++) icons[i] = LoadWholeSprite(EmoteArtFolder + "emote_" + EmoteIds.All[i] + ".png");

            var open = UiFactory.CreateButton(canvas, "EmoteButton", string.Empty, EmoteButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)open.transform, Vector2.zero, new Vector2(24f, 24f), EmoteButtonSize);
            AddIcon(open.transform, icons[0], EmoteButtonSize - Vector2.one * EmoteIconInset * 2f);

            var tray = UiFactory.CreateRoundedImage(canvas, "EmoteTray", UiFactory.CardColor);
            float trayWidth = icons.Length * (EmoteButtonSize.x + EmoteSpacing) + EmoteSpacing;
            var traySize = new Vector2(trayWidth, EmoteButtonSize.y + EmoteSpacing * 2f);
            // Opens upward over the empty bottom of the left panel, clear of the skill bar.
            UiFactory.Anchor(tray.rectTransform, Vector2.zero, new Vector2(24f - EmoteSpacing, 24f + EmoteButtonSize.y + EmoteSpacing), traySize);
            var buttons = new Button[icons.Length];
            for (int i = 0; i < icons.Length; i++)
            {
                var image = UiFactory.CreateRoundedImage(tray.transform, "Emote_" + EmoteIds.All[i], Color.white);
                UiFactory.Anchor(image.rectTransform, new Vector2(0f, 0.5f),
                    new Vector2(EmoteSpacing + i * (EmoteButtonSize.x + EmoteSpacing), 0f), EmoteButtonSize);
                buttons[i] = image.gameObject.AddComponent<Button>();
                buttons[i].targetGraphic = image;
                AddIcon(image.transform, icons[i], EmoteButtonSize - Vector2.one * EmoteIconInset);
            }

            // Bubble template: cloned under each sender's panel at runtime. Never catches clicks over the board.
            var bubble = UiFactory.CreateRect(canvas, "EmoteBubbleTemplate");
            bubble.sizeDelta = EmoteBubbleSize;
            var group = bubble.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var tail = UiFactory.CreateImage(bubble, "Tail", Color.white);
            UiFactory.Anchor(tail.rectTransform, new Vector2(0f, 0.72f), Vector2.zero, EmoteTailSize);
            tail.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            tail.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f);
            UiFactory.AddOutline(tail.gameObject, UiFactory.InkColor, EmoteOutlineDistance);
            var card = UiFactory.CreateRoundedImage(bubble, "Card", Color.white);
            UiFactory.Stretch(card.rectTransform);
            UiFactory.AddOutline(card.gameObject, UiFactory.InkColor, EmoteOutlineDistance);
            AddIcon(bubble, icons[0], EmoteBubbleIconSize);
            foreach (var graphic in bubble.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
            bubble.gameObject.SetActive(false);

            var hud = canvas.gameObject.AddComponent<EmoteHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("_match").objectReferenceValue = match;
            so.FindProperty("_panels").objectReferenceValue = canvas.GetComponent<PlayerPanelsHud>();
            so.FindProperty("_openButton").objectReferenceValue = open;
            so.FindProperty("_tray").objectReferenceValue = tray.gameObject;
            SetArray(so, "_emoteButtons", buttons);
            SetArray(so, "_icons", icons);
            so.FindProperty("_bubbleTemplate").objectReferenceValue = bubble;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // The 2D importer may auto-slice a transparent PNG into pieces; an emote must stay one sprite.
        private static Sprite LoadWholeSprite(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
            }
            return UiFactory.LoadSprite(path);
        }

        private static Image AddIcon(Transform parent, Sprite sprite, Vector2 size)
        {
            var icon = UiFactory.CreateImage(parent, "Icon", Color.white);
            icon.sprite = sprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            UiFactory.Anchor(icon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return icon;
        }

        // ---- In-game menu and end vote ----

        private static readonly Vector2 MenuOpenButtonSize = new Vector2(160f, 72f);
        private static readonly Vector2 MenuCardSize = new Vector2(760f, 1000f);
        private static readonly Vector2 MenuRowSize = new Vector2(560f, 60f);
        private static readonly Vector2 MenuButtonSize = new Vector2(560f, 96f);
        private const float MenuSpacing = 20f;
        // One row (message left, buttons right) so it stays above the board's first row of stones.
        private static readonly Vector2 VoteCardSize = new Vector2(1100f, 92f);
        private static readonly Vector2 VoteButtonSize = new Vector2(150f, 64f);
        private const float VoteTextWidth = 740f;
        private const float VoteInset = 24f;
        private const float VoteFontSize = 34f;

        private static void CreateInGameMenu(Transform canvas, MatchController match)
        {
            var open = UiFactory.CreateButton(canvas, "MenuButton", "설정", MenuOpenButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)open.transform, new Vector2(1f, 1f), new Vector2(-24f, -24f), MenuOpenButtonSize);

            // Vote prompt, under the round line.
            var vote = UiFactory.CreateRoundedImage(canvas, "EndVote", UiFactory.CardColor);
            UiFactory.Anchor(vote.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, UnderPillY), VoteCardSize);
            var voteShadow = vote.gameObject.AddComponent<Shadow>();
            voteShadow.effectColor = UiFactory.ShadowColor;
            voteShadow.effectDistance = new Vector2(0f, -8f);
            var voteTextSize = new Vector2(VoteTextWidth, VoteCardSize.y);
            var voteText = UiFactory.CreateText(vote.transform, "Text", string.Empty, VoteFontSize, TextAlignmentOptions.MidlineLeft, voteTextSize, bold: true, color: UiFactory.InkColor);
            UiFactory.Anchor(voteText.rectTransform, new Vector2(0f, 0.5f), new Vector2(VoteInset, 0f), voteTextSize);
            var decline = UiFactory.CreateButton(vote.transform, "Decline", "반대", VoteButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)decline.transform, new Vector2(1f, 0.5f), new Vector2(-VoteInset, 0f), VoteButtonSize);
            var agree = UiFactory.CreateButton(vote.transform, "Agree", "찬성", VoteButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)agree.transform, new Vector2(1f, 0.5f), new Vector2(-VoteInset * 2f - VoteButtonSize.x, 0f), VoteButtonSize);

            // Settings window.
            var dim = UiFactory.CreateImage(canvas, "InGameMenu", SelectDimColor);
            UiFactory.Stretch(dim.rectTransform);
            var card = UiFactory.CreateRoundedImage(dim.transform, "Card", UiFactory.CardColor);
            UiFactory.Anchor(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, MenuCardSize);
            var column = UiFactory.CreateColumnPanel(card.transform, "Column", MenuSpacing);
            UiFactory.CreateText(column, "Heading", "설정", RoomTitleSize, TextAlignmentOptions.Center, new Vector2(MenuRowSize.x, 100f), bold: true, color: UiFactory.InkColor);
            UiFactory.CreateText(column, "SfxLabel", "효과음 볼륨", LabelFontSize, TextAlignmentOptions.MidlineLeft, MenuRowSize, color: UiFactory.InkColor);
            var sfx = UiFactory.CreateSlider(column, "SfxVolume", new Vector2(MenuRowSize.x, 40f));
            UiFactory.CreateText(column, "BgmLabel", "배경음 볼륨", LabelFontSize, TextAlignmentOptions.MidlineLeft, MenuRowSize, color: UiFactory.InkColor);
            var bgm = UiFactory.CreateSlider(column, "BgmVolume", new Vector2(MenuRowSize.x, 40f));
            var shake = UiFactory.CreateToggle(column, "ScreenShake", "화면 흔들림", MenuRowSize, LabelFontSize, UiFactory.InkColor);
            var hitStop = UiFactory.CreateToggle(column, "HitStop", "타격 정지 효과", MenuRowSize, LabelFontSize, UiFactory.InkColor);
            var voteButton = UiFactory.CreateButton(column, "VoteButton", "게임 종료 투표", MenuButtonSize, ButtonFontSize, out var voteLabel);
            var leave = UiFactory.CreateButton(column, "LeaveButton", "게임 나가기", MenuButtonSize, ButtonFontSize);
            var close = UiFactory.CreateButton(column, "CloseButton", "닫기", MenuButtonSize, ButtonFontSize);

            var hud = canvas.gameObject.AddComponent<InGameMenuHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("_match").objectReferenceValue = match;
            so.FindProperty("_openButton").objectReferenceValue = open;
            so.FindProperty("_menuPanel").objectReferenceValue = dim.gameObject;
            so.FindProperty("_sfxVolumeSlider").objectReferenceValue = sfx;
            so.FindProperty("_bgmVolumeSlider").objectReferenceValue = bgm;
            so.FindProperty("_screenShakeToggle").objectReferenceValue = shake;
            so.FindProperty("_hitStopToggle").objectReferenceValue = hitStop;
            so.FindProperty("_voteButton").objectReferenceValue = voteButton;
            so.FindProperty("_voteButtonLabel").objectReferenceValue = voteLabel;
            so.FindProperty("_leaveButton").objectReferenceValue = leave;
            so.FindProperty("_closeButton").objectReferenceValue = close;
            so.FindProperty("_votePanel").objectReferenceValue = vote.gameObject;
            so.FindProperty("_voteText").objectReferenceValue = voteText;
            so.FindProperty("_agreeButton").objectReferenceValue = agree;
            so.FindProperty("_declineButton").objectReferenceValue = decline;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- 가위바위보 결판 ----

        private static readonly Vector2 StandoffPillSize = new Vector2(640f, 64f);
        // Below the end-vote card, which shares the spot under the round line.
        private const float StandoffPillY = UnderPillY - 110f;
        private const float StandoffPillFontSize = 32f;
        private const float StandoffPillAlpha = 0.5f;
        private static readonly Vector2 StandoffCardSize = new Vector2(1100f, 480f);
        private static readonly Vector2 StandoffTextSize = new Vector2(1020f, 80f);
        private static readonly Vector2 StandoffButtonSize = new Vector2(220f, 110f);
        private const float StandoffTitleSize = 52f;
        private const float StandoffBodySize = 36f;
        private const float StandoffButtonSpacing = 40f;
        private const float StandoffButtonsY = 70f;
        private const float StandoffHandFontSize = 30f;
        private static readonly Vector2 StandoffHandButtonSize = new Vector2(200f, 180f);
        private const float StandoffHandIconSize = 120f;
        private const float StandoffHandsY = 36f;
        private const float StandoffRevealIconSize = 170f;
        private const float StandoffRevealGap = 360f;
        private static readonly Vector2 StandoffRevealLabelSize = new Vector2(320f, 50f);
        private const float StandoffRevealLabelSizePt = 34f;
        private const string RpsArtFolder = "Assets/_Project/Art/Icons/";

        private static void CreateStandoff(Transform canvas, MatchController match)
        {
            var pill = UiFactory.CreateRoundedImage(canvas, "StandoffCountdown", UiFactory.CardColor);
            UiFactory.Anchor(pill.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, StandoffPillY), StandoffPillSize);
            pill.raycastTarget = false;
            // See-through, so a stone sitting under the pill (a white one especially) still shows.
            pill.gameObject.AddComponent<CanvasGroup>().alpha = StandoffPillAlpha;
            var pillText = UiFactory.CreateText(pill.transform, "Text", string.Empty, StandoffPillFontSize, TextAlignmentOptions.Center, StandoffPillSize, bold: true, color: UiFactory.InkColor);
            UiFactory.Stretch(pillText.rectTransform);
            pillText.raycastTarget = false;

            var card = UiFactory.CreateRoundedImage(canvas, "Standoff", UiFactory.CardColor);
            UiFactory.Anchor(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, StandoffCardSize);
            var shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = UiFactory.ShadowColor;
            shadow.effectDistance = new Vector2(0f, -8f);
            var group = card.gameObject.AddComponent<CanvasGroup>();
            var title = UiFactory.CreateText(card.transform, "Title", string.Empty, StandoffTitleSize, TextAlignmentOptions.Center, StandoffTextSize, bold: true, color: UiFactory.InkColor);
            UiFactory.Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), StandoffTextSize);
            var body = UiFactory.CreateText(card.transform, "Body", string.Empty, StandoffBodySize, TextAlignmentOptions.Center, StandoffTextSize, color: UiFactory.InkColor);
            UiFactory.Anchor(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -160f), StandoffTextSize);

            var voteRow = UiFactory.CreateRect(card.transform, "VoteRow");
            UiFactory.Anchor(voteRow, new Vector2(0.5f, 0f), new Vector2(0f, StandoffButtonsY), new Vector2(StandoffCardSize.x, StandoffButtonSize.y));
            var agree = StandoffButton(voteRow, "Agree", "찬성", -0.5f, ButtonFontSize);
            var decline = StandoffButton(voteRow, "Decline", "반대", 0.5f, ButtonFontSize);

            var rockSprite = LoadWholeSprite(RpsArtFolder + "rps_rock.png");
            var scissorsSprite = LoadWholeSprite(RpsArtFolder + "rps_scissors.png");
            var paperSprite = LoadWholeSprite(RpsArtFolder + "rps_paper.png");

            var handRow = UiFactory.CreateRect(card.transform, "HandRow");
            UiFactory.Anchor(handRow, new Vector2(0.5f, 0f), new Vector2(0f, StandoffHandsY), new Vector2(StandoffCardSize.x, StandoffHandButtonSize.y));
            var scissors = HandButton(handRow, "Scissors", "가위", scissorsSprite, -1f);
            var rock = HandButton(handRow, "Rock", "바위", rockSprite, 0f);
            var paper = HandButton(handRow, "Paper", "보", paperSprite, 1f);

            var revealRow = UiFactory.CreateRect(card.transform, "RevealRow");
            UiFactory.Anchor(revealRow, new Vector2(0.5f, 0f), new Vector2(0f, StandoffHandsY + 10f), new Vector2(StandoffCardSize.x, StandoffRevealIconSize + StandoffRevealLabelSize.y));
            var leftIcon = RevealHand(revealRow, "Left", -0.5f, out var leftLabel);
            var rightIcon = RevealHand(revealRow, "Right", 0.5f, out var rightLabel);
            var vs = UiFactory.CreateText(revealRow, "Vs", "VS", StandoffTitleSize, TextAlignmentOptions.Center, new Vector2(160f, 80f), bold: true, color: UiFactory.InkColor);
            UiFactory.Anchor(vs.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, StandoffRevealLabelSize.y * 0.5f), new Vector2(160f, 80f));

            var hud = canvas.gameObject.AddComponent<StandoffHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("_match").objectReferenceValue = match;
            so.FindProperty("_countdown").objectReferenceValue = pill.gameObject;
            so.FindProperty("_countdownLabel").objectReferenceValue = pillText;
            so.FindProperty("_panel").objectReferenceValue = card.gameObject;
            so.FindProperty("_panelGroup").objectReferenceValue = group;
            so.FindProperty("_title").objectReferenceValue = title;
            so.FindProperty("_body").objectReferenceValue = body;
            so.FindProperty("_voteRow").objectReferenceValue = voteRow.gameObject;
            so.FindProperty("_agreeButton").objectReferenceValue = agree;
            so.FindProperty("_declineButton").objectReferenceValue = decline;
            so.FindProperty("_handRow").objectReferenceValue = handRow.gameObject;
            so.FindProperty("_rockButton").objectReferenceValue = rock;
            so.FindProperty("_scissorsButton").objectReferenceValue = scissors;
            so.FindProperty("_paperButton").objectReferenceValue = paper;
            so.FindProperty("_revealRow").objectReferenceValue = revealRow.gameObject;
            so.FindProperty("_revealLeftIcon").objectReferenceValue = leftIcon;
            so.FindProperty("_revealRightIcon").objectReferenceValue = rightIcon;
            so.FindProperty("_revealLeftLabel").objectReferenceValue = leftLabel;
            so.FindProperty("_revealRightLabel").objectReferenceValue = rightLabel;
            so.FindProperty("_rockSprite").objectReferenceValue = rockSprite;
            so.FindProperty("_scissorsSprite").objectReferenceValue = scissorsSprite;
            so.FindProperty("_paperSprite").objectReferenceValue = paperSprite;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Icon on top, name under it; the button's own label is moved down to make room.
        private static Button HandButton(Transform row, string name, string label, Sprite sprite, float slot)
        {
            var button = UiFactory.CreateButton(row, name, label, StandoffHandButtonSize, StandoffHandFontSize, out var text);
            float x = slot * (StandoffHandButtonSize.x + StandoffButtonSpacing);
            UiFactory.Anchor((RectTransform)button.transform, new Vector2(0.5f, 0.5f), new Vector2(x, 0f), StandoffHandButtonSize);
            var icon = AddIcon(button.transform, sprite, new Vector2(StandoffHandIconSize, StandoffHandIconSize));
            icon.rectTransform.anchoredPosition = new Vector2(0f, 18f);
            var textRect = text.rectTransform;
            textRect.anchorMin = new Vector2(0f, 0f);
            textRect.anchorMax = new Vector2(1f, 0f);
            textRect.pivot = new Vector2(0.5f, 0f);
            textRect.sizeDelta = new Vector2(0f, 44f);
            textRect.anchoredPosition = new Vector2(0f, 6f);
            return button;
        }

        // slot: horizontal position in reveal gaps from the row's center.
        private static Image RevealHand(Transform row, string name, float slot, out TextMeshProUGUI label)
        {
            var holder = UiFactory.CreateRect(row, name);
            var size = new Vector2(StandoffRevealLabelSize.x, StandoffRevealIconSize + StandoffRevealLabelSize.y);
            UiFactory.Anchor(holder, new Vector2(0.5f, 0.5f), new Vector2(slot * StandoffRevealGap, 0f), size);
            var icon = AddIcon(holder, null, new Vector2(StandoffRevealIconSize, StandoffRevealIconSize));
            icon.rectTransform.anchoredPosition = new Vector2(0f, StandoffRevealLabelSize.y * 0.5f);
            label = UiFactory.CreateText(holder, "Label", string.Empty, StandoffRevealLabelSizePt, TextAlignmentOptions.Center, StandoffRevealLabelSize, bold: true, color: UiFactory.InkColor);
            UiFactory.Anchor(label.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, StandoffRevealLabelSize);
            return icon;
        }

        // slot: horizontal position in button widths (plus spacing) from the row's center.
        private static Button StandoffButton(Transform row, string name, string label, float slot, float fontSize)
        {
            var button = UiFactory.CreateButton(row, name, label, StandoffButtonSize, fontSize);
            float x = slot * (StandoffButtonSize.x + StandoffButtonSpacing);
            UiFactory.Anchor((RectTransform)button.transform, new Vector2(0.5f, 0.5f), new Vector2(x, 0f), StandoffButtonSize);
            return button;
        }

        // ---- Augment popups ----

        private static readonly Vector2 PopupSize = new Vector2(280f, 64f);
        private const float PopupFontSize = 36f;

        private static void CreateAugmentPopups(Transform canvas, Camera camera)
        {
            var root = UiFactory.CreateRect(canvas, "AugmentPopups");
            UiFactory.Stretch(root);

            var pill = UiFactory.CreateRoundedImage(root, "PopupTemplate", Color.white);
            pill.raycastTarget = false;
            var rect = pill.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = PopupSize;
            var outline = pill.gameObject.AddComponent<Outline>();
            outline.effectColor = UiFactory.ButtonOutlineColor;
            outline.effectDistance = new Vector2(3f, 3f);
            var shadow = pill.gameObject.AddComponent<Shadow>();
            shadow.effectColor = UiFactory.ShadowColor;
            shadow.effectDistance = new Vector2(0f, -5f);
            pill.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var label = UiFactory.CreateText(pill.transform, "Label", string.Empty, PopupFontSize, TextAlignmentOptions.Center, PopupSize, bold: true, color: UiFactory.ButtonOutlineColor);
            UiFactory.Stretch(label.rectTransform);
            label.raycastTarget = false;
            pill.gameObject.SetActive(false);

            var hud = root.gameObject.AddComponent<AugmentPopupHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("_camera").objectReferenceValue = camera;
            so.FindProperty("_template").objectReferenceValue = rect;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- Tooltip ----

        private const float TooltipWidth = 480f;
        private const float TooltipFontSize = 30f;
        private const int TooltipPadding = 20;

        private static void CreateTooltip(Transform canvas)
        {
            var root = UiFactory.CreateRect(canvas, "Tooltip");
            UiFactory.Stretch(root);
            var box = UiFactory.CreateRoundedImage(root, "Box", Color.white);
            box.raycastTarget = false;
            var rect = box.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(TooltipWidth, 100f);
            var outline = box.gameObject.AddComponent<Outline>();
            outline.effectColor = UiFactory.ButtonOutlineColor;
            outline.effectDistance = new Vector2(2f, 2f);
            var shadow = box.gameObject.AddComponent<Shadow>();
            shadow.effectColor = UiFactory.ShadowColor;
            shadow.effectDistance = new Vector2(0f, -6f);

            // Width is fixed; height follows the wrapped text.
            var layout = box.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(TooltipPadding, TooltipPadding, TooltipPadding, TooltipPadding);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = box.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var text = UiFactory.CreateText(box.transform, "Text", string.Empty, TooltipFontSize, TextAlignmentOptions.TopLeft, new Vector2(TooltipWidth - TooltipPadding * 2, 60f), color: UiFactory.InkColor);
            text.raycastTarget = false;

            var view = root.gameObject.AddComponent<TooltipView>();
            var so = new SerializedObject(view);
            so.FindProperty("_box").objectReferenceValue = rect;
            so.FindProperty("_text").objectReferenceValue = text;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(SerializedObject so, string property, Object[] values)
        {
            var array = so.FindProperty(property);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
