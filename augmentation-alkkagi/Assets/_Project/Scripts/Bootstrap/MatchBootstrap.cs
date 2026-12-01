using System;
using System.Threading.Tasks;
using Alkkagi.Core.Augments;
using Alkkagi.Gameplay;
using Alkkagi.Gameplay.Augments;
using Alkkagi.Gameplay.Config;
using Alkkagi.Gameplay.Online;
using Alkkagi.Net.Local;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Alkkagi.Bootstrap
{
    /// <summary>The single place that picks a network implementation (CLAUDE.md rule 5).</summary>
    public sealed class MatchBootstrap : MonoBehaviour
    {
        private const string LocalRoomCode = "local";
        private const string HumanLabel = "나";
        private const string BotLabel = "봇";
        private const string OpponentLabel = "상대";

        [SerializeField] private MatchController _match;
        [SerializeField] private BotPlayer _bot;
        [SerializeField] private GameConfig _gameConfig;
        [SerializeField] private PhysicsConfig _physicsConfig;
        [Tooltip("Leave empty to play without augments.")]
        [SerializeField] private AugmentLibrary _augmentLibrary;

        private UgsOnlineSession _online;

        private async void Start()
        {
            try
            {
                if (MatchLaunch.Mode == MatchMode.Online) await StartOnline();
                else await StartLocal();
            }
            catch (Exception e)
            {
                // async void would otherwise swallow the failure silently.
                Debug.LogException(e);
            }
        }

        private void OnDestroy()
        {
            // Leaving the match scene (menu, quit, reload) always leaves the room too.
            if (_online != null) _ = _online.LeaveAsync();
        }

        private AugmentSetup CreateAugmentSetup() => _augmentLibrary != null
            ? new AugmentSetup(_augmentLibrary.ToCatalog(), _gameConfig.ToAugmentRules(), new System.Random())
            : null;

        private async Task StartLocal()
        {
            var net = new LocalHotseatNetwork(_gameConfig.ToMatchSettings(_physicsConfig.StoneRadius), CreateAugmentSetup());
            _match.Bind(net, _augmentLibrary);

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

        private async Task StartOnline()
        {
            _online = (OnlineServices.Sessions as UgsOnlineSessions)?.ActiveSession;
            if (_online == null)
            {
                // Happens when the Match scene is played directly with the Online mode left over.
                Debug.LogWarning("[MatchBootstrap] No online room; returning to the menu.");
                SceneManager.LoadScene(SceneNames.MainMenu);
                return;
            }

            var net = _online.CreateNetwork(_gameConfig.ToMatchSettings(_physicsConfig.StoneRadius), CreateAugmentSetup(),
                _gameConfig.ToRoomRules(), _gameConfig.DefaultRoomSettings());
            _match.Bind(net, _augmentLibrary);
            _match.SetPlayerLabel(_online.LocalPlayerId, HumanLabel);
            _match.SetPlayerLabel(_online.RemotePlayerId, OpponentLabel);

            // Players press start in the lobby themselves (MatchHud), so no automatic Ready here.
            _online.BeginPolling();
            await net.JoinRoom(_online.RoomCode, _online.Nickname);
        }
    }
}
