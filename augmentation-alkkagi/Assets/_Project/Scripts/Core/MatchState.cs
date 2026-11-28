using System;
using System.Collections.Generic;

namespace Alkkagi.Core
{
    public enum MatchPhase
    {
        Lobby,
        Aim,
        Simulating,
        RoundEnd,
        MatchEnd,
    }

    public enum CommandResult
    {
        Ok,
        WrongPhase,
        NotYourTurn,
        InvalidStone,
    }

    public enum TurnOutcome
    {
        None,
        NextTurn,
        RoundWon,
        RoundDraw,
        MatchWon,
    }

    /// <summary>
    /// Authoritative 1v1 match rules (docs/GDD.md §3, §5). Rejected commands never change state.
    /// </summary>
    public sealed class MatchState
    {
        public const int NoPlayer = -1;

        private readonly MatchSettings _settings;
        private readonly SortedDictionary<int, StoneData> _stones = new SortedDictionary<int, StoneData>();
        private readonly int[] _scores;
        private int _roundFirstPlayer;

        public MatchPhase Phase { get; private set; } = MatchPhase.Lobby;
        /// <summary>1-based count of rounds started, including replays after a draw.</summary>
        public int Round { get; private set; }
        /// <summary>1-based turn number within the current round.</summary>
        public int Turn { get; private set; }
        public int CurrentPlayer { get; private set; } = NoPlayer;
        /// <summary>Winner of the last finished round, or NoPlayer for a draw.</summary>
        public int RoundWinner { get; private set; } = NoPlayer;
        public int MatchWinner { get; private set; } = NoPlayer;
        public IReadOnlyList<int> Scores => _scores;
        public IEnumerable<StoneData> Stones => _stones.Values;
        public MatchSettings Settings => _settings;

        public MatchState(MatchSettings settings)
        {
            _settings = settings;
            _scores = new int[settings.PlayerCount];
        }

        /// <summary>Starts a new match from the lobby or as a rematch after MatchEnd.</summary>
        public void StartMatch()
        {
            if (Phase != MatchPhase.Lobby && Phase != MatchPhase.MatchEnd)
                throw new InvalidOperationException($"Cannot start a match during {Phase}.");

            Array.Clear(_scores, 0, _scores.Length);
            Round = 0;
            RoundWinner = NoPlayer;
            MatchWinner = NoPlayer;
            BeginRound(0);
        }

        public void StartNextRound()
        {
            if (Phase != MatchPhase.RoundEnd)
                throw new InvalidOperationException($"Cannot start the next round during {Phase}.");

            // Draw replays with the same opener; otherwise the loser opens to soften snowballing.
            int first = RoundWinner == NoPlayer ? _roundFirstPlayer : OpponentOf(RoundWinner);
            BeginRound(first);
        }

        public CommandResult Shoot(int player, int stoneId)
        {
            if (Phase != MatchPhase.Aim) return CommandResult.WrongPhase;
            if (player != CurrentPlayer) return CommandResult.NotYourTurn;
            if (!_stones.TryGetValue(stoneId, out var stone) || stone.Owner != player) return CommandResult.InvalidStone;

            Phase = MatchPhase.Simulating;
            return CommandResult.Ok;
        }

        /// <param name="stones">Resting state reported by the shooter. Unreported live stones keep their last state.</param>
        /// <param name="outStoneIds">Stones that left the board during this turn.</param>
        public CommandResult CommitTurn(int player, IReadOnlyList<StoneData> stones, IReadOnlyCollection<int> outStoneIds, out TurnOutcome outcome)
        {
            outcome = TurnOutcome.None;
            if (Phase != MatchPhase.Simulating) return CommandResult.WrongPhase;
            if (player != CurrentPlayer) return CommandResult.NotYourTurn;

            // Validate everything before mutating so a bad commit leaves state untouched.
            foreach (var stone in stones)
            {
                if (!_stones.ContainsKey(stone.Id)) return CommandResult.InvalidStone;
            }
            foreach (int id in outStoneIds)
            {
                if (!_stones.ContainsKey(id)) return CommandResult.InvalidStone;
            }

            foreach (var stone in stones)
            {
                // Owner and radius stay authoritative; only motion comes from the shooter.
                _stones[stone.Id] = _stones[stone.Id].WithMotion(stone.Position, stone.Velocity);
            }
            foreach (int id in outStoneIds) _stones.Remove(id);

            outcome = ResolveTurn();
            return CommandResult.Ok;
        }

        public int AliveCount(int player)
        {
            int count = 0;
            foreach (var stone in _stones.Values)
            {
                if (stone.Owner == player) count++;
            }
            return count;
        }

        private TurnOutcome ResolveTurn()
        {
            int survivor = NoPlayer;
            int playersWithStones = 0;
            for (int player = 0; player < _settings.PlayerCount; player++)
            {
                if (AliveCount(player) == 0) continue;
                playersWithStones++;
                survivor = player;
            }

            if (playersWithStones == 0)
            {
                RoundWinner = NoPlayer;
                Phase = MatchPhase.RoundEnd;
                return TurnOutcome.RoundDraw;
            }

            if (playersWithStones == 1)
            {
                RoundWinner = survivor;
                _scores[survivor]++;
                if (_scores[survivor] >= _settings.RoundsToWin)
                {
                    MatchWinner = survivor;
                    Phase = MatchPhase.MatchEnd;
                    return TurnOutcome.MatchWon;
                }
                Phase = MatchPhase.RoundEnd;
                return TurnOutcome.RoundWon;
            }

            // Strict alternation: knocking out a stone never grants an extra turn.
            CurrentPlayer = OpponentOf(CurrentPlayer);
            Turn++;
            Phase = MatchPhase.Aim;
            return TurnOutcome.NextTurn;
        }

        private void BeginRound(int firstPlayer)
        {
            Round++;
            Turn = 1;
            _roundFirstPlayer = firstPlayer;
            CurrentPlayer = firstPlayer;

            _stones.Clear();
            foreach (var stone in StoneLayout.CreateRows(_settings)) _stones.Add(stone.Id, stone);

            Phase = MatchPhase.Aim;
        }

        private static int OpponentOf(int player) => 1 - player;
    }
}
