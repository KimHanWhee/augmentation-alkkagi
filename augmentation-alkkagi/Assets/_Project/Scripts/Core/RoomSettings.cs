using System;
using System.Collections.Generic;
using System.Linq;
using Alkkagi.Core.Augments;

namespace Alkkagi.Core
{
    /// <summary>Options the host picks in the waiting room (docs/GDD.md §2.2). 0 seconds means no limit.</summary>
    public sealed class RoomSettings
    {
        private static readonly string[] None = Array.Empty<string>();

        /// <summary>Same device and bot matches: no timers, every augment on.</summary>
        public static readonly RoomSettings NoLimits = new RoomSettings(0, 0, None);

        public int TurnSeconds { get; }
        public int PickSeconds { get; }
        /// <summary>Augment ids left out of this room's pool, sorted and distinct.</summary>
        public IReadOnlyList<string> DisabledAugments { get; }
        /// <summary>
        /// Players can't see each other's augments in their panels (activation popups still show). Display only:
        /// the shooter still needs everyone's augments to simulate, so the data keeps flowing.
        /// </summary>
        public bool HideAugments { get; }

        public RoomSettings(int turnSeconds, int pickSeconds, IEnumerable<string> disabledAugments, bool hideAugments = false)
        {
            TurnSeconds = turnSeconds;
            PickSeconds = pickSeconds;
            HideAugments = hideAugments;
            DisabledAugments = (disabledAugments ?? None).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToArray();
        }

        public bool IsDisabled(string augmentId) => DisabledAugments.Contains(augmentId);
    }

    /// <summary>What the host is allowed to choose. Values come from GameConfig.</summary>
    public sealed class RoomRules
    {
        public IReadOnlyList<int> TurnSecondOptions { get; }
        public IReadOnlyList<int> PickSecondOptions { get; }
        /// <summary>The pool may never shrink below this many augments (fewer if the catalog itself is smaller).</summary>
        public int MinEnabledAugments { get; }
        /// <summary>How long an end-match vote stays open before it lapses.</summary>
        public float EndVoteSeconds { get; }

        public const float DefaultEndVoteSeconds = 20f;

        public RoomRules(IReadOnlyList<int> turnSecondOptions, IReadOnlyList<int> pickSecondOptions, int minEnabledAugments,
            float endVoteSeconds = DefaultEndVoteSeconds)
        {
            if (endVoteSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(endVoteSeconds));
            EndVoteSeconds = endVoteSeconds;
            if (turnSecondOptions == null || turnSecondOptions.Count == 0) throw new ArgumentException("Need at least one turn option.", nameof(turnSecondOptions));
            if (pickSecondOptions == null || pickSecondOptions.Count == 0) throw new ArgumentException("Need at least one pick option.", nameof(pickSecondOptions));
            if (minEnabledAugments < 0) throw new ArgumentOutOfRangeException(nameof(minEnabledAugments));
            TurnSecondOptions = turnSecondOptions.ToArray();
            PickSecondOptions = pickSecondOptions.ToArray();
            MinEnabledAugments = minEnabledAugments;
        }

        /// <summary>Checks the settings against the allowed values and the catalog. Null catalog means no augments.</summary>
        public bool IsValid(RoomSettings settings, AugmentCatalog catalog, out string reason)
        {
            if (!TurnSecondOptions.Contains(settings.TurnSeconds))
            {
                reason = $"Turn limit {settings.TurnSeconds}s is not an allowed option.";
                return false;
            }
            if (!PickSecondOptions.Contains(settings.PickSeconds))
            {
                reason = $"Pick limit {settings.PickSeconds}s is not an allowed option.";
                return false;
            }

            int total = catalog?.All.Count ?? 0;
            foreach (var id in settings.DisabledAugments)
            {
                if (catalog == null || !catalog.TryGet(id, out _))
                {
                    reason = $"Unknown augment '{id}'.";
                    return false;
                }
            }
            int enabled = total - settings.DisabledAugments.Count;
            if (settings.DisabledAugments.Count > 0 && enabled < Math.Min(MinEnabledAugments, total))
            {
                reason = $"At least {MinEnabledAugments} augments must stay enabled.";
                return false;
            }

            reason = null;
            return true;
        }
    }
}
