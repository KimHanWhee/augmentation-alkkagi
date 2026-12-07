using System.Collections.Generic;
using Alkkagi.Core;
using Alkkagi.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Alkkagi.Editor
{
    /// <summary>Builds the MainMenu scene (docs/GDD.md §2.1) from code.</summary>
    public static class MenuSceneBuilder
    {
        private static readonly string[] GeneratedRoots = { "Canvas", "EventSystem" };

        private const string BackgroundPath = "Assets/_Project/Art/UI/menu_background.png";
        private const string LogoPath = "Assets/_Project/Art/UI/title_logo.png";
        private static readonly Vector2 LogoSize = new Vector2(860f, 430f);
        private const float HeadingSize = 72f;
        private const float ButtonFontSize = 44f;
        private const float LabelFontSize = 40f;
        private const float PanelSpacing = 28f;
        private static readonly Vector2 ButtonSize = new Vector2(560f, 100f);
        private static readonly Vector2 HeadingBox = new Vector2(1200f, 120f);
        private static readonly Vector2 RowSize = new Vector2(560f, 60f);
        private static readonly Vector2 StatusBox = new Vector2(1200f, 70f);
        private const int RoomCodeMaxLength = 12;
        // White cards behind sub-menus keep navy text readable on the sky background.
        private static readonly Vector2 SmallCard = new Vector2(760f, 0f);
        private static readonly Vector2 WideCard = new Vector2(1320f, 0f);
        private const float CardPadding = 70f;

        [MenuItem("Alkkagi/Build Main Menu Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = SceneBuildUtil.OpenOrCreate(SceneBuildUtil.MainMenuScenePath);
            SceneBuildUtil.RemoveRoots(scene, GeneratedRoots);

            var canvas = UiFactory.CreateCanvas();
            UiFactory.CreateEventSystem();
            var root = canvas.transform;
            CreateBackground(root);

            var backButtons = new List<Button>();

            var main = UiFactory.CreateColumnPanel(root, "MainPanel", PanelSpacing);
            var logo = UiFactory.CreateImage(main, "Logo", Color.white);
            logo.sprite = UiFactory.LoadSprite(LogoPath);
            logo.preserveAspect = true;
            logo.raycastTarget = false;
            logo.rectTransform.sizeDelta = LogoSize;
            var single = MenuButton(main, "SingleButton", "싱글플레이");
            var multi = MenuButton(main, "MultiButton", "멀티플레이");
            var settings = MenuButton(main, "SettingsButton", "설정");
            var quit = MenuButton(main, "QuitButton", "게임 종료");

            var singlePanel = UiFactory.CreateColumnPanel(root, "SinglePanel", PanelSpacing);
            Heading(singlePanel, "봇 난이도");
            var easy = MenuButton(singlePanel, "EasyButton", "쉬움");
            var normal = MenuButton(singlePanel, "NormalButton", "보통");
            var hard = MenuButton(singlePanel, "HardButton", "어려움");
            backButtons.Add(MenuButton(singlePanel, "BackButton", "뒤로"));

            var multiPanel = UiFactory.CreateColumnPanel(root, "MultiPanel", PanelSpacing);
            Heading(multiPanel, "멀티플레이");
            var sameDevice = MenuButton(multiPanel, "SameDeviceButton", "같은 기기 (1대1)");
            var online = MenuButton(multiPanel, "OnlineButton", "온라인");
            backButtons.Add(MenuButton(multiPanel, "BackButton", "뒤로"));

            var nicknamePanel = UiFactory.CreateColumnPanel(root, "NicknamePanel", PanelSpacing);
            Heading(nicknamePanel, "닉네임");
            Label(nicknamePanel, "Hint", "멀티플레이에서 다른 사람에게 보이는 이름이에요.", TextAlignmentOptions.Center, StatusBox);
            var nicknameInput = NicknameField(nicknamePanel, "NicknameInput", ButtonSize, ButtonFontSize);
            var nicknameConfirm = MenuButton(nicknamePanel, "ConfirmButton", "확인");
            var nicknameStatus = Label(nicknamePanel, "Status", string.Empty, TextAlignmentOptions.Center, StatusBox);
            backButtons.Add(MenuButton(nicknamePanel, "BackButton", "뒤로"));

            var settingsPanel = UiFactory.CreateColumnPanel(root, "SettingsPanel", PanelSpacing);
            Heading(settingsPanel, "설정");
            Label(settingsPanel, "NicknameLabel", "닉네임", TextAlignmentOptions.MidlineLeft, RowSize);
            var settingsNickname = NicknameField(settingsPanel, "SettingsNickname", new Vector2(RowSize.x, ButtonSize.y * 0.8f), LabelFontSize);
            Label(settingsPanel, "SfxLabel", "효과음 볼륨", TextAlignmentOptions.MidlineLeft, RowSize);
            var sfx = UiFactory.CreateSlider(settingsPanel, "SfxVolume", new Vector2(RowSize.x, 40f));
            Label(settingsPanel, "BgmLabel", "배경음 볼륨", TextAlignmentOptions.MidlineLeft, RowSize);
            var bgm = UiFactory.CreateSlider(settingsPanel, "BgmVolume", new Vector2(RowSize.x, 40f));
            var shake = UiFactory.CreateToggle(settingsPanel, "ScreenShake", "화면 흔들림", RowSize, LabelFontSize, UiFactory.InkColor);
            var hitStop = UiFactory.CreateToggle(settingsPanel, "HitStop", "타격 정지 효과", RowSize, LabelFontSize, UiFactory.InkColor);
            backButtons.Add(MenuButton(settingsPanel, "BackButton", "뒤로"));

            var onlinePanel = UiFactory.CreateColumnPanel(root, "OnlinePanel", PanelSpacing);
            Heading(onlinePanel, "온라인");
            var host = MenuButton(onlinePanel, "HostButton", "방 만들기");
            var code = UiFactory.CreateInputField(onlinePanel, "RoomCode", "방 코드 입력", ButtonSize, ButtonFontSize);
            code.characterLimit = RoomCodeMaxLength;
            code.characterValidation = TMP_InputField.CharacterValidation.Alphanumeric;
            var join = MenuButton(onlinePanel, "JoinButton", "코드로 참가");
            var status = Label(onlinePanel, "Status", string.Empty, TextAlignmentOptions.Center, StatusBox);
            backButtons.Add(MenuButton(onlinePanel, "BackButton", "뒤로"));

            foreach (var panel in new[] { singlePanel, multiPanel, settingsPanel })
                AddCard(panel, SmallCard);
            foreach (var panel in new[] { nicknamePanel, onlinePanel })
                AddCard(panel, WideCard);

            var controller = canvas.gameObject.AddComponent<MainMenuController>();
            var so = new SerializedObject(controller);
            Set(so, "_mainPanel", main.gameObject);
            Set(so, "_singlePanel", singlePanel.gameObject);
            Set(so, "_multiPanel", multiPanel.gameObject);
            Set(so, "_settingsPanel", settingsPanel.gameObject);
            Set(so, "_onlinePanel", onlinePanel.gameObject);
            Set(so, "_nicknamePanel", nicknamePanel.gameObject);
            Set(so, "_nicknameInput", nicknameInput);
            Set(so, "_nicknameConfirmButton", nicknameConfirm);
            Set(so, "_nicknameStatus", nicknameStatus);
            Set(so, "_settingsNicknameInput", settingsNickname);
            Set(so, "_hostButton", host);
            Set(so, "_roomCodeInput", code);
            Set(so, "_joinButton", join);
            Set(so, "_onlineStatus", status);
            Set(so, "_singleButton", single);
            Set(so, "_multiButton", multi);
            Set(so, "_settingsButton", settings);
            Set(so, "_quitButton", quit);
            Set(so, "_easyButton", easy);
            Set(so, "_normalButton", normal);
            Set(so, "_hardButton", hard);
            Set(so, "_sameDeviceButton", sameDevice);
            Set(so, "_onlineButton", online);
            Set(so, "_sfxVolumeSlider", sfx);
            Set(so, "_bgmVolumeSlider", bgm);
            Set(so, "_screenShakeToggle", shake);
            Set(so, "_hitStopToggle", hitStop);
            var backs = so.FindProperty("_backButtons");
            backs.arraySize = backButtons.Count;
            for (int i = 0; i < backButtons.Count; i++) backs.GetArrayElementAtIndex(i).objectReferenceValue = backButtons[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            var music = canvas.gameObject.AddComponent<Alkkagi.Gameplay.Audio.SceneMusic>();
            var musicSo = new SerializedObject(music);
            Set(musicSo, "_library", MusicLibraryBuilder.LoadOrCreate());
            musicSo.FindProperty("_cue").enumValueIndex = (int)MusicCue.Title;
            musicSo.ApplyModifiedPropertiesWithoutUndo();

            SceneBuildUtil.Save(scene);
            Debug.Log("[SceneBuilder] Built main menu.");
        }

        private static Button MenuButton(Transform parent, string name, string label) =>
            UiFactory.CreateButton(parent, name, label, ButtonSize, ButtonFontSize);

        private static TMP_InputField NicknameField(Transform parent, string name, Vector2 size, float fontSize)
        {
            var input = UiFactory.CreateInputField(parent, name, "닉네임 입력", size, fontSize);
            input.characterLimit = PlayerName.MaxLength;
            return input;
        }

        private static void Heading(Transform parent, string text) =>
            UiFactory.CreateText(parent, "Heading", text, HeadingSize, TextAlignmentOptions.Center, HeadingBox, bold: true, color: UiFactory.InkColor);

        private static TextMeshProUGUI Label(Transform parent, string name, string text, TextAlignmentOptions alignment, Vector2 box) =>
            UiFactory.CreateText(parent, name, text, LabelFontSize, alignment, box, color: UiFactory.InkColor);

        /// <summary>Full-screen illustration that fills any aspect ratio by cropping the edges.</summary>
        private static void CreateBackground(Transform root)
        {
            var area = UiFactory.CreateRect(root, "Background");
            UiFactory.Stretch(area);
            // Clip so the envelope-fitted image never spills past the screen.
            area.gameObject.AddComponent<RectMask2D>();
            var image = UiFactory.CreateImage(area, "Image", Color.white);
            image.sprite = UiFactory.LoadSprite(BackgroundPath);
            image.raycastTarget = false;
            var fitter = image.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = image.sprite.rect.width / image.sprite.rect.height;
        }

        /// <summary>White rounded card behind a column panel, sized to the children already added.</summary>
        private static void AddCard(RectTransform panel, Vector2 size)
        {
            var layout = panel.GetComponent<VerticalLayoutGroup>();
            float height = CardPadding * 2f;
            for (int i = 0; i < panel.childCount; i++)
            {
                height += ((RectTransform)panel.GetChild(i)).sizeDelta.y;
                if (i > 0) height += layout.spacing;
            }

            var card = UiFactory.CreateRoundedImage(panel, "Card", UiFactory.CardColor);
            card.raycastTarget = false;
            card.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            card.transform.SetAsFirstSibling();
            UiFactory.Anchor(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size.x, height));
            var shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = UiFactory.ShadowColor;
            shadow.effectDistance = new Vector2(0f, -10f);
        }

        private static void Set(SerializedObject so, string property, Object value) =>
            so.FindProperty(property).objectReferenceValue = value;
    }
}
