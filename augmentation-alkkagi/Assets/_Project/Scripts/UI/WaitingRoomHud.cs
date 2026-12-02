using System.Collections.Generic;
using System.Text;
using Alkkagi.Core;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using Alkkagi.Gameplay.Config;
using Alkkagi.Gameplay.Online;
using Alkkagi.Net;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>
    /// Online waiting room (docs/GDD.md §2.2): who is here, the host's settings, ready / start.
    /// Only the host can edit; everyone sees the same values from ROOM_STATE.
    /// </summary>
    public sealed class WaitingRoomHud : MonoBehaviour
    {
        [SerializeField] private MatchController _match;
        [SerializeField] private GameConfig _gameConfig;
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _codeText;
        [SerializeField] private Button _copyCodeButton;
        [SerializeField] private TMP_Text _playersText;

        [Header("Settings")]
        [SerializeField] private TMP_Text _turnValueText;
        [SerializeField] private Button _turnPrevButton;
        [SerializeField] private Button _turnNextButton;
        [SerializeField] private TMP_Text _pickValueText;
        [SerializeField] private Button _pickPrevButton;
        [SerializeField] private Button _pickNextButton;
        [SerializeField] private Toggle _hideAugmentsToggle;
        [Tooltip("Copied once per augment in the library; left inactive itself.")]
        [SerializeField] private Toggle _augmentToggleTemplate;

        [Header("Actions")]
        [SerializeField] private Button _readyButton;
        [SerializeField] private TMP_Text _readyLabel;
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _leaveButton;
        [SerializeField] private TMP_Text _statusText;

        private readonly Dictionary<string, Toggle> _augmentToggles = new Dictionary<string, Toggle>();
        private readonly StringBuilder _builder = new StringBuilder();
        // A refusal from the authority stays on screen until the room changes again.
        private string _notice;
        private int _lastPlayerCount;

        private static bool IsOnline => MatchLaunch.Mode == MatchMode.Online;

        private void OnEnable()
        {
            _match.StateChanged += HandleStateChanged;
            _match.RequestRefused += HandleRefused;
            _turnPrevButton.onClick.AddListener(PreviousTurnLimit);
            _turnNextButton.onClick.AddListener(NextTurnLimit);
            _pickPrevButton.onClick.AddListener(PreviousPickLimit);
            _pickNextButton.onClick.AddListener(NextPickLimit);
            _readyButton.onClick.AddListener(ToggleReady);
            _startButton.onClick.AddListener(_match.StartMatch);
            _leaveButton.onClick.AddListener(Leave);
            _copyCodeButton.onClick.AddListener(CopyCode);
            _hideAugmentsToggle.onValueChanged.AddListener(ChangeHideAugments);
            Refresh();
        }

        private void OnDisable()
        {
            _match.StateChanged -= HandleStateChanged;
            _match.RequestRefused -= HandleRefused;
            _turnPrevButton.onClick.RemoveListener(PreviousTurnLimit);
            _turnNextButton.onClick.RemoveListener(NextTurnLimit);
            _pickPrevButton.onClick.RemoveListener(PreviousPickLimit);
            _pickNextButton.onClick.RemoveListener(NextPickLimit);
            _readyButton.onClick.RemoveListener(ToggleReady);
            _startButton.onClick.RemoveListener(_match.StartMatch);
            _leaveButton.onClick.RemoveListener(Leave);
            _copyCodeButton.onClick.RemoveListener(CopyCode);
            _hideAugmentsToggle.onValueChanged.RemoveListener(ChangeHideAugments);
        }

        private void HandleStateChanged()
        {
            int count = _match.RoomPlayers.Count;
            // Someone left (the room stays open for the rest): say so until the room changes again.
            _notice = count < _lastPlayerCount ? "상대가 나갔어요. 방 코드로 다시 초대할 수 있어요." : null;
            _lastPlayerCount = count;
            Refresh();
        }

        private void HandleRefused(string code)
        {
            if (_match.View != MatchView.Lobby) return;
            switch (code)
            {
                case ErrorCodes.NotReady: _notice = "아직 준비하지 않은 사람이 있어요."; break;
                case ErrorCodes.NotHost: _notice = "방장만 할 수 있어요."; break;
                case ErrorCodes.InvalidSettings: _notice = "이 설정으로는 바꿀 수 없어요."; break;
                default: _notice = "요청이 거절됐어요."; break;
            }
            Refresh();
        }

        private void Refresh()
        {
            bool show = IsOnline && _match.View == MatchView.Lobby;
            _panel.SetActive(show);
            if (!show) return;

            EnsureAugmentToggles();
            bool host = _match.IsLocalHost;
            var settings = _match.RoomSettings;

            _codeText.text = $"방 코드  {RoomCode}";
            _playersText.text = DescribePlayers();

            _turnValueText.text = DescribeSeconds(settings.TurnSeconds);
            _pickValueText.text = DescribeSeconds(settings.PickSeconds);
            _turnPrevButton.gameObject.SetActive(host);
            _turnNextButton.gameObject.SetActive(host);
            _pickPrevButton.gameObject.SetActive(host);
            _pickNextButton.gameObject.SetActive(host);
            _hideAugmentsToggle.SetIsOnWithoutNotify(settings.HideAugments);
            _hideAugmentsToggle.interactable = host;

            foreach (var pair in _augmentToggles)
            {
                pair.Value.SetIsOnWithoutNotify(!settings.IsDisabled(pair.Key));
                pair.Value.interactable = host;
            }

            _readyButton.gameObject.SetActive(!host);
            _readyLabel.text = _match.IsLocalReady ? "준비 취소" : "준비";
            _startButton.gameObject.SetActive(host);
            _startButton.interactable = _match.CanHostStart;
            _statusText.text = _notice ?? DescribeStatus(host);
        }

        private string DescribePlayers()
        {
            _builder.Clear();
            for (int i = 0; i < _match.RoomPlayers.Count; i++)
            {
                var player = _match.RoomPlayers[i];
                _builder.Append(_match.GetPlayerLabel(i));
                if (_match.IsLocalPlayer(i)) _builder.Append("(나)");
                if (player.playerId == _match.HostId) _builder.Append("  <color=#E07A1F>방장</color>");
                else _builder.Append(player.ready ? "  <color=#2E9E4F>준비 완료</color>" : "  <color=#8A8F9C>대기 중</color>");
                _builder.Append('\n');
            }
            if (_match.RoomPlayers.Count < MatchSettings.SupportedPlayerCount) _builder.Append("<color=#8A8F9C>상대를 기다리는 중…</color>");
            return _builder.ToString();
        }

        private string DescribeStatus(bool host)
        {
            if (_match.RoomPlayers.Count < MatchSettings.SupportedPlayerCount) return "방 코드를 상대에게 알려주세요.";
            if (host) return _match.CanHostStart ? "모두 준비됐어요. 시작하세요!" : "상대가 준비하면 시작할 수 있어요.";
            return _match.IsLocalReady ? "방장이 시작하기를 기다리는 중…" : "준비를 눌러 주세요.";
        }

        private static string RoomCode => OnlineServices.Sessions?.Active?.RoomCode ?? string.Empty;

        private void CopyCode()
        {
            if (RoomCode.Length == 0) return;
            Clipboard.Copy(RoomCode);
            _notice = "방 코드를 복사했어요.";
            Refresh();
        }

        private static string DescribeSeconds(int seconds) => seconds > 0 ? $"{seconds}초" : "제한 없음";

        // ---- Host edits: always send the whole settings set ----

        private void PreviousTurnLimit() => ChangeTurnLimit(-1);
        private void NextTurnLimit() => ChangeTurnLimit(1);
        private void PreviousPickLimit() => ChangePickLimit(-1);
        private void NextPickLimit() => ChangePickLimit(1);

        private void ChangeTurnLimit(int step)
        {
            var s = _match.RoomSettings;
            _match.ChangeRoomSettings(new RoomSettings(Cycle(_gameConfig.TurnSecondOptions, s.TurnSeconds, step), s.PickSeconds, s.DisabledAugments, s.HideAugments));
        }

        private void ChangePickLimit(int step)
        {
            var s = _match.RoomSettings;
            _match.ChangeRoomSettings(new RoomSettings(s.TurnSeconds, Cycle(_gameConfig.PickSecondOptions, s.PickSeconds, step), s.DisabledAugments, s.HideAugments));
        }

        private void ChangeHideAugments(bool on)
        {
            var s = _match.RoomSettings;
            _match.ChangeRoomSettings(new RoomSettings(s.TurnSeconds, s.PickSeconds, s.DisabledAugments, on));
        }

        private static int Cycle(IReadOnlyList<int> options, int current, int step)
        {
            int index = 0;
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i] == current) index = i;
            }
            return options[(index + step + options.Count) % options.Count];
        }

        private void HandleAugmentToggled(string augmentId, bool on)
        {
            var s = _match.RoomSettings;
            var disabled = new List<string>(s.DisabledAugments);
            if (on) disabled.Remove(augmentId);
            else disabled.Add(augmentId);

            int enabled = _augmentToggles.Count - disabled.Count;
            if (!on && enabled < _gameConfig.MinEnabledAugments)
            {
                // Same rule the authority enforces; refuse here so the toggle never flickers.
                _augmentToggles[augmentId].SetIsOnWithoutNotify(true);
                _notice = $"증강은 최소 {_gameConfig.MinEnabledAugments}개 켜져 있어야 해요.";
                Refresh();
                return;
            }
            _match.ChangeRoomSettings(new RoomSettings(s.TurnSeconds, s.PickSeconds, disabled, s.HideAugments));
        }

        private void EnsureAugmentToggles()
        {
            var library = _match.Augments?.Library;
            if (_augmentToggles.Count > 0 || library == null) return;
            foreach (Augment augment in library.All)
            {
                if (augment == null) continue;
                var toggle = Instantiate(_augmentToggleTemplate, _augmentToggleTemplate.transform.parent);
                toggle.name = augment.Id;
                toggle.GetComponentInChildren<TMP_Text>().text = augment.DisplayName;
                toggle.gameObject.SetActive(true);
                string id = augment.Id;
                toggle.onValueChanged.AddListener(on => HandleAugmentToggled(id, on));
                _augmentToggles.Add(id, toggle);
            }
        }

        // ---- Everyone ----

        private void ToggleReady() => _match.SetReady(!_match.IsLocalReady);

        // Leaving the scene also leaves the room (MatchBootstrap.OnDestroy).
        private static void Leave() => SceneManager.LoadScene(SceneNames.MainMenu);
    }
}
