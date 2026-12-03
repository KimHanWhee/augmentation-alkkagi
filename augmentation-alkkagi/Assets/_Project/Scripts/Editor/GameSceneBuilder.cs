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
        private const int LineSortingOrder = 10;
        private const float PullLineWidth = 0.04f;
        private const float AimLineWidth = 0.08f;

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
            matchSo.FindProperty("_gameConfig").objectReferenceValue = gameConfig;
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

            var canvas = CreateHud(match, gameConfig);
            // Sibling order is draw order: panels and skills under the pick overlay, menus above, tooltip on top.
            CreatePlayerPanels(canvas.transform, match, gameConfig);
            CreateSkillBar(canvas.transform, match);
            CreateAugmentHud(canvas.transform, match);
            CreateAugmentPopups(canvas.transform, Camera.main);
            CreateInGameMenu(canvas.transform, match);
            // Covers the HUD while it is open.
            CreateWaitingRoom(canvas.transform, match, gameConfig);
            CreateTooltip(canvas.transform);
        }

        private static readonly Color WaitingRoomBackground = new Color(0.1f, 0.1f, 0.12f, 1f);
        private const float RoomTitleSize = 72f;
        private const float RoomHeadingSize = 48f;
        private const float RoomTextSize = 40f;
        private static readonly Vector2 RoomColumnSize = new Vector2(760f, 80f);
        private static readonly Vector2 ArrowSize = new Vector2(80f, 72f);
        private static readonly Vector2 AugmentToggleSize = new Vector2(240f, 50f);
        private static readonly Vector2 RoomActionSize = new Vector2(360f, 96f);
        private static readonly Vector2 CopyButtonSize = new Vector2(150f, 64f);
        // Just right of the centered "방 코드  XXXXXX" text.
        private const float CopyButtonX = 330f;
        private const float LeftColumnX = -440f;
        private const float RightColumnX = 400f;

        private static void CreateWaitingRoom(Transform canvas, MatchController match, GameConfig gameConfig)
        {
            var panel = UiFactory.CreateImage(canvas, "WaitingRoom", WaitingRoomBackground);
            UiFactory.Stretch(panel.rectTransform);
            // Clip the cover-fitted illustration to the screen.
            panel.gameObject.AddComponent<RectMask2D>();
            var root = panel.transform;
            var art = UiFactory.CreateImage(root, "Art", Color.white);
            art.sprite = UiFactory.LoadSprite(MenuBackgroundPath);
            art.raycastTarget = false;
            var fitter = art.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = art.sprite.rect.width / art.sprite.rect.height;
            // Header spans 20-210px from the top; the column cards start 240px from the top, so nothing overlaps.
            RoomCard(root, "HeaderCard", new Vector2(0f, -115f), new Vector2(1000f, 190f), top: true);
            RoomCard(root, "PlayersCard", new Vector2(LeftColumnX, 100f), new Vector2(RoomColumnSize.x + 60f, 400f), top: false);
            // Taller than the players card: three settings rows plus a 13-augment grid (5 rows of 3).
            RoomCard(root, "SettingsCard", new Vector2(RightColumnX, -5f), new Vector2(RoomColumnSize.x + 60f, 640f), top: false);
            RoomCard(root, "StatusCard", new Vector2(0f, -365f), new Vector2(1440f, 80f), top: false);

            var title = UiFactory.CreateText(root, "Title", "대기방", RoomTitleSize, TextAlignmentOptions.Center, new Vector2(800f, 100f), bold: true, color: UiFactory.InkColor);
            UiFactory.Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(800f, 100f));
            var code = UiFactory.CreateText(root, "Code", string.Empty, RoomHeadingSize, TextAlignmentOptions.Center, new Vector2(800f, 70f), bold: true, color: UiFactory.InkColor);
            UiFactory.Anchor(code.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(800f, 70f));
            var copy = UiFactory.CreateButton(root, "CopyCodeButton", "복사", CopyButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)copy.transform, new Vector2(0.5f, 1f), new Vector2(CopyButtonX, -143f), CopyButtonSize);

            // Left: players.
            RoomText(root, "PlayersHeading", "참가자", RoomHeadingSize, new Vector2(LeftColumnX, 260f), RoomColumnSize, bold: true);
            var players = RoomText(root, "Players", string.Empty, RoomTextSize, new Vector2(LeftColumnX, 80f), new Vector2(RoomColumnSize.x, 280f), bold: false);
            players.alignment = TextAlignmentOptions.TopLeft;

            // Right: settings.
            RoomText(root, "SettingsHeading", "설정", RoomHeadingSize, new Vector2(RightColumnX, 270f), RoomColumnSize, bold: true);
            var turn = SettingRow(root, "Turn", "턴 시간제한", 200f, out var turnPrev, out var turnNext);
            var pick = SettingRow(root, "Pick", "증강 선택 시간", 125f, out var pickPrev, out var pickNext);
            var hideToggleSize = new Vector2(RoomColumnSize.x, 56f);
            var hideAugments = UiFactory.CreateToggle(root, "HideAugments", "증강 비공개 (서로의 증강 숨기기)", hideToggleSize, RoomTextSize * 0.85f, UiFactory.InkColor);
            UiFactory.Anchor((RectTransform)hideAugments.transform, new Vector2(0.5f, 0.5f), new Vector2(RightColumnX, 55f), hideToggleSize);
            RoomText(root, "AugmentsHeading", "나올 증강", RoomHeadingSize, new Vector2(RightColumnX, -5f), RoomColumnSize, bold: true);

            var grid = UiFactory.CreateRect(root, "Augments");
            UiFactory.Anchor(grid, new Vector2(0.5f, 0.5f), new Vector2(RightColumnX, -185f), new Vector2(RoomColumnSize.x, 282f));
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = AugmentToggleSize;
            layout.spacing = new Vector2(12f, 8f);
            layout.childAlignment = TextAnchor.UpperLeft;
            var template = UiFactory.CreateToggle(grid, "AugmentTemplate", string.Empty, AugmentToggleSize, RoomTextSize * 0.8f, UiFactory.InkColor);
            // Some augment names are a whole sentence; shrink them into the cell.
            var templateLabel = template.GetComponentInChildren<TextMeshProUGUI>();
            templateLabel.enableAutoSizing = true;
            templateLabel.fontSizeMin = RoomTextSize * 0.4f;
            templateLabel.fontSizeMax = RoomTextSize * 0.8f;
            template.gameObject.SetActive(false);

            // Bottom: status and actions.
            var status = RoomText(root, "Status", string.Empty, RoomTextSize, new Vector2(0f, -365f), new Vector2(1400f, 70f), bold: false);
            var ready = UiFactory.CreateButton(root, "ReadyButton", "준비", RoomActionSize, ButtonFontSize, out var readyLabel);
            UiFactory.Anchor((RectTransform)ready.transform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), RoomActionSize);
            var start = UiFactory.CreateButton(root, "StartButton", "시작", RoomActionSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)start.transform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), RoomActionSize);
            // Left column, under the players: board size.
            RoomCard(root, "BoardCard", new Vector2(LeftColumnX, -200f), new Vector2(RoomColumnSize.x + 60f, 130f), top: false);
            var board = SettingRow(root, "Board", "판 크기", -200f, out var boardPrev, out var boardNext, LeftColumnX);

            var leave = UiFactory.CreateButton(root, "LeaveButton", "나가기", ExitButtonSize, ButtonFontSize);
            UiFactory.Anchor((RectTransform)leave.transform, new Vector2(0f, 1f), new Vector2(24f, -24f), ExitButtonSize);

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
            so.FindProperty("_augmentToggleTemplate").objectReferenceValue = template;
            so.FindProperty("_hideAugmentsToggle").objectReferenceValue = hideAugments;
            so.FindProperty("_boardValueText").objectReferenceValue = board;
            so.FindProperty("_boardPrevButton").objectReferenceValue = boardPrev;
            so.FindProperty("_boardNextButton").objectReferenceValue = boardNext;
            so.FindProperty("_readyButton").objectReferenceValue = ready;
            so.FindProperty("_readyLabel").objectReferenceValue = readyLabel;
            so.FindProperty("_startButton").objectReferenceValue = start;
            so.FindProperty("_leaveButton").objectReferenceValue = leave;
            so.FindProperty("_statusText").objectReferenceValue = status;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void RoomCard(Transform parent, string name, Vector2 position, Vector2 size, bool top)
        {
            var card = UiFactory.CreateRoundedImage(parent, name, UiFactory.CardColor);
            card.raycastTarget = false;
            UiFactory.Anchor(card.rectTransform, top ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0.5f), position, size);
            // Anchor() pivots on the anchor; the header card hangs from the top edge, centered on its position.
            if (top) card.rectTransform.pivot = new Vector2(0.5f, 0.5f);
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
        private static readonly Vector2 PlayerPanelSize = new Vector2(440f, 600f);
        private const float PanelMargin = 40f;
        private const float PanelPadding = 22f;
        private static readonly Vector2 PanelStoneSize = new Vector2(72f, 72f);
        private const float PanelNameSize = 40f;
        private const float PanelWinsSize = 40f;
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
                var nameSize = new Vector2(PlayerPanelSize.x - textLeft - PanelPadding, PanelStoneSize.y);
                var name = UiFactory.CreateText(card.transform, "Name", string.Empty, PanelNameSize, TextAlignmentOptions.MidlineLeft, nameSize, bold: true, color: UiFactory.InkColor);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.overflowMode = TextOverflowModes.Ellipsis;
                UiFactory.Anchor(name.rectTransform, new Vector2(0f, 1f), new Vector2(textLeft, -PanelPadding), nameSize);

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

        // ---- In-game menu and end vote ----

        private static readonly Vector2 MenuOpenButtonSize = new Vector2(160f, 72f);
        private static readonly Vector2 MenuCardSize = new Vector2(760f, 860f);
        private static readonly Vector2 MenuRowSize = new Vector2(560f, 60f);
        private static readonly Vector2 MenuButtonSize = new Vector2(560f, 96f);
        private const float MenuSpacing = 24f;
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
