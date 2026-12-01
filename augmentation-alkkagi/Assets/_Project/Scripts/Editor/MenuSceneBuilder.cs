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

        private const float TitleSize = 120f;
        private const float HeadingSize = 72f;
        private const float ButtonFontSize = 44f;
        private const float LabelFontSize = 40f;
        private const float PanelSpacing = 28f;
        private static readonly Vector2 ButtonSize = new Vector2(560f, 100f);
        private static readonly Vector2 TitleBox = new Vector2(1400f, 200f);
        private static readonly Vector2 HeadingBox = new Vector2(1200f, 120f);
        private static readonly Vector2 RowSize = new Vector2(560f, 60f);
        private static readonly Vector2 StatusBox = new Vector2(1200f, 70f);
        private const int RoomCodeMaxLength = 12;
        private static readonly Color Background = new Color(0.12f, 0.12f, 0.14f);

        [MenuItem("Alkkagi/Build Main Menu Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = SceneBuildUtil.OpenOrCreate(SceneBuildUtil.MainMenuScenePath);
            SceneBuildUtil.RemoveRoots(scene, GeneratedRoots);

            var canvas = UiFactory.CreateCanvas();
            UiFactory.CreateEventSystem();
            var root = canvas.transform;
            UiFactory.Stretch(UiFactory.CreateImage(root, "Background", Background).rectTransform);

            var backButtons = new List<Button>();

            var main = UiFactory.CreateColumnPanel(root, "MainPanel", PanelSpacing);
            UiFactory.CreateText(main, "Title", "증강 알까기", TitleSize, TextAlignmentOptions.Center, TitleBox, bold: true);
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
            var online = MenuButton(multiPanel, "OnlineButton", "온라인 (1대1)");
            backButtons.Add(MenuButton(multiPanel, "BackButton", "뒤로"));

            var nicknamePanel = UiFactory.CreateColumnPanel(root, "NicknamePanel", PanelSpacing);
            Heading(nicknamePanel, "닉네임");
            UiFactory.CreateText(nicknamePanel, "Hint", "멀티플레이에서 다른 사람에게 보이는 이름이에요.", LabelFontSize, TextAlignmentOptions.Center, StatusBox);
            var nicknameInput = NicknameField(nicknamePanel, "NicknameInput", ButtonSize, ButtonFontSize);
            var nicknameConfirm = MenuButton(nicknamePanel, "ConfirmButton", "확인");
            var nicknameStatus = UiFactory.CreateText(nicknamePanel, "Status", string.Empty, LabelFontSize, TextAlignmentOptions.Center, StatusBox);
            backButtons.Add(MenuButton(nicknamePanel, "BackButton", "뒤로"));

            var settingsPanel = UiFactory.CreateColumnPanel(root, "SettingsPanel", PanelSpacing);
            Heading(settingsPanel, "설정");
            UiFactory.CreateText(settingsPanel, "NicknameLabel", "닉네임", LabelFontSize, TextAlignmentOptions.MidlineLeft, RowSize);
            var settingsNickname = NicknameField(settingsPanel, "SettingsNickname", new Vector2(RowSize.x, ButtonSize.y * 0.8f), LabelFontSize);
            UiFactory.CreateText(settingsPanel, "SfxLabel", "효과음 볼륨", LabelFontSize, TextAlignmentOptions.MidlineLeft, RowSize);
            var sfx = UiFactory.CreateSlider(settingsPanel, "SfxVolume", new Vector2(RowSize.x, 40f));
            var shake = UiFactory.CreateToggle(settingsPanel, "ScreenShake", "화면 흔들림", RowSize, LabelFontSize);
            var hitStop = UiFactory.CreateToggle(settingsPanel, "HitStop", "타격 정지 효과", RowSize, LabelFontSize);
            backButtons.Add(MenuButton(settingsPanel, "BackButton", "뒤로"));

            var onlinePanel = UiFactory.CreateColumnPanel(root, "OnlinePanel", PanelSpacing);
            Heading(onlinePanel, "온라인");
            var host = MenuButton(onlinePanel, "HostButton", "방 만들기");
            var code = UiFactory.CreateInputField(onlinePanel, "RoomCode", "방 코드 입력", ButtonSize, ButtonFontSize);
            code.characterLimit = RoomCodeMaxLength;
            code.characterValidation = TMP_InputField.CharacterValidation.Alphanumeric;
            var join = MenuButton(onlinePanel, "JoinButton", "코드로 참가");
            var status = UiFactory.CreateText(onlinePanel, "Status", string.Empty, LabelFontSize, TextAlignmentOptions.Center, StatusBox);
            backButtons.Add(MenuButton(onlinePanel, "BackButton", "뒤로"));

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
            Set(so, "_screenShakeToggle", shake);
            Set(so, "_hitStopToggle", hitStop);
            var backs = so.FindProperty("_backButtons");
            backs.arraySize = backButtons.Count;
            for (int i = 0; i < backButtons.Count; i++) backs.GetArrayElementAtIndex(i).objectReferenceValue = backButtons[i];
            so.ApplyModifiedPropertiesWithoutUndo();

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
            UiFactory.CreateText(parent, "Heading", text, HeadingSize, TextAlignmentOptions.Center, HeadingBox, bold: true);

        private static void Set(SerializedObject so, string property, Object value) =>
            so.FindProperty(property).objectReferenceValue = value;
    }
}
