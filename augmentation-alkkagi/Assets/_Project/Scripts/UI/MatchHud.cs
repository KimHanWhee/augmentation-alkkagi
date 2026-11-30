using Alkkagi.Core;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Config;
using UnityEngine;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>
    /// Minimal M2 match HUD: score, whose turn, and a banner with the next action.
    /// English placeholder text: the built-in runtime font has no Korean glyphs on WebGL.
    /// </summary>
    public sealed class MatchHud : MonoBehaviour
    {
        [SerializeField] private MatchController _match;
        [SerializeField] private GameConfig _gameConfig;
        [SerializeField] private Text _scoreText;
        [SerializeField] private Text _turnText;
        [SerializeField] private GameObject _banner;
        [SerializeField] private Text _bannerText;
        [SerializeField] private Button _bannerButton;
        [SerializeField] private Text _bannerButtonText;

        private void OnEnable()
        {
            _match.StateChanged += Refresh;
            _bannerButton.onClick.AddListener(_match.Ready);
            Refresh();
        }

        private void OnDisable()
        {
            _match.StateChanged -= Refresh;
            _bannerButton.onClick.RemoveListener(_match.Ready);
        }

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
            _match.Score.TryGetValue(ids[0], out int p1);
            _match.Score.TryGetValue(ids[1], out int p2);
            _scoreText.text = $"Round {_match.Round}     P1  {p1} : {p2}  P2";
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
            _turnText.text = $"P{_match.CurrentPlayer + 1}'s turn";
            _turnText.color = _gameConfig.GetPlayerColor(_match.CurrentPlayer);
        }

        private void RefreshBanner()
        {
            switch (_match.View)
            {
                case MatchView.Lobby:
                    ShowBanner("Hotseat 1v1\nTake turns on this device", "Start");
                    break;
                case MatchView.RoundOver:
                    ShowBanner(_match.RoundWinner == MatchState.NoPlayer
                        ? "Draw!\nReplay the round"
                        : $"P{_match.RoundWinner + 1} wins the round", "Next round");
                    break;
                case MatchView.MatchOver:
                    ShowBanner($"P{_match.MatchWinner + 1} wins the match!", "Rematch");
                    break;
                default:
                    _banner.SetActive(false);
                    break;
            }
        }

        private void ShowBanner(string message, string buttonLabel)
        {
            _banner.SetActive(true);
            _bannerText.text = message;
            _bannerButtonText.text = buttonLabel;
        }
    }
}
