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
        private const string HumanLabel = "나";
        private const string BotLabel = "봇";

        [SerializeField] private MatchController _match;
        [SerializeField] private BotPlayer _bot;
        [SerializeField] private GameConfig _gameConfig;
        [SerializeField] private PhysicsConfig _physicsConfig;

        private async void Start()
        {
            try
            {
                var net = new LocalHotseatNetwork(_gameConfig.ToMatchSettings(_physicsConfig.StoneRadius));
                _match.Bind(net);

                if (MatchLaunch.Mode == MatchMode.VsBot)
                {
                    // Second seat is the bot; the device's person plays the first seat.
                    string humanId = net.LocalPlayerIds[0];
                    string botId = net.LocalPlayerIds[1];
                    _match.SetBotPlayers(new[] { botId });
                    _match.SetPlayerLabel(humanId, HumanLabel);
                    _match.SetPlayerLabel(botId, BotLabel);
                    _bot.Activate(MatchLaunch.Difficulty);
                }

                await net.JoinRoom(LocalRoomCode, LocalRoomCode);
                // The mode was already chosen in the menu, so skip the lobby and start right away.
                _match.Ready();
            }
            catch (Exception e)
            {
                // async void would otherwise swallow the failure silently.
                Debug.LogException(e);
            }
        }
    }
}
