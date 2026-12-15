using System.Collections.Generic;
using Alkkagi.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>
    /// The augment pick screen. Owned augments live in PlayerPanelsHud and active slots in SkillBarHud.
    /// </summary>
    public sealed class AugmentHud : MonoBehaviour
    {
        [SerializeField] private MatchController _match;

        [Header("Selection")]
        [SerializeField] private GameObject _selectPanel;
        [SerializeField] private TMP_Text _selectTitle;
        [SerializeField] private Button[] _cards;
        [SerializeField] private TMP_Text[] _cardNames;
        [SerializeField] private TMP_Text[] _cardDescriptions;
        [SerializeField] private Image[] _cardIcons;
        [SerializeField] private Button _rerollButton;

        private readonly List<string> _shownOptions = new List<string>();

        private void OnEnable()
        {
            _match.StateChanged += Refresh;
            for (int i = 0; i < _cards.Length; i++)
            {
                int index = i;
                _cards[i].onClick.AddListener(() => PickCard(index));
            }
            _rerollButton.onClick.AddListener(_match.RerollAugment);
            Refresh();
        }

        private void OnDisable()
        {
            _match.StateChanged -= Refresh;
            foreach (var card in _cards) card.onClick.RemoveAllListeners();
            _rerollButton.onClick.RemoveListener(_match.RerollAugment);
        }

        private void PickCard(int index)
        {
            if (index < _shownOptions.Count) _match.PickAugment(_shownOptions[index]);
        }

        private void Refresh()
        {
            int seat = _match.PendingPicker;
            bool show = _match.Augments != null && _match.View == MatchView.AugmentSelect && seat >= 0;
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
                _cardDescriptions[i].text = augment != null ? AugmentTooltip.DescriptionOf(augment) : string.Empty;
                var icon = augment != null ? augment.Icon : null;
                _cardIcons[i].sprite = icon;
                _cardIcons[i].enabled = icon != null;
            }
            _rerollButton.gameObject.SetActive(!botPicking && offer != null && offer.canReroll);
        }
    }
}
