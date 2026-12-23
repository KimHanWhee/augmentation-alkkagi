using System;

namespace Alkkagi.Core
{
    public enum RpsHand
    {
        Rock,
        Paper,
        Scissors,
    }

    public static class RpsRules
    {
        public const int HandCount = 3;

        /// <summary>1 when a wins, -1 when b wins, 0 on a tie.</summary>
        public static int Compare(RpsHand a, RpsHand b)
        {
            if (a == b) return 0;
            // Each hand beats the one before it: paper > rock, scissors > paper, rock > scissors.
            return (int)a == ((int)b + 1) % HandCount ? 1 : -1;
        }
    }

    /// <summary>
    /// 가위바위보 결판 (docs/GDD.md §3.1): when the last two players in a round are down to one stone each for this many
    /// turns, they vote on settling the round by rock-paper-scissors. Null on <see cref="MatchSettings.Standoff"/> = off.
    /// </summary>
    public sealed class StandoffRules
    {
        /// <summary>Turns (shots, both players together) with one stone each before the vote opens.</summary>
        public int Turns { get; }
        /// <summary>Time to answer the vote; whoever hasn't answered by then counts as declining. 0 = no limit.</summary>
        public float VoteSeconds { get; }
        /// <summary>Time to choose a hand; whoever hasn't chosen by then gets a random one. 0 = no limit.</summary>
        public float PickSeconds { get; }

        public StandoffRules(int turns, float voteSeconds, float pickSeconds)
        {
            if (turns < 1) throw new ArgumentOutOfRangeException(nameof(turns));
            if (voteSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(voteSeconds));
            if (pickSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(pickSeconds));
            Turns = turns;
            VoteSeconds = voteSeconds;
            PickSeconds = pickSeconds;
        }
    }

    /// <summary>One rock-paper-scissors throw of a standoff; <see cref="Winner"/> is -1 on a tie.</summary>
    public readonly struct RpsResult
    {
        public int PlayerA { get; }
        public RpsHand HandA { get; }
        public int PlayerB { get; }
        public RpsHand HandB { get; }
        public int Winner { get; }
        public bool IsTie => Winner < 0;

        public RpsResult(int playerA, RpsHand handA, int playerB, RpsHand handB)
        {
            PlayerA = playerA;
            HandA = handA;
            PlayerB = playerB;
            HandB = handB;
            int compare = RpsRules.Compare(handA, handB);
            Winner = compare > 0 ? playerA : compare < 0 ? playerB : -1;
        }
    }
}
