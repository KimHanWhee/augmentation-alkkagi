using System.Collections;
using System.Collections.Generic;
using Alkkagi.Core;
using Alkkagi.Core.Bot;
using Alkkagi.Gameplay.Config;
using UnityEngine;

namespace Alkkagi.Gameplay
{
    /// <summary>
    /// Plays the bot's turns on this device. Shoots through the same path as a person
    /// (Stone.ApplyShot + GameEvents.OnShoot), so MatchController and the authority treat it identically.
    /// </summary>
    public sealed class BotPlayer : MonoBehaviour
    {
        [SerializeField] private MatchController _match;
        [SerializeField] private Board _board;
        [SerializeField] private GameConfig _gameConfig;
        [SerializeField] private PhysicsConfig _physicsConfig;

        private readonly List<StoneData> _liveBuffer = new List<StoneData>();
        private readonly List<int> _outBuffer = new List<int>();
        private BotBrain _brain;
        private Coroutine _pending;

        public void Activate(BotDifficulty difficulty)
        {
            _brain = new BotBrain(
                _gameConfig.Bots.GetProfile(difficulty),
                _physicsConfig.ToShotSettings(),
                _gameConfig.CreateBoardRules(),
                new System.Random());
        }

        private void OnEnable() => _match.StateChanged += HandleStateChanged;

        private void OnDisable()
        {
            _match.StateChanged -= HandleStateChanged;
            if (_pending != null) StopCoroutine(_pending);
            _pending = null;
        }

        private void HandleStateChanged()
        {
            if (_brain == null || _pending != null) return;
            if (_match.View == MatchView.Aiming && _match.IsBotTurn) _pending = StartCoroutine(ShootAfterThinking());
        }

        private IEnumerator ShootAfterThinking()
        {
            yield return new WaitForSeconds(_gameConfig.Bots.ThinkSeconds);
            _pending = null;
            // The match may have moved on (e.g. player left) while we waited.
            if (_match.View != MatchView.Aiming || !_match.IsBotTurn) yield break;

            _board.CollectTurnState(_liveBuffer, _outBuffer);
            var decision = _brain.Decide(_liveBuffer, _match.CurrentPlayer);

            foreach (var stone in _board.Stones)
            {
                if (stone.Id != decision.StoneId || stone.IsOut) continue;
                var shot = decision.Shot;
                stone.ApplyShot(shot);
                GameEvents.RaiseShoot(stone, shot);
                yield break;
            }
            Debug.LogError($"[BotPlayer] Chosen stone {decision.StoneId} is not on the board.");
        }
    }
}
