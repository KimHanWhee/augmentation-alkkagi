using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Settings;
using Alkkagi.Net;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>
    /// In-match settings window (top-right button): feel options, leave, and the online end-match vote,
    /// plus the vote prompt the other player answers.
    /// </summary>
    public sealed class InGameMenuHud : MonoBehaviour
    {
        [SerializeField] private MatchController _match;

        [Header("Menu")]
        [SerializeField] private Button _openButton;
        [SerializeField] private GameObject _menuPanel;
        [SerializeField] private Slider _sfxVolumeSlider;
        [SerializeField] private Slider _bgmVolumeSlider;
        [SerializeField] private Toggle _screenShakeToggle;
        [SerializeField] private Toggle _hitStopToggle;
        [SerializeField] private Button _voteButton;
        [SerializeField] private TMP_Text _voteButtonLabel;
        [SerializeField] private Button _leaveButton;
        [SerializeField] private Button _closeButton;

        [Header("Vote prompt")]
        [SerializeField] private GameObject _votePanel;
        [SerializeField] private TMP_Text _voteText;
        [SerializeField] private Button _agreeButton;
        [SerializeField] private Button _declineButton;
        [Tooltip("How long a closed vote's result stays on screen, in seconds.")]
        [SerializeField, Min(0f)] private float _resultSeconds = 3f;

        private string _result;
        private float _resultUntil;
        private int _shownSeconds = -1;

        private static bool IsOnline => MatchLaunch.Mode == MatchMode.Online;

        private void OnEnable()
        {
            _match.StateChanged += Refresh;
            _match.EndVoteClosed += HandleVoteClosed;
            _openButton.onClick.AddListener(OpenMenu);
            _closeButton.onClick.AddListener(CloseMenu);
            _leaveButton.onClick.AddListener(Leave);
            _voteButton.onClick.AddListener(ProposeVote);
            _agreeButton.onClick.AddListener(Agree);
            _declineButton.onClick.AddListener(Decline);
            _sfxVolumeSlider.onValueChanged.AddListener(SetSfxVolume);
            _bgmVolumeSlider.onValueChanged.AddListener(SetBgmVolume);
            _screenShakeToggle.onValueChanged.AddListener(SetScreenShake);
            _hitStopToggle.onValueChanged.AddListener(SetHitStop);
            _menuPanel.SetActive(false);
            Refresh();
        }

        private void OnDisable()
        {
            _match.StateChanged -= Refresh;
            _match.EndVoteClosed -= HandleVoteClosed;
            _openButton.onClick.RemoveListener(OpenMenu);
            _closeButton.onClick.RemoveListener(CloseMenu);
            _leaveButton.onClick.RemoveListener(Leave);
            _voteButton.onClick.RemoveListener(ProposeVote);
            _agreeButton.onClick.RemoveListener(Agree);
            _declineButton.onClick.RemoveListener(Decline);
            _sfxVolumeSlider.onValueChanged.RemoveListener(SetSfxVolume);
            _bgmVolumeSlider.onValueChanged.RemoveListener(SetBgmVolume);
            _screenShakeToggle.onValueChanged.RemoveListener(SetScreenShake);
            _hitStopToggle.onValueChanged.RemoveListener(SetHitStop);
        }

        private void Update()
        {
            // Vote countdown and the fading result line change without any match event.
            int seconds = VoteSecondsLeft();
            bool resultExpired = _result != null && Time.unscaledTime >= _resultUntil;
            if (resultExpired) _result = null;
            if (seconds != _shownSeconds || resultExpired) Refresh();
        }

        private static void SetSfxVolume(float v) => GameSettings.SfxVolume = v;
        private static void SetBgmVolume(float v) => GameSettings.BgmVolume = v;
        private static void SetScreenShake(bool on) => GameSettings.ScreenShake = on;
        private static void SetHitStop(bool on) => GameSettings.HitStop = on;

        private void OpenMenu()
        {
            // Without notify, so loading saved values doesn't write them straight back.
            _sfxVolumeSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
            _bgmVolumeSlider.SetValueWithoutNotify(GameSettings.BgmVolume);
            _screenShakeToggle.SetIsOnWithoutNotify(GameSettings.ScreenShake);
            _hitStopToggle.SetIsOnWithoutNotify(GameSettings.HitStop);
            _menuPanel.SetActive(true);
            Refresh();
        }

        private void CloseMenu() => _menuPanel.SetActive(false);

        // Leaving the scene also leaves any online room (MatchBootstrap.OnDestroy).
        private static void Leave() => SceneManager.LoadScene(SceneNames.MainMenu);

        private void ProposeVote()
        {
            _match.VoteEndMatch(true);
            CloseMenu();
        }

        private void Agree() => _match.VoteEndMatch(true);
        private void Decline() => _match.VoteEndMatch(false);

        private void HandleVoteClosed(string outcome)
        {
            switch (outcome)
            {
                case EndVoteOutcomes.Passed: _result = "모두 찬성해서 대기방으로 돌아갑니다."; break;
                case EndVoteOutcomes.Rejected: _result = "반대가 있어서 게임을 계속합니다."; break;
                case EndVoteOutcomes.Expired: _result = "시간이 지나 투표가 끝났어요."; break;
                default: _result = null; break;
            }
            _resultUntil = Time.unscaledTime + _resultSeconds;
        }

        private int VoteSecondsLeft()
        {
            float left = _match.EndVoteSecondsLeft;
            return left < 0f ? -1 : Mathf.CeilToInt(left);
        }

        private void Refresh()
        {
            bool inMatch = _match.View != MatchView.Lobby && _match.View != MatchView.Connecting;
            _openButton.gameObject.SetActive(inMatch);
            if (!inMatch) _menuPanel.SetActive(false);

            bool canVote = IsOnline && inMatch && _match.View != MatchView.ConnectionLost;
            var vote = _match.EndVote;
            _voteButton.gameObject.SetActive(canVote);
            _voteButton.interactable = canVote && vote == null;
            _voteButtonLabel.text = vote == null ? "게임 종료 투표" : "투표 진행 중…";

            RefreshVotePanel(vote, canVote);
        }

        private void RefreshVotePanel(EndVoteStateMsg vote, bool canVote)
        {
            _shownSeconds = VoteSecondsLeft();
            if (vote != null && canVote)
            {
                bool answered = _match.HasVotedOnEnd;
                string proposer = SeatLabel(vote.proposerId);
                _votePanel.SetActive(true);
                _voteText.text = answered
                    ? $"게임 종료 투표 중… 찬성 {vote.agreed.Count}/{_match.PlayerIds.Count}"
                    : $"{proposer}님이 게임 종료를 제안했어요 ({_shownSeconds})";
                _agreeButton.gameObject.SetActive(!answered);
                _declineButton.gameObject.SetActive(!answered);
                return;
            }

            _votePanel.SetActive(_result != null);
            if (_result == null) return;
            _voteText.text = _result;
            _agreeButton.gameObject.SetActive(false);
            _declineButton.gameObject.SetActive(false);
        }

        private string SeatLabel(string playerId)
        {
            int seat = -1;
            for (int i = 0; i < _match.PlayerIds.Count; i++)
            {
                if (_match.PlayerIds[i] == playerId) seat = i;
            }
            return seat >= 0 ? _match.GetPlayerLabel(seat) : playerId;
        }
    }
}
