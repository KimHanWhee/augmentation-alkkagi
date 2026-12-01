using System;
using System.Collections.Generic;
using System.Text;
using Alkkagi.Net.Online;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using UnityEngine;

namespace Alkkagi.Net.Ugs
{
    /// <summary>
    /// Text messages over Unity Transport through Relay. WebSocket interface everywhere so WebGL and
    /// desktop players can share a session; fragmentation + reliable-sequenced so JSON of any size arrives whole and in order.
    /// </summary>
    public sealed class UtpMessageTransport : IMessageTransport
    {
        // Largest single JSON message we expect (a full TURN_RESULT is a few KB); fragments above the MTU.
        private const int PayloadCapacity = 64 * 1024;
        private const int ClientHostConnectionId = 0;
        // Transport default is 30 s of silence before a peer counts as gone; a turn-based match should say so sooner.
        private const int DisconnectTimeoutMs = 10000;

        private readonly bool _isHost;
        private readonly Dictionary<int, NetworkConnection> _connections = new Dictionary<int, NetworkConnection>();
        private NetworkDriver _driver;
        private NetworkPipeline _pipeline;
        private int _nextConnectionId = 1;
        private byte[] _buffer = new byte[4096];

        public event Action<int> Connected;
        public event Action<int> Disconnected;
        public event Action<int, string> Received;

        public static UtpMessageTransport CreateHost(RelayServerData relay) => new UtpMessageTransport(relay, isHost: true);

        public static UtpMessageTransport CreateClient(RelayServerData relay) => new UtpMessageTransport(relay, isHost: false);

        private UtpMessageTransport(RelayServerData relay, bool isHost)
        {
            _isHost = isHost;
            var settings = new NetworkSettings();
            settings.WithRelayParameters(ref relay);
            settings.WithFragmentationStageParameters(PayloadCapacity);
            settings.WithNetworkConfigParameters(disconnectTimeoutMS: DisconnectTimeoutMs);

            _driver = NetworkDriver.Create(new WebSocketNetworkInterface(), settings);
            _pipeline = _driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));

            if (_driver.Bind(NetworkEndpoint.AnyIpv4) != 0) throw new InvalidOperationException("Transport bind failed.");
            if (isHost)
            {
                if (_driver.Listen() != 0) throw new InvalidOperationException("Transport listen failed.");
            }
            else
            {
                _connections[ClientHostConnectionId] = _driver.Connect(relay.Endpoint);
            }
        }

        public void Poll()
        {
            if (!_driver.IsCreated) return;
            _driver.ScheduleUpdate().Complete();

            // Relay itself dropped us (e.g. this window stopped updating): every peer is unreachable now.
            if (_driver.GetRelayConnectionStatus() == RelayConnectionStatus.AllocationInvalid)
            {
                DropAll();
                return;
            }

            if (_isHost)
            {
                NetworkConnection incoming;
                while ((incoming = _driver.Accept()) != default)
                {
                    int id = _nextConnectionId++;
                    _connections[id] = incoming;
                    Connected?.Invoke(id);
                }
            }

            // Copy keys: handlers may disconnect (and remove) while we iterate.
            foreach (int id in new List<int>(_connections.Keys))
            {
                if (_connections.TryGetValue(id, out var connection)) DrainEvents(id, connection);
            }
        }

        private void DrainEvents(int id, NetworkConnection connection)
        {
            NetworkEvent.Type type;
            while ((type = _driver.PopEventForConnection(connection, out DataStreamReader reader)) != NetworkEvent.Type.Empty)
            {
                switch (type)
                {
                    case NetworkEvent.Type.Connect:
                        Connected?.Invoke(id);
                        break;
                    case NetworkEvent.Type.Data:
                        int length = reader.ReadInt();
                        if (_buffer.Length < length) _buffer = new byte[Math.Max(length, _buffer.Length * 2)];
                        reader.ReadBytes(new Span<byte>(_buffer, 0, length));
                        Received?.Invoke(id, Encoding.UTF8.GetString(_buffer, 0, length));
                        break;
                    case NetworkEvent.Type.Disconnect:
                        _connections.Remove(id);
                        Disconnected?.Invoke(id);
                        return;
                }
            }
        }

        private void DropAll()
        {
            if (_connections.Count == 0) return;
            var ids = new List<int>(_connections.Keys);
            _connections.Clear();
            foreach (int id in ids) Disconnected?.Invoke(id);
        }

        public void Send(int connectionId, string payload)
        {
            if (!_connections.TryGetValue(connectionId, out var connection)) return;
            byte[] bytes = Encoding.UTF8.GetBytes(payload);
            int status = _driver.BeginSend(_pipeline, connection, out DataStreamWriter writer, bytes.Length + sizeof(int));
            if (status != 0)
            {
                Debug.LogError($"[UtpMessageTransport] BeginSend failed ({status}) for a {bytes.Length}-byte message.");
                return;
            }
            writer.WriteInt(bytes.Length);
            writer.WriteBytes(new Span<byte>(bytes));
            _driver.EndSend(writer);
        }

        public void Dispose()
        {
            if (!_driver.IsCreated) return;
            foreach (var connection in _connections.Values) _driver.Disconnect(connection);
            _driver.ScheduleUpdate().Complete();
            _driver.Dispose();
            _connections.Clear();
        }
    }
}
