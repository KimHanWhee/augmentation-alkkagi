using Alkkagi.Core.Bot;
using System;
using Alkkagi.Core;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Online;
using Alkkagi.Gameplay.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>Main menu with sub-panels for single play, multiplayer, and settings (docs/GDD.md §2.1).</summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject _mainPanel;
        [SerializeField] private GameObject _singlePanel;
        [SerializeField] private GameObject _multiPanel;
        [SerializeField] private GameObject _settingsPanel;
        [SerializeField] private GameObject _onlinePanel;
        [SerializeField] private GameObject _nicknamePanel;

        [Header("Main")]
        [SerializeField] private Button _singleButton;
        [SerializeField] private Button _multiButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _quitButton;

        [Header("Single")]
        [SerializeField] private Button _easyButton;
        [SerializeField] private Button _normalButton;
        [SerializeField] private Button _hardButton;

        [Header("Multi")]
        [SerializeField] private Button _sameDeviceButton;
        [SerializeField] private Button _onlineButton;

        [Header("Online")]
        [SerializeField] private Button _hostButton;
        [SerializeField] private TMP_InputField _roomCodeInput;
        [SerializeField] private Button _joinButton;
        [SerializeField] private TMP_Text _onlineStatus;

        [Header("Nickname")]
        [SerializeField] private TMP_InputField _nicknameInput;
        [SerializeField] private Button _nicknameConfirmButton;
        [SerializeField] private TMP_Text _nicknameStatus;

        [Header("Settings")]
        [SerializeField] private TMP_InputField _settingsNicknameInput;
        [SerializeField] private Slider _sfxVolumeSlider;
        [SerializeField] private Slider _bgmVolumeSlider;
        [SerializeField] private Toggle _screenShakeToggle;
        [SerializeField] private Toggle _hitStopToggle;

        [Header("Back buttons")]
        [SerializeField] private Button[] _backButtons;

        private void Awake()
        {
            _singleButton.onClick.AddListener(() => Show(_singlePanel));
            _multiButton.onClick.AddListener(OpenMultiplayer);
            _nicknameConfirmButton.onClick.AddListener(ConfirmNickname);
            _nicknameInput.onSubmit.AddListener(_ => ConfirmNickname());
            _settingsNicknameInput.onEndEdit.AddListener(SaveSettingsNickname);
            _settingsButton.onClick.AddListener(OpenSettings);
            _quitButton.onClick.AddListener(Quit);
            // A browser page cannot close itself, so quitting only makes sense on desktop builds.
            _quitButton.gameObject.SetActive(Application.platform != RuntimePlatform.WebGLPlayer);

            _easyButton.onClick.AddListener(() => StartBotMatch(BotDifficulty.Easy));
            _normalButton.onClick.AddListener(() => StartBotMatch(BotDifficulty.Normal));
            _hardButton.onClick.AddListener(() => StartBotMatch(BotDifficulty.Hard));

            _sameDeviceButton.onClick.AddListener(StartSameDeviceMatch);
            // No registered service (e.g. a build without Bootstrap) means no online play.
            _onlineButton.interactable = OnlineServices.Sessions != null;
            _onlineButton.onClick.AddListener(OpenOnline);
            _hostButton.onClick.AddListener(HostOnline);
            _joinButton.onClick.AddListener(JoinOnline);

            _sfxVolumeSlider.onValueChanged.AddListener(v => GameSettings.SfxVolume = v);
            _bgmVolumeSlider.onValueChanged.AddListener(v => GameSettings.BgmVolume = v);
            _screenShakeToggle.onValueChanged.AddListener(v => GameSettings.ScreenShake = v);
            _hitStopToggle.onValueChanged.AddListener(v => GameSettings.HitStop = v);

            foreach (var back in _backButtons) back.onClick.AddListener(() => Show(_mainPanel));

            Show(_mainPanel);
        }

        private void OpenSettings()
        {
            // Without notify, so loading saved values doesn't write them straight back.
            _sfxVolumeSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
            _bgmVolumeSlider.SetValueWithoutNotify(GameSettings.BgmVolume);
            _screenShakeToggle.SetIsOnWithoutNotify(GameSettings.ScreenShake);
            _hitStopToggle.SetIsOnWithoutNotify(GameSettings.HitStop);
            _settingsNicknameInput.SetTextWithoutNotify(GameSettings.Nickname);
            Show(_settingsPanel);
        }

        private void Show(GameObject panel)
        {
            _mainPanel.SetActive(panel == _mainPanel);
            _singlePanel.SetActive(panel == _singlePanel);
            _multiPanel.SetActive(panel == _multiPanel);
            _settingsPanel.SetActive(panel == _settingsPanel);
            _onlinePanel.SetActive(panel == _onlinePanel);
            _nicknamePanel.SetActive(panel == _nicknamePanel);
        }

        // docs/GDD.md §2.2: multiplayer asks for a name once, then uses it everywhere.
        private void OpenMultiplayer()
        {
            if (GameSettings.HasNickname)
            {
                Show(_multiPanel);
                return;
            }
            _nicknameInput.SetTextWithoutNotify(string.Empty);
            _nicknameStatus.text = string.Empty;
            Show(_nicknamePanel);
        }

        private void ConfirmNickname()
        {
            if (!GameSettings.TrySetNickname(_nicknameInput.text))
            {
                _nicknameStatus.text = $"1~{PlayerName.MaxLength}자로 입력해 주세요.";
                return;
            }
            Show(_multiPanel);
        }

        private void SaveSettingsNickname(string text)
        {
            // An invalid edit just snaps back to the saved name.
            if (!GameSettings.TrySetNickname(text)) _settingsNicknameInput.SetTextWithoutNotify(GameSettings.Nickname);
        }

        private void OpenOnline()
        {
            _onlineStatus.text = string.Empty;
            SetOnlineBusy(false);
            Show(_onlinePanel);
        }

        private async void HostOnline()
        {
            SetOnlineBusy(true);
            _onlineStatus.text = "방을 만드는 중…";
            try
            {
                await OnlineServices.Sessions.HostAsync();
                StartOnlineMatch();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MainMenu] Host failed: {e}");
                _onlineStatus.text = "방을 만들지 못했어요. 인터넷 연결을 확인해 주세요.";
                SetOnlineBusy(false);
            }
        }

        private async void JoinOnline()
        {
            string code = _roomCodeInput.text.Trim();
            if (code.Length == 0)
            {
                _onlineStatus.text = "방 코드를 입력해 주세요.";
                return;
            }

            SetOnlineBusy(true);
            _onlineStatus.text = "참가하는 중…";
            try
            {
                await OnlineServices.Sessions.JoinAsync(code);
                StartOnlineMatch();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MainMenu] Join failed: {e}");
                _onlineStatus.text = "참가하지 못했어요. 방 코드를 확인해 주세요.";
                SetOnlineBusy(false);
            }
        }

        private void SetOnlineBusy(bool busy)
        {
            _hostButton.interactable = !busy;
            _joinButton.interactable = !busy;
            _roomCodeInput.interactable = !busy;
            foreach (var back in _backButtons) back.interactable = !busy;
        }

        private static void StartOnlineMatch()
        {
            MatchLaunch.Online();
            SceneManager.LoadScene(SceneNames.Match);
        }

        private static void StartBotMatch(BotDifficulty difficulty)
        {
            MatchLaunch.VsBot(difficulty);
            SceneManager.LoadScene(SceneNames.Match);
        }

        private static void StartSameDeviceMatch()
        {
            MatchLaunch.SameDevice();
            SceneManager.LoadScene(SceneNames.Match);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
