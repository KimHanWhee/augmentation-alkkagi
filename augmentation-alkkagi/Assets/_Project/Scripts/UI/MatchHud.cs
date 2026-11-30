using Alkkagi.Core;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Config;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>Match HUD: score, whose turn, round/match banner, and a way back to the menu.</summary>
    public sealed class MatchHud : MonoBehaviour
    {
        [SerializeField] private MatchController _match;
        [SerializeField] private GameConfig _gameConfig;
        [SerializeField] private TMP_Text _scoreText;
        [SerializeField] private TMP_Text _turnText;
        [SerializeField] private GameObject _banner;
        [SerializeField] private TMP_Text _bannerText;
        [SerializeField] private Button _bannerButton;
        [SerializeField] private TMP_Text _bannerButtonText;
        [Tooltip("Shown on the banner after the match ends.")]
        [SerializeField] private Button _menuButton;
        [Tooltip("Always visible: leave the match.")]
        [SerializeField] private Button _exitButton;

        private void OnEnable()
        {
            _match.StateChanged += Refresh;
            _bannerButton.onClick.AddListener(_match.Ready);
            _menuButton.onClick.AddListener(GoToMenu);
            _exitButton.onClick.AddListener(GoToMenu);
            Refresh();
        }

        private void OnDisable()
        {
            _match.StateChanged -= Refresh;
            _bannerButton.onClick.RemoveListener(_match.Ready);
            _menuButton.onClick.RemoveListener(GoToMenu);
            _exitButton.onClick.RemoveListener(GoToMenu);
        }

        private static void GoToMenu() => SceneManager.LoadScene(SceneNames.MainMenu);

        private void Refresh()
        {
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
            _scoreText.text = $"{_match.Round}라운드     {_match.GetPlayerLabel(0)}  {first} : {second}  {_match.GetPlayerLabel(1)}";
        }

        private void RefreshTurn()
        {
            bool inTurn = _match.View == MatchView.Aiming
                || _match.View == MatchView.Simulating
                || _match.View == MatchView.WaitingForResult;
            if (!inTurn || _match.CurrentPlayer == MatchState.NoPlayer)
            {
                _turnText.text = string.Empty;
                return;
            }

            string name = _match.GetPlayerLabel(_match.CurrentPlayer);
            _turnText.text = _match.IsBotTurn && _match.View == MatchView.Aiming ? $"{name} 생각 중…" : $"{name} 차례";
            _turnText.color = _gameConfig.GetPlayerColor(_match.CurrentPlayer);
        }

        private void RefreshBanner()
        {
            switch (_match.View)
            {
                case MatchView.RoundOver:
                    ShowBanner(_match.RoundWinner == MatchState.NoPlayer
                        ? "무승부!\n라운드를 다시 합니다"
                        : $"{_match.GetPlayerLabel(_match.RoundWinner)} 라운드 승리!", "다음 라운드", showMenu: false);
                    break;
                case MatchView.MatchOver:
                    ShowBanner($"{_match.GetPlayerLabel(_match.MatchWinner)} 최종 승리!", "다시 하기", showMenu: true);
                    break;
                default:
                    _banner.SetActive(false);
                    break;
            }
        }

        private void ShowBanner(string message, string buttonLabel, bool showMenu)
        {
            _banner.SetActive(true);
            _bannerText.text = message;
            _bannerButtonText.text = buttonLabel;
            _menuButton.gameObject.SetActive(showMenu);
        }
    }
}
