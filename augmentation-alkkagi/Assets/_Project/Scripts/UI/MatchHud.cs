using System.Collections.Generic;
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
        [Tooltip("Short-lived line under the turn pill for MatchController.Notice. Its parent (the pill) is shown with it.")]
        [SerializeField] private TMP_Text _noticeText;
        [SerializeField, Min(0.1f)] private float _noticeSeconds = 2.5f;
        [Tooltip("Shown on the banner after the match ends.")]
        [SerializeField] private Button _menuButton;
        [Tooltip("Box on the result card naming the augment that decided the round. Hidden for plain wins.")]
        [SerializeField] private GameObject _reasonBox;
        [SerializeField] private TMP_Text _reasonTitle;
        [SerializeField] private TMP_Text _reasonDescription;

        // Online: this side pressed ready and waits for the other one. Cleared when the view moves on.
        private bool _waitingForOpponent;
        private MatchView _lastView;
        private int _shownSeconds = -1;
        private float _noticeUntil;
        // Built side by side; a lone button moves to the middle.
        private Vector2 _bannerButtonPos;
        private Vector2 _menuButtonPos;
        // The card grows by the reason box's height when one is shown; everything else keeps its built layout.
        private Vector2 _bannerSize;
        private Vector2 _bannerTextPos;
        private float _reasonHeight;

        private static bool IsOnline => MatchLaunch.Mode == MatchMode.Online;

        private void Awake()
        {
            _bannerButtonPos = ((RectTransform)_bannerButton.transform).anchoredPosition;
            _menuButtonPos = ((RectTransform)_menuButton.transform).anchoredPosition;
            _bannerSize = ((RectTransform)_banner.transform).sizeDelta;
            _bannerTextPos = _bannerText.rectTransform.anchoredPosition;
            _reasonHeight = ((RectTransform)_reasonBox.transform).sizeDelta.y;
        }

        private void OnEnable()
        {
            _match.StateChanged += Refresh;
            _match.Notice += ShowNotice;
            SetNotice(string.Empty);
            _bannerButton.onClick.AddListener(PressReady);
            _menuButton.onClick.AddListener(GoToMenu);
            Refresh();
        }

        private void OnDisable()
        {
            _match.StateChanged -= Refresh;
            _match.Notice -= ShowNotice;
            _bannerButton.onClick.RemoveListener(PressReady);
            _menuButton.onClick.RemoveListener(GoToMenu);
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

        // Rounds won now live in each player's panel (PlayerPanelsHud); the top line is just the round.
        private void RefreshScore() =>
            _scoreText.text = _match.Round > 0 && _match.View != MatchView.Lobby ? $"{_match.Round}라운드" : string.Empty;

        private void RefreshTurn()
        {
            bool inTurn = _match.View == MatchView.Aiming
                || _match.View == MatchView.Simulating
                || _match.View == MatchView.WaitingForResult;
            // During 가위바위보 결판 nobody's turn is running; its card says what is happening.
            if (!inTurn || _match.CurrentPlayer == MatchState.NoPlayer || _match.Standoff != null)
            {
                _turnText.text = string.Empty;
                _turnBadge.gameObject.SetActive(false);
                return;
            }

            string name = _match.GetPlayerLabel(_match.CurrentPlayer);
            string text = _match.IsReplaying ? $"{name}의 예약된 샷"
                : _match.IsBotTurn && _match.View == MatchView.Aiming ? $"{name} 생각 중…" : $"{name}의 차례";
            if (_match.IsReserving) text += " (예약)";
            _shownSeconds = CountdownSeconds();
            if (_shownSeconds >= 0) text += $"  <color=#{CountdownColor(_shownSeconds)}>{_shownSeconds}</color>";
            _turnText.text = text;
            var playerColor = _gameConfig.GetPlayerColor(_match.CurrentPlayer);
            _turnBadge.gameObject.SetActive(true);
            _turnBadge.color = playerColor;
            _turnText.color = IsLight(playerColor) ? _darkTextColor : Color.white;
        }

        private void ShowNotice(string text)
        {
            SetNotice(text);
            _noticeUntil = Time.unscaledTime + _noticeSeconds;
        }

        private void SetNotice(string text)
        {
            _noticeText.text = text;
            _noticeText.transform.parent.gameObject.SetActive(text.Length > 0);
        }

        private void Update()
        {
            if (_noticeText.text.Length > 0 && Time.unscaledTime >= _noticeUntil) SetNotice(string.Empty);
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
                    ShowReadyBanner(DescribeRound(), "다음 라운드", showMenu: false);
                    ShowReason();
                    break;
                case MatchView.MatchOver:
                    // Online rematches go through the waiting room (docs/GDD.md §2.2).
                    ShowReadyBanner($"{_match.GetPlayerLabel(_match.MatchWinner)} 최종 승리!", IsOnline ? "대기방으로" : "다시 하기", showMenu: true);
                    // The final round may have been decided by an augment too.
                    ShowReason();
                    break;
                case MatchView.ConnectionLost:
                    ShowBanner(_match.ConnectionLostReason, null, showMenu: true);
                    break;
                default:
                    _banner.SetActive(false);
                    break;
            }
        }

        /// <summary>Winner line; with 3+ players also every placing with the points it earned and the running total.</summary>
        private string DescribeRound()
        {
            if (_match.RoundRanks.Count == 0 && _match.RoundWinner == MatchState.NoPlayer) return "무승부!\n라운드를 다시 합니다";
            string title = _match.RoundWinner != MatchState.NoPlayer
                ? $"{_match.GetPlayerLabel(_match.RoundWinner)} 라운드 승리!"
                : "공동 1등!";
            if (_match.PlayerIds.Count <= 2) return title;

            var seats = new List<int>();
            for (int seat = 0; seat < _match.PlayerIds.Count; seat++) seats.Add(seat);
            seats.Sort((a, b) => RankOf(a).CompareTo(RankOf(b)));
            var text = new System.Text.StringBuilder(title);
            text.Append("\n<size=46%>");
            foreach (int seat in seats)
            {
                string id = _match.PlayerIds[seat];
                _match.RoundPoints.TryGetValue(id, out int points);
                _match.Score.TryGetValue(id, out int total);
                text.Append($"\n{RankOf(seat)}등  {_match.GetPlayerLabel(seat)}  +{points}점  (총 {total}점)");
            }
            text.Append("</size>");
            return text.ToString();
        }

        private int RankOf(int seat) => _match.RoundRanks.TryGetValue(_match.PlayerIds[seat], out int rank) ? rank : 0;

        private void ShowReadyBanner(string message, string buttonLabel, bool showMenu)
        {
            if (_waitingForOpponent) ShowBanner($"{message}\n<size=60%>상대를 기다리는 중…</size>", null, showMenu);
            else ShowBanner(message, buttonLabel, showMenu);
        }

        /// <summary>Name and description of the augment(s) that decided the round, on the result card.</summary>
        private void ShowReason()
        {
            var reasons = _match.RoundReasons;
            if (reasons.Count == 0) return;

            var first = reasons[0];
            string title;
            if (first.Failed) title = $"{_match.GetPlayerLabel(first.Player)}의 {first.Augment.DisplayName} 실패";
            else if (reasons.Count > 1) title = $"둘 다 {first.Augment.DisplayName}";
            else title = $"{first.Augment.DisplayName}(으)로 승리";
            SetReason(title, first.Augment.Description);
        }

        private void SetReason(string title, string description)
        {
            bool show = title != null;
            _reasonBox.SetActive(show);
            if (show)
            {
                _reasonTitle.text = title;
                _reasonDescription.text = description;
            }
            // Grow the card downward around the box: message stays on top, buttons move below it.
            float extra = show ? _reasonHeight : 0f;
            ((RectTransform)_banner.transform).sizeDelta = _bannerSize + new Vector2(0f, extra);
            _bannerText.rectTransform.anchoredPosition = _bannerTextPos + new Vector2(0f, extra * 0.5f);
            var down = new Vector2(0f, -extra * 0.5f);
            ((RectTransform)_bannerButton.transform).anchoredPosition += down;
            ((RectTransform)_menuButton.transform).anchoredPosition += down;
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
            // Every banner starts without a reason; RoundOver/MatchOver add it right after.
            SetReason(null, null);
        }
    }
}
