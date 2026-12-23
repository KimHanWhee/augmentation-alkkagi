using Alkkagi.Gameplay;
using Alkkagi.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>
    /// 가위바위보 결판 (docs/GDD.md §3.1): the "결판까지 N턴" line, the vote card, and the rock-paper-scissors card.
    /// Players not in it watch the same card without buttons. On one device the two answer in turn, picks hidden.
    /// </summary>
    public sealed class StandoffHud : MonoBehaviour
    {
        [SerializeField] private MatchController _match;
        [SerializeField] private GameObject _countdown;
        [SerializeField] private TMP_Text _countdownLabel;

        [Header("Card")]
        [SerializeField] private GameObject _panel;
        [Tooltip("Lets clicks through while the card only shows a result, so the round-end buttons under it work.")]
        [SerializeField] private CanvasGroup _panelGroup;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _body;
        [SerializeField] private GameObject _voteRow;
        [SerializeField] private Button _agreeButton;
        [SerializeField] private Button _declineButton;
        [SerializeField] private GameObject _handRow;
        [SerializeField] private Button _rockButton;
        [SerializeField] private Button _scissorsButton;
        [SerializeField] private Button _paperButton;
        [Tooltip("How long a closed vote or a decided throw stays on the card, in seconds.")]
        [SerializeField, Min(0f)] private float _resultSeconds = 3f;

        [Header("Throw reveal")]
        [SerializeField] private GameObject _revealRow;
        [SerializeField] private Image _revealLeftIcon;
        [SerializeField] private Image _revealRightIcon;
        [SerializeField] private TMP_Text _revealLeftLabel;
        [SerializeField] private TMP_Text _revealRightLabel;
        [SerializeField] private Sprite _rockSprite;
        [SerializeField] private Sprite _scissorsSprite;
        [SerializeField] private Sprite _paperSprite;
        [Tooltip("After a tie, how long both hands show before the pick buttons come back, in seconds.")]
        [SerializeField, Min(0f)] private float _tieRevealSeconds = 1.5f;

        private StandoffStateMsg _resultThrow;
        private float _tieRevealUntil;

        private string _resultTitle;
        private string _resultBody;
        private float _resultUntil;
        private int _shownSeconds = -1;

        private void OnEnable()
        {
            _match.StateChanged += Refresh;
            _match.StandoffChanged += HandleStandoff;
            _agreeButton.onClick.AddListener(Agree);
            _declineButton.onClick.AddListener(Decline);
            _rockButton.onClick.AddListener(PickRock);
            _scissorsButton.onClick.AddListener(PickScissors);
            _paperButton.onClick.AddListener(PickPaper);
            Refresh();
        }

        private void OnDisable()
        {
            _match.StateChanged -= Refresh;
            _match.StandoffChanged -= HandleStandoff;
            _agreeButton.onClick.RemoveListener(Agree);
            _declineButton.onClick.RemoveListener(Decline);
            _rockButton.onClick.RemoveListener(PickRock);
            _scissorsButton.onClick.RemoveListener(PickScissors);
            _paperButton.onClick.RemoveListener(PickPaper);
        }

        private void Update()
        {
            // The countdown and the fading result change without any match event.
            int seconds = SecondsLeft();
            bool resultExpired = _resultTitle != null && Time.unscaledTime >= _resultUntil;
            if (resultExpired) _resultTitle = null;
            bool tieEnded = _tieRevealUntil > 0f && Time.unscaledTime >= _tieRevealUntil;
            if (tieEnded) _tieRevealUntil = 0f;
            if (seconds != _shownSeconds || resultExpired || tieEnded) Refresh();
        }

        private void Agree() => _match.VoteStandoff(true);
        private void Decline() => _match.VoteStandoff(false);
        private void PickRock() => _match.PickHand(RpsHands.Rock);
        private void PickScissors() => _match.PickHand(RpsHands.Scissors);
        private void PickPaper() => _match.PickHand(RpsHands.Paper);

        private void HandleStandoff(StandoffStateMsg msg)
        {
            if (msg.stage == StandoffStages.Rps && IsTie(msg)) _tieRevealUntil = Time.unscaledTime + _tieRevealSeconds;
            switch (msg.stage)
            {
                case StandoffStages.Declined:
                    // TURN_START (with the fresh count) follows this message, so the count is read when drawing.
                    ShowResult("가위바위보 무산", null, null);
                    break;
                case StandoffStages.Decided:
                    ShowResult($"{Label(msg.winnerId)}님 승리!", string.Empty, msg);
                    break;
            }
        }

        private void ShowResult(string title, string body, StandoffStateMsg thrown)
        {
            _resultTitle = title;
            _resultBody = body;
            _resultThrow = thrown;
            _resultUntil = Time.unscaledTime + _resultSeconds;
        }

        private int SecondsLeft()
        {
            float left = _match.StandoffSecondsLeft;
            return left < 0f ? -1 : Mathf.CeilToInt(left);
        }

        private void Refresh()
        {
            _shownSeconds = SecondsLeft();
            RefreshCountdown();

            var standoff = _match.Standoff;
            if (standoff == null)
            {
                bool showResult = _resultTitle != null;
                _panel.SetActive(showResult);
                if (!showResult) return;
                _panelGroup.blocksRaycasts = false;
                _title.text = _resultTitle;
                _body.text = _resultBody ?? $"반대가 있어서 {Mathf.Max(0, _match.StandoffTurnsLeft)}턴 더 진행해요.";
                _voteRow.SetActive(false);
                _handRow.SetActive(false);
                ShowThrow(_resultThrow);
                return;
            }

            _panel.SetActive(true);
            _panelGroup.blocksRaycasts = true;
            int acting = _match.StandoffActingSeat;
            string timer = _shownSeconds >= 0 ? $" ({_shownSeconds})" : string.Empty;
            string versus = $"{Label(standoff.playerIds[0])} vs {Label(standoff.playerIds[1])}";
            if (standoff.stage == StandoffStages.Vote)
            {
                _title.text = "가위바위보로 결판낼까요?";
                _body.text = acting >= 0
                    ? $"{_match.GetPlayerLabel(acting)}님, 이긴 사람이 이번 라운드를 가져가요{timer}"
                    : $"{versus} 투표 중… 찬성 {standoff.agreed.Count}/2{timer}";
                _voteRow.SetActive(acting >= 0);
                _handRow.SetActive(false);
                ShowThrow(null);
                return;
            }

            bool tie = IsTie(standoff);
            bool revealing = tie && Time.unscaledTime < _tieRevealUntil;
            _title.text = tie ? "비겼어요! 다시!" : "가위바위보!";
            _body.text = revealing ? string.Empty
                : acting >= 0 ? $"{_match.GetPlayerLabel(acting)}님, 낼 것을 고르세요{timer}"
                : $"{versus} 고르는 중… {standoff.answered.Count}/2{timer}";
            _voteRow.SetActive(false);
            _handRow.SetActive(acting >= 0 && !revealing);
            ShowThrow(revealing ? standoff : null);
        }

        // A throw shown with no picks yet is the tie that just happened.
        private static bool IsTie(StandoffStateMsg msg) =>
            msg.stage == StandoffStages.Rps && msg.hands.Count > 0 && msg.answered.Count == 0;

        private void ShowThrow(StandoffStateMsg msg)
        {
            bool show = msg != null && msg.hands.Count > 0;
            _revealRow.SetActive(show);
            if (!show) return;
            ShowHand(msg, msg.playerIds[0], _revealLeftIcon, _revealLeftLabel);
            ShowHand(msg, msg.playerIds[1], _revealRightIcon, _revealRightLabel);
        }

        private void ShowHand(StandoffStateMsg msg, string playerId, Image icon, TMP_Text label)
        {
            msg.hands.TryGetValue(playerId, out var hand);
            icon.sprite = hand == RpsHands.Rock ? _rockSprite : hand == RpsHands.Scissors ? _scissorsSprite : _paperSprite;
            bool lost = msg.winnerId != null && msg.winnerId != playerId;
            // The loser's hand fades so the winner reads at a glance.
            icon.color = lost ? LoserTint : Color.white;
            label.text = $"{Label(playerId)} · {HandName(msg, playerId)}";
        }

        private static readonly Color LoserTint = new Color(1f, 1f, 1f, 0.4f);

        private void RefreshCountdown()
        {
            int left = _match.StandoffTurnsLeft;
            bool show = left >= 0 && _match.Standoff == null
                && (_match.View == MatchView.Aiming || _match.View == MatchView.Simulating || _match.View == MatchView.WaitingForResult);
            _countdown.SetActive(show);
            if (show) _countdownLabel.text = left > 0 ? $"가위바위보 결판까지 {left}턴" : "이번 턴이 끝나면 가위바위보 투표";
        }

        private static string HandName(StandoffStateMsg msg, string playerId)
        {
            if (!msg.hands.TryGetValue(playerId, out var hand)) return "?";
            switch (hand)
            {
                case RpsHands.Rock: return "바위";
                case RpsHands.Scissors: return "가위";
                case RpsHands.Paper: return "보";
                default: return "?";
            }
        }

        private string Label(string playerId)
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
