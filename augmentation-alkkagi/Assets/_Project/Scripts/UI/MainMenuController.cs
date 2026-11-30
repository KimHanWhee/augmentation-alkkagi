using Alkkagi.Core.Bot;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Settings;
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
        [Tooltip("Disabled until online play lands in M4.")]
        [SerializeField] private Button _onlineButton;

        [Header("Settings")]
        [SerializeField] private Slider _sfxVolumeSlider;
        [SerializeField] private Toggle _screenShakeToggle;
        [SerializeField] private Toggle _hitStopToggle;

        [Header("Back buttons")]
        [SerializeField] private Button[] _backButtons;

        private void Awake()
        {
            _singleButton.onClick.AddListener(() => Show(_singlePanel));
            _multiButton.onClick.AddListener(() => Show(_multiPanel));
            _settingsButton.onClick.AddListener(OpenSettings);
            _quitButton.onClick.AddListener(Quit);
            // A browser page cannot close itself, so quitting only makes sense on desktop builds.
            _quitButton.gameObject.SetActive(Application.platform != RuntimePlatform.WebGLPlayer);

            _easyButton.onClick.AddListener(() => StartBotMatch(BotDifficulty.Easy));
            _normalButton.onClick.AddListener(() => StartBotMatch(BotDifficulty.Normal));
            _hardButton.onClick.AddListener(() => StartBotMatch(BotDifficulty.Hard));

            _sameDeviceButton.onClick.AddListener(StartSameDeviceMatch);
            _onlineButton.interactable = false;

            _sfxVolumeSlider.onValueChanged.AddListener(v => GameSettings.SfxVolume = v);
            _screenShakeToggle.onValueChanged.AddListener(v => GameSettings.ScreenShake = v);
            _hitStopToggle.onValueChanged.AddListener(v => GameSettings.HitStop = v);

            foreach (var back in _backButtons) back.onClick.AddListener(() => Show(_mainPanel));

            Show(_mainPanel);
        }

        private void OpenSettings()
        {
            // Without notify, so loading saved values doesn't write them straight back.
            _sfxVolumeSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
            _screenShakeToggle.SetIsOnWithoutNotify(GameSettings.ScreenShake);
            _hitStopToggle.SetIsOnWithoutNotify(GameSettings.HitStop);
            Show(_settingsPanel);
        }

        private void Show(GameObject panel)
        {
            _mainPanel.SetActive(panel == _mainPanel);
            _singlePanel.SetActive(panel == _singlePanel);
            _multiPanel.SetActive(panel == _multiPanel);
            _settingsPanel.SetActive(panel == _settingsPanel);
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
