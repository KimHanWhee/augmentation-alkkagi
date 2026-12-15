using System.Collections;
using System.Collections.Generic;
using Alkkagi.Core;
using Alkkagi.Core.Bot;
using Alkkagi.Gameplay.Augments;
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
        private System.Random _random;
        private Coroutine _pending;

        public void Activate(BotDifficulty difficulty)
        {
            _brain = new BotBrain(
                _gameConfig.Bots.GetProfile(difficulty),
                _physicsConfig.ToShotSettings(),
                _gameConfig.CreateBoardRules(),
                new System.Random());
            _random = new System.Random();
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
            else if (_match.View == MatchView.AugmentSelect && _match.IsBot(_match.PendingPicker)) _pending = StartCoroutine(PickAfterThinking());
        }

        private IEnumerator PickAfterThinking()
        {
            yield return new WaitForSeconds(_gameConfig.Bots.ThinkSeconds);
            _pending = null;
            int seat = _match.PendingPicker;
            var offer = _match.OfferFor(seat);
            if (_match.View != MatchView.AugmentSelect || !_match.IsBot(seat) || offer == null) yield break;

            _match.PickAugment(ChooseAugment(offer.options));
        }

        /// <summary>Passives first: the bot does not use actives yet (docs/GDD.md M3 decision).</summary>
        private string ChooseAugment(IReadOnlyList<string> options)
        {
            var passives = new List<string>();
            foreach (var id in options)
            {
                if (!(_match.Augments?.Library.Find(id) is ActiveAugment)) passives.Add(id);
            }
            var pool = passives.Count > 0 ? passives : new List<string>(options);
            return pool[_random.Next(pool.Count)];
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
                // A reserving turn (늦게 내는 권리) only stores the shot: the stone stays put.
                if (!_match.IsReserving) stone.ApplyShot(shot);
                GameEvents.RaiseShoot(stone, shot);
                yield break;
            }
            Debug.LogError($"[BotPlayer] Chosen stone {decision.StoneId} is not on the board.");
        }
    }
}
