using System;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Config;
using Alkkagi.Net.Local;
using UnityEngine;

namespace Alkkagi.Bootstrap
{
    /// <summary>The single place that picks a network implementation (CLAUDE.md rule 5).</summary>
    public sealed class MatchBootstrap : MonoBehaviour
    {
        private const string LocalRoomCode = "local";

        [SerializeField] private MatchController _match;
        [SerializeField] private GameConfig _gameConfig;
        [SerializeField] private PhysicsConfig _physicsConfig;

        private async void Start()
        {
            try
            {
                var net = new LocalHotseatNetwork(_gameConfig.ToMatchSettings(_physicsConfig.StoneRadius));
                _match.Bind(net);
                await net.JoinRoom(LocalRoomCode, LocalRoomCode);
            }
            catch (Exception e)
            {
                // async void would otherwise swallow the failure silently.
                Debug.LogException(e);
            }
        }
    }
}
