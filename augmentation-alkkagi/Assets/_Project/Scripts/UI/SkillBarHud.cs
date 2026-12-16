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
        [Tooltip("대화가 된다: gap between the skill bar and the row of opponent actives to borrow.")]
        [SerializeField, Min(0f)] private float _borrowRowGap = 16f;

        private readonly List<ActiveAugment> _actives = new List<ActiveAugment>();
        private int _seat = MatchState.NoPlayer;
        // 대화가 된다: one button per borrowable opponent active, copied from the first slot and built on demand.
        private RectTransform _borrowRow;
        private readonly List<Button> _borrowButtons = new List<Button>();
        private readonly List<ActiveAugment> _borrowOptions = new List<ActiveAugment>();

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
            bool borrowing = _match.Augments != null && _match.Borrowing != null;
            RefreshBorrowRow(borrowing);
            _cancelTargetButton.gameObject.SetActive(targeting || borrowing);
            _hintText.text = targeting ? $"{_match.Targeting.DisplayName}: {TargetPrompt(_match.Targeting, _match.LaunchStone != null || _match.PortalFirst.HasValue)}"
                : borrowing ? $"{_match.Borrowing.DisplayName}: 빌려 쓸 상대 증강을 고르세요"
                : _match.TurnEndArmed != null ? $"{_match.TurnEndArmed.DisplayName}: 돌이 다 멈추면 옮길 돌과 자리를 골라요 (다시 누르면 취소)"
                : _match.IsLocalPlacing ? "성공! 내 돌을 놓을 빈 곳을 클릭하세요"
                : string.Empty;
        }

        private void RefreshBorrowRow(bool show)
        {
            _borrowOptions.Clear();
            if (show) _borrowOptions.AddRange(_match.BorrowOptions());
            if (_borrowOptions.Count > 0 && _borrowRow == null) CreateBorrowRow();
            if (_borrowRow == null) return;
            _borrowRow.gameObject.SetActive(_borrowOptions.Count > 0);
            while (_borrowButtons.Count < _borrowOptions.Count) _borrowButtons.Add(CreateBorrowButton(_borrowButtons.Count));
            for (int i = 0; i < _borrowButtons.Count; i++)
            {
                bool filled = i < _borrowOptions.Count;
                var button = _borrowButtons[i];
                button.gameObject.SetActive(filled);
                if (!filled) continue;
                var option = _borrowOptions[i];
                var icon = button.transform.Find("Icon").GetComponent<Image>();
                icon.sprite = option.Icon;
                icon.enabled = option.Icon != null;
                button.transform.Find("Label").GetComponent<TMP_Text>().text = option.Icon == null ? option.DisplayName : string.Empty;
            }
        }

        /// <summary>A row just above the skill bar, laid out like it.</summary>
        private void CreateBorrowRow()
        {
            var bar = (RectTransform)_bar.transform;
            var go = new GameObject("BorrowRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            _borrowRow = (RectTransform)go.transform;
            _borrowRow.SetParent(bar.parent, false);
            _borrowRow.anchorMin = bar.anchorMin;
            _borrowRow.anchorMax = bar.anchorMax;
            _borrowRow.pivot = bar.pivot;
            _borrowRow.sizeDelta = bar.sizeDelta;
            _borrowRow.anchoredPosition = bar.anchoredPosition + Vector2.up * (bar.sizeDelta.y + _borrowRowGap);
            var layout = go.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var slot = (RectTransform)_slots[0].transform;
            layout.spacing = _slots.Length > 1 ? ((RectTransform)_slots[1].transform).anchoredPosition.x - slot.anchoredPosition.x - slot.sizeDelta.x : 0f;
        }

        private Button CreateBorrowButton(int index)
        {
            var button = Instantiate(_slots[0], _borrowRow);
            button.name = $"Borrow{index}";
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                if (index < _borrowOptions.Count) _match.Borrow(_borrowOptions[index]);
            });
            button.interactable = true;
            button.transform.Find("Key").GetComponent<TMP_Text>().text = string.Empty;
            button.transform.Find("ChargeBadge").gameObject.SetActive(false);
            // The copied slot may carry the original's tooltip component; give this one its own content.
            if (!button.TryGetComponent(out TooltipTrigger tooltip)) tooltip = button.gameObject.AddComponent<TooltipTrigger>();
            tooltip.Content = () => index < _borrowOptions.Count ? AugmentTooltip.Describe(_borrowOptions[index], AugmentRuntime.Untracked) : null;
            return button;
        }

        private static string TargetPrompt(ActiveAugment augment, bool firstPicked)
        {
            if (augment.UsedAtTurnEnd)
                return firstPicked ? "몰래 옮길 빈 곳을 클릭하세요 (취소하면 그냥 턴 종료)" : "몰래 옮길 내 돌을 클릭하세요";
            switch (augment.Target)
            {
                case AugmentTarget.OwnStoneAndPoint: return firstPicked ? "내려찍을 빈 곳을 클릭하세요" : "띄울 내 돌을 클릭하세요";
                case AugmentTarget.OwnStone: return "대상이 될 내 돌을 클릭하세요";
                case AugmentTarget.AnyStone: return "대상이 될 돌을 클릭하세요";
                case AugmentTarget.Point: return "펼칠 곳을 클릭하세요";
                case AugmentTarget.TwoPoints: return firstPicked ? "두 번째 포탈을 놓을 곳을 클릭하세요" : "첫 번째 포탈을 놓을 곳을 클릭하세요";
                default: return "대상이 될 상대 돌을 클릭하세요";
            }
        }
    }
}
