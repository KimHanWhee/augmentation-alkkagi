using Alkkagi.Core;
using Alkkagi.Core.Augments;
using UnityEngine;

namespace Alkkagi.Gameplay.Augments
{
    /// <summary>
    /// Read-only augment definition plus behaviour hooks (CLAUDE.md rules 2-3). Never store runtime
    /// state on this asset; charges and ownership live in AugmentRuntime / Core.
    /// Base hooks do nothing, so each augment overrides only what it changes.
    /// </summary>
    public abstract class Augment : ScriptableObject
    {
        [Tooltip("Matches docs/GDD.md §4.6 and the wire protocol.")]
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField, TextArea] private string _description;
        [Tooltip("Shown on tiles, skill slots and pick cards; without one the name is shown instead.")]
        [SerializeField] private Sprite _icon;
        [Tooltip("Uses per round. 0 = unlimited.")]
        [SerializeField, Min(0)] private int _chargesPerRound;

        public string Id => _id;
        public string DisplayName => _displayName;
        public string Description => _description;
        public Sprite Icon => _icon;
        public int ChargesPerRound => _chargesPerRound;

        public virtual AugmentDef ToDef() => new AugmentDef(_id, AugmentKind.Passive, chargesPerRound: _chargesPerRound);

        /// <summary>The augment was picked. <paramref name="localOwner"/>: the owner plays on this device (owner-only visuals).</summary>
        public virtual void OnGranted(AugmentContext context, int owner, bool localOwner) { }

        /// <summary>Adjust the owner's stone stats. Re-applied at every turn start, so it may depend on the board.</summary>
        public virtual void ModifyStats(ref StoneStats stats, in StatsContext context) { }

        /// <summary>
        /// Particle material for an aura around the owner's stones while this augment is in effect (e.g. flames), or null.
        /// Asked whenever stats are re-applied, with the same context.
        /// </summary>
        public virtual Material AuraFor(in StatsContext context) => null;

        /// <summary>When several augments could keep a stone in play, higher priority is asked first.</summary>
        public virtual int EdgeRescuePriority => 0;

        /// <summary>One of the owner's stones collided with another stone.</summary>
        public virtual void OnOwnStoneHit(AugmentContext context, Stone own, Stone other, in CollisionInfo hit) { }

        /// <summary>
        /// Visual only: one of the owner's stones touched another, as seen on this screen. Runs on every screen,
        /// including hits replayed to watchers, so it must never change physics or rules.
        /// </summary>
        public virtual void OnHitSeen(AugmentContext context, Stone own, Stone other) { }

        /// <summary>
        /// Visual only: the authority applied this augment by rule (AUGMENT_TRIGGERED), on every screen. Arrives just
        /// before the board it changed, so an effect can still see the board as it was.
        /// </summary>
        public virtual void OnRuleTriggered(AugmentContext context, int owner, bool failed) { }

        /// <summary>
        /// OnRuleTriggered shows everything itself (돌바오's lines), so skip the usual name popup and the
        /// "실패! 라운드를 잃었어요" notice for a failed trigger.
        /// </summary>
        public virtual bool ShowsOwnRuleTrigger => false;

        /// <summary>One of the owner's stones just crossed the edge. Return true to keep it in play.</summary>
        public virtual bool TryRescueFromEdge(AugmentContext context, Stone own) => false;

        /// <summary>
        /// The owner released a shot this turn. Return true when the augment did something else instead
        /// (e.g. 에네르기파); the stone itself then stays put.
        /// </summary>
        public virtual bool TryReplaceShot(AugmentContext context, Stone shooter, in Shot shot) => false;

        /// <summary>
        /// Visual only: draw a beam this augment fired (AugmentContext.FireBeam). Runs on the shooter's screen and
        /// again on every watcher's when the snapshot carrying it arrives.
        /// </summary>
        public virtual void ShowBeam(AugmentContext context, Vector2 from, Vector2 to, bool hit) { }

        /// <summary>Zones this augment leaves (영역전개): slow-down scale for opponent stones inside. 1 = no change.</summary>
        public virtual float ZoneDampingScale => 1f;

        /// <summary>Zones this augment leaves: how the circle is drawn on the board.</summary>
        public virtual Color ZoneColor => new Color(1f, 1f, 1f, 0.2f);
    }
}
