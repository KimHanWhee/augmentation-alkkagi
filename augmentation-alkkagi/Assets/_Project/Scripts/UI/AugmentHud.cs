using System.Collections.Generic;
using System.Text;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>Augment UI: the pick screen, active augment buttons, and each player's owned augments.</summary>
    public sealed class AugmentHud : MonoBehaviour
    {
        [SerializeField] private MatchController _match;

        [Header("Selection")]
        [SerializeField] private GameObject _selectPanel;
        [SerializeField] private TMP_Text _selectTitle;
        [SerializeField] private Button[] _cards;
        [SerializeField] private TMP_Text[] _cardNames;
        [SerializeField] private TMP_Text[] _cardDescriptions;
        [SerializeField] private Button _rerollButton;

        [Header("Actives")]
        [SerializeField] private Button[] _activeButtons;
        [SerializeField] private TMP_Text[] _activeLabels;
        [SerializeField] private Button _cancelTargetButton;
        [SerializeField] private TMP_Text _hintText;

        [Header("Owned")]
        [Tooltip("One per seat, in seat order.")]
        [SerializeField] private TMP_Text[] _ownedTexts;

        private readonly List<string> _shownOptions = new List<string>();
        private readonly List<ActiveAugment> _activeSlots = new List<ActiveAugment>();
        private readonly StringBuilder _builder = new StringBuilder();

        private void OnEnable()
        {
            _match.StateChanged += Refresh;
            for (int i = 0; i < _cards.Length; i++)
            {
                int index = i;
                _cards[i].onClick.AddListener(() => PickCard(index));
            }
            for (int i = 0; i < _activeButtons.Length; i++)
            {
                int index = i;
                _activeButtons[i].onClick.AddListener(() => UseSlot(index));
            }
            _rerollButton.onClick.AddListener(_match.RerollAugment);
            _cancelTargetButton.onClick.AddListener(_match.CancelTargeting);
            Refresh();
        }

        private void OnDisable()
        {
            _match.StateChanged -= Refresh;
            foreach (var card in _cards) card.onClick.RemoveAllListeners();
            foreach (var button in _activeButtons) button.onClick.RemoveAllListeners();
            _rerollButton.onClick.RemoveListener(_match.RerollAugment);
            _cancelTargetButton.onClick.RemoveListener(_match.CancelTargeting);
        }

        private void PickCard(int index)
        {
            if (index < _shownOptions.Count) _match.PickAugment(_shownOptions[index]);
        }

        private void UseSlot(int index)
        {
            if (index < _activeSlots.Count) _match.UseAugment(_activeSlots[index]);
        }

        private void Refresh()
        {
            bool enabled = _match.Augments != null;
            RefreshSelection(enabled);
            RefreshActives(enabled);
            RefreshOwned(enabled);
        }

        private void RefreshSelection(bool enabled)
        {
            int seat = _match.PendingPicker;
            bool show = enabled && _match.View == MatchView.AugmentSelect && seat >= 0;
            _selectPanel.SetActive(show);
            if (!show) return;

            string who = _match.GetPlayerLabel(seat);
            var offer = _match.OfferFor(seat);
            bool botPicking = _match.IsBot(seat);
            _selectTitle.text = botPicking ? $"{who}의 증강 선택 중…" : $"{who} — 증강을 고르세요";

            _shownOptions.Clear();
            if (!botPicking && offer != null) _shownOptions.AddRange(offer.options);
            for (int i = 0; i < _cards.Length; i++)
            {
                bool visible = i < _shownOptions.Count;
                _cards[i].gameObject.SetActive(visible);
                if (!visible) continue;
                var augment = _match.Augments.Library.Find(_shownOptions[i]);
                _cardNames[i].text = augment != null ? augment.DisplayName : _shownOptions[i];
                _cardDescriptions[i].text = augment != null ? augment.Description : string.Empty;
            }
            _rerollButton.gameObject.SetActive(!botPicking && offer != null && offer.canReroll);
        }

        private void RefreshActives(bool enabled)
        {
            _activeSlots.Clear();
            bool inTurn = enabled && _match.IsHumanTurn
                && (_match.View == MatchView.Aiming || _match.View == MatchView.Simulating);
            if (inTurn)
            {
                foreach (var augment in _match.Augments.Owned(_match.CurrentPlayer))
                {
                    if (augment is ActiveAugment active) _activeSlots.Add(active);
                }
            }

            for (int i = 0; i < _activeButtons.Length; i++)
            {
                bool visible = i < _activeSlots.Count;
                _activeButtons[i].gameObject.SetActive(visible);
                if (!visible) continue;
                var active = _activeSlots[i];
                int left = _match.Augments.ChargesLeft(_match.CurrentPlayer, active.Id);
                _activeLabels[i].text = left == AugmentRuntime.Untracked ? active.DisplayName : $"{active.DisplayName}  {left}회";
                _activeButtons[i].interactable = _match.CanUseNow(active);
            }

            bool targeting = enabled && _match.Targeting != null;
            _cancelTargetButton.gameObject.SetActive(targeting);
            _hintText.text = targeting ? $"{_match.Targeting.DisplayName}: 대상이 될 상대 돌을 클릭하세요" : string.Empty;
        }

        private void RefreshOwned(bool enabled)
        {
            for (int seat = 0; seat < _ownedTexts.Length; seat++)
            {
                if (!enabled || seat >= _match.PlayerIds.Count)
                {
                    _ownedTexts[seat].text = string.Empty;
                    continue;
                }

                _builder.Clear();
                _builder.Append(_match.GetPlayerLabel(seat)).Append('\n');
                foreach (var augment in _match.Augments.Owned(seat))
                {
                    _builder.Append("· ").Append(augment.DisplayName);
                    int left = _match.Augments.ChargesLeft(seat, augment.Id);
                    if (left != AugmentRuntime.Untracked) _builder.Append(" (").Append(left).Append(')');
                    _builder.Append('\n');
                }
                _ownedTexts[seat].text = _builder.ToString();
            }
        }
    }
}
