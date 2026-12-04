using System.Collections.Generic;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Alkkagi.UI
{
    /// <summary>
    /// Active augment slots (docs/GDD.md §4.4): five slots on Q W E R T, also clickable. Shows the
    /// augments of whoever this device plays right now; usable only on that player's own turn.
    /// Also owns the target-picking hint and cancel button.
    /// </summary>
    public sealed class SkillBarHud : MonoBehaviour
    {
        private static readonly Key[] SlotKeys = { Key.Q, Key.W, Key.E, Key.R, Key.T };

        [SerializeField] private MatchController _match;
        [SerializeField] private GameObject _bar;
        [Tooltip("In key order Q W E R T.")]
        [SerializeField] private Button[] _slots = new Button[0];
        [SerializeField] private TMP_Text[] _slotNames = new TMP_Text[0];
        [SerializeField] private Image[] _slotIcons = new Image[0];
        [Tooltip("Count text inside each slot's charge badge; the badge is its parent.")]
        [SerializeField] private TMP_Text[] _slotCharges = new TMP_Text[0];
        [SerializeField] private Button _cancelTargetButton;
        [SerializeField] private TMP_Text _hintText;

        private readonly List<ActiveAugment> _actives = new List<ActiveAugment>();
        private int _seat = MatchState.NoPlayer;

        private void OnEnable()
        {
            _match.StateChanged += Refresh;
            for (int i = 0; i < _slots.Length; i++)
            {
                int index = i;
                _slots[i].onClick.AddListener(() => Use(index));
                var tooltip = _slots[i].gameObject.AddComponent<TooltipTrigger>();
                tooltip.Content = () => index < _actives.Count
                    ? AugmentTooltip.Describe(_actives[index], _match.Augments.ChargesLeft(_seat, _actives[index].Id))
                    : null;
            }
            _cancelTargetButton.onClick.AddListener(_match.CancelTargeting);
            Refresh();
        }

        private void OnDisable()
        {
            _match.StateChanged -= Refresh;
            foreach (var slot in _slots)
            {
                slot.onClick.RemoveAllListeners();
                if (slot.TryGetComponent(out TooltipTrigger tooltip)) Destroy(tooltip);
            }
            _cancelTargetButton.onClick.RemoveListener(_match.CancelTargeting);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            for (int i = 0; i < SlotKeys.Length && i < _slots.Length; i++)
            {
                if (keyboard[SlotKeys[i]].wasPressedThisFrame) Use(i);
            }
            // Charges and the usable window change with the turn; buttons only need a cheap re-check.
            for (int i = 0; i < _actives.Count && i < _slots.Length; i++) _slots[i].interactable = _match.CanUseNow(_actives[i]);
        }

        private void Use(int index)
        {
            if (index < _actives.Count) _match.UseAugment(_actives[index]);
        }

        /// <summary>The seat whose skills to show: the current player on their own turn, else this device's own seat.</summary>
        private int ViewerSeat()
        {
            if (_match.IsHumanTurn) return _match.CurrentPlayer;
            for (int i = 0; i < _match.PlayerIds.Count; i++)
            {
                if (_match.IsLocalPlayer(i) && !_match.IsBot(i)) return i;
            }
            return MatchState.NoPlayer;
        }

        private void Refresh()
        {
            bool inRound = _match.Augments != null && _match.Round > 0
                && (_match.View == MatchView.Aiming || _match.View == MatchView.Simulating || _match.View == MatchView.WaitingForResult);
            _seat = inRound ? ViewerSeat() : MatchState.NoPlayer;

            _actives.Clear();
            if (_seat >= 0)
            {
                foreach (var augment in _match.Augments.Owned(_seat))
                {
                    if (augment is ActiveAugment active) _actives.Add(active);
                }
            }

            _bar.SetActive(_seat >= 0);
            for (int i = 0; i < _slots.Length; i++)
            {
                bool filled = i < _actives.Count;
                var icon = filled ? _actives[i].Icon : null;
                _slotIcons[i].sprite = icon;
                _slotIcons[i].enabled = icon != null;
                _slotNames[i].text = filled && icon == null ? _actives[i].DisplayName : string.Empty;
                int left = filled ? _match.Augments.ChargesLeft(_seat, _actives[i].Id) : AugmentRuntime.Untracked;
                _slotCharges[i].transform.parent.gameObject.SetActive(filled && left != AugmentRuntime.Untracked);
                _slotCharges[i].text = left.ToString();
                _slots[i].interactable = filled && _match.CanUseNow(_actives[i]);
            }

            bool targeting = _match.Augments != null && _match.Targeting != null;
            _cancelTargetButton.gameObject.SetActive(targeting);
            _hintText.text = targeting ? $"{_match.Targeting.DisplayName}: {TargetPrompt(_match.Targeting.Target)}"
                : _match.IsLocalPlacing ? "성공! 내 돌을 놓을 빈 곳을 클릭하세요"
                : string.Empty;
        }

        private static string TargetPrompt(AugmentTarget target)
        {
            switch (target)
            {
                case AugmentTarget.OwnStone: return "대상이 될 내 돌을 클릭하세요";
                case AugmentTarget.AnyStone: return "대상이 될 돌을 클릭하세요";
                case AugmentTarget.Point: return "펼칠 곳을 클릭하세요";
                default: return "대상이 될 상대 돌을 클릭하세요";
            }
        }
    }
}
