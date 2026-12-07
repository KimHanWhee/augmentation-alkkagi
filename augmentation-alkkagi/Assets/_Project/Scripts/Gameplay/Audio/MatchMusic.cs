using System.Collections.Generic;
using Alkkagi.Core;
using UnityEngine;

namespace Alkkagi.Gameplay.Audio
{
    /// <summary>Picks the match track from what is on screen: waiting room, play (tense on the last stone), or the result jingle.</summary>
    public sealed class MatchMusic : MonoBehaviour
    {
        [SerializeField] private MusicLibrary _library;
        [SerializeField] private MatchController _match;
        [SerializeField] private Board _board;

        private MusicPlayer _player;
        private readonly List<int> _localHumans = new List<int>();
        private int[] _stonesLeft = new int[0];

        private void Start()
        {
            _player = MusicPlayer.Ensure(_library);
        }

        // Polled rather than event-driven: stones leave mid-shot and the counts are tiny.
        private void Update()
        {
            if (_player == null) return;
            var phase = PhaseOf(_match.View);
            CountLocalStones();
            bool won = _localHumans.Contains(_match.MatchWinner);
            _player.Play(MusicCueRules.ForMatch(phase, _stonesLeft, won));
        }

        private void CountLocalStones()
        {
            _localHumans.Clear();
            for (int seat = 0; seat < _match.PlayerIds.Count; seat++)
                if (_match.IsLocalPlayer(seat) && !_match.IsBot(seat)) _localHumans.Add(seat);

            if (_stonesLeft.Length != _localHumans.Count) _stonesLeft = new int[_localHumans.Count];
            for (int i = 0; i < _localHumans.Count; i++)
            {
                int count = 0;
                foreach (var stone in _board.Stones)
                    if (stone != null && !stone.IsOut && stone.Owner == _localHumans[i]) count++;
                _stonesLeft[i] = count;
            }
        }

        private static MatchMusicPhase PhaseOf(MatchView view)
        {
            switch (view)
            {
                case MatchView.Connecting:
                case MatchView.Lobby:
                    return MatchMusicPhase.Waiting;
                case MatchView.MatchOver:
                    return MatchMusicPhase.Over;
                case MatchView.ConnectionLost:
                    return MatchMusicPhase.Silent;
                default:
                    return MatchMusicPhase.Playing;
            }
        }
    }
}
