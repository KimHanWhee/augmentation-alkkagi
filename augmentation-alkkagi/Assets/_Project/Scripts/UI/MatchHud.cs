using Alkkagi.Core;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Config;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>Match HUD: score, whose turn, lobby and round/match banners, and a way back to the menu.</summary>
    public sealed class MatchHud : MonoBehaviour
    {
        [SerializeField] private MatchController _match;
        [SerializeField] private GameConfig _gameConfig;
        [SerializeField] private TMP_Text _scoreText;
        [SerializeField] private TMP_Text _turnText;
        [Tooltip("Pill behind the turn text, tinted with the current player's color.")]
        [SerializeField] private Image _turnBadge;
        [Tooltip("Turn text color on a light player color; white is used on a dark one.")]
        [SerializeField] private Color _darkTextColor = new Color(0.12f, 0.17f, 0.32f);
        [SerializeField] private GameObject _banner;
        [SerializeField] private TMP_Text _bannerText;
        [SerializeField] private Button _bannerButton;
        [SerializeField] private TMP_Text _bannerButtonText;
        [Tooltip("Shown on the banner after the match ends.")]
        [SerializeField] private Button _menuButton;
        [Tooltip("Always visible: leave the match.")]
        [SerializeField] private Button _exitButton;

        // Online: this side pressed ready and waits for the other one. Cleared when the view moves on.
        private bool _waitingForOpponent;
        private MatchView _lastView;
        private int _shownSeconds = -1;
        // Built side by side; a lone button moves to the middle.
        private Vector2 _bannerButtonPos;
        private Vector2 _menuButtonPos;

        private static bool IsOnline => MatchLaunch.Mode == MatchMode.Online;

        private void Awake()
        {
            _bannerButtonPos = ((RectTransform)_bannerButton.transform).anchoredPosition;
            _menuButtonPos = ((RectTransform)_menuButton.transform).anchoredPosition;
        }

        private void OnEnable()
        {
            _match.StateChanged += Refresh;
            _bannerButton.onClick.AddListener(PressReady);
            _menuButton.onClick.AddListener(GoToMenu);
            _exitButton.onClick.AddListener(GoToMenu);
            Refresh();
        }

        private void OnDisable()
        {
            _match.StateChanged -= Refresh;
            _bannerButton.onClick.RemoveListener(PressReady);
            _menuButton.onClick.RemoveListener(GoToMenu);
            _exitButton.onClick.RemoveListener(GoToMenu);
        }

        // Leaving the scene also leaves any online room (MatchBootstrap.OnDestroy).
        private static void GoToMenu() => SceneManager.LoadScene(SceneNames.MainMenu);

        private void PressReady()
        {
            _match.Ready();
            if (!IsOnline) return;
            _waitingForOpponent = true;
            Refresh();
        }

        private void Refresh()
        {
            if (_match.View != _lastView)
            {
                _lastView = _match.View;
                _waitingForOpponent = false;
            }
            RefreshScore();
            RefreshTurn();
            RefreshBanner();
        }

        private void RefreshScore()
        {
            var ids = _match.PlayerIds;
            if (ids.Count < 2 || _match.Round == 0)
            {
                _scoreText.text = string.Empty;
                return;
            }
            _match.Score.TryGetValue(ids[0], out int first);
            _match.Score.TryGetValue(ids[1], out int second);
            _scoreText.text = $"{_match.Round}라운드     {ScoreName(0)}  {first} : {second}  {ScoreName(1)}";
        }

        // Online, two players may share a nickname; mark which one is this device.
        private string ScoreName(int seat) =>
            IsOnline && _match.IsLocalPlayer(seat) ? $"{_match.GetPlayerLabel(seat)}(나)" : _match.GetPlayerLabel(seat);

        private void RefreshTurn()
        {
            bool inTurn = _match.View == MatchView.Aiming
                || _match.View == MatchView.Simulating
                || _match.View == MatchView.WaitingForResult;
            if (!inTurn || _match.CurrentPlayer == MatchState.NoPlayer)
            {
                _turnText.text = string.Empty;
                _turnBadge.gameObject.SetActive(false);
                return;
            }

            string name = _match.GetPlayerLabel(_match.CurrentPlayer);
            string text = _match.IsBotTurn && _match.View == MatchView.Aiming ? $"{name} 생각 중…" : $"{name}의 차례";
            _shownSeconds = CountdownSeconds();
            if (_shownSeconds >= 0) text += $"  <color=#{CountdownColor(_shownSeconds)}>{_shownSeconds}</color>";
            _turnText.text = text;
            var playerColor = _gameConfig.GetPlayerColor(_match.CurrentPlayer);
            _turnBadge.gameObject.SetActive(true);
            _turnBadge.color = playerColor;
            _turnText.color = IsLight(playerColor) ? _darkTextColor : Color.white;
        }

        private void Update()
        {
            // The turn timer ticks without any state change, so redraw once per whole second.
            if (CountdownSeconds() != _shownSeconds) RefreshTurn();
        }

        /// <summary>Whole seconds left to shoot, or -1 when nothing is counting down.</summary>
        private int CountdownSeconds()
        {
            float left = _match.TurnSecondsLeft;
            return _match.View == MatchView.Aiming && left >= 0f ? Mathf.CeilToInt(left) : -1;
        }

        // Orange reads on both the white and the black badge; red for the last seconds.
        private string CountdownColor(int seconds) =>
            seconds <= _gameConfig.TurnWarningSeconds ? "FF4D3D" : "F2992E";

        private static bool IsLight(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b > 0.5f;

        private void RefreshBanner()
        {
            switch (_match.View)
            {
                case MatchView.AugmentSelect when IsOnline && _match.PendingPicker == MatchState.NoPlayer:
                    // Our pick is in; the augment panel stays hidden until the opponent finishes.
                    ShowBanner("상대가 증강을 고르는 중…", null, showMenu: false);
                    break;
                case MatchView.RoundOver:
                    ShowReadyBanner(_match.RoundWinner == MatchState.NoPlayer
                        ? "무승부!\n라운드를 다시 합니다"
                        : $"{_match.GetPlayerLabel(_match.RoundWinner)} 라운드 승리!", "다음 라운드", showMenu: false);
                    break;
                case MatchView.MatchOver:
                    // Online rematches go through the waiting room (docs/GDD.md §2.2).
                    ShowReadyBanner($"{_match.GetPlayerLabel(_match.MatchWinner)} 최종 승리!", IsOnline ? "대기방으로" : "다시 하기", showMenu: true);
                    break;
                case MatchView.ConnectionLost:
                    ShowBanner(_match.ConnectionLostReason, null, showMenu: true);
                    break;
                default:
                    _banner.SetActive(false);
                    break;
            }
        }

        private void ShowReadyBanner(string message, string buttonLabel, bool showMenu)
        {
            if (_waitingForOpponent) ShowBanner($"{message}\n<size=60%>상대를 기다리는 중…</size>", null, showMenu);
            else ShowBanner(message, buttonLabel, showMenu);
        }

        /// <summary>A null button label hides the main button.</summary>
        private void ShowBanner(string message, string buttonLabel, bool showMenu)
        {
            _banner.SetActive(true);
            _bannerText.text = message;
            _bannerButton.gameObject.SetActive(buttonLabel != null);
            if (buttonLabel != null) _bannerButtonText.text = buttonLabel;
            _menuButton.gameObject.SetActive(showMenu);

            bool both = buttonLabel != null && showMenu;
            ((RectTransform)_bannerButton.transform).anchoredPosition = both ? _bannerButtonPos : new Vector2(0f, _bannerButtonPos.y);
            ((RectTransform)_menuButton.transform).anchoredPosition = both ? _menuButtonPos : new Vector2(0f, _menuButtonPos.y);
        }
    }
}
