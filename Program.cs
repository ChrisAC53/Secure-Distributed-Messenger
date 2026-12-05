// Chris Carmichael, Matthew Cornell, Logan Penza
// CSCI 251 - Secure Distributed Messenger
// Group Project
//
// SPRINT 1: Threading & Basic Networking
// Due: Week 5 | Work on: Weeks 3-4
// (Continue enhancing in Sprints 2 & 3)
//

using System.Net.Sockets;
using SecureMessenger.Core;
using SecureMessenger.Network;
using SecureMessenger.Security;
using SecureMessenger.UI;

namespace SecureMessenger;

/// <summary>
/// Main entry point for the Secure Distributed Messenger.
///
/// Architecture Overview:
/// This application uses multiple threads to handle concurrent operations:
///
/// 1. Main Thread (UI Thread)
///    - Reads user input from console
///    - Parses commands using ConsoleUI
///    - Dispatches commands to appropriate handlers
///
/// 2. Accept Thread (Server)
///    - Runs Server to accept incoming connections
///    - Each accepted connection spawns a receive task
///
/// 3. Receive Task(s)
///    - One per connected client
///    - Reads messages from network
///    - Invokes OnMessageReceived event
///
/// 4. Client Receive Task
///    - Reads messages from server we connected to
///    - Invokes OnMessageReceived event
///
/// Thread Communication:
/// - Use events for connection/disconnection/message notifications
/// - Use CancellationToken for graceful shutdown
/// - (Optional) Use MessageQueue for more complex processing pipelines
///
/// Sprint Progression:
/// - Sprint 1: Basic threading and networking (connect, send, receive)
///             Uses simple Client/Server model
/// - Sprint 2: Add encryption (key exchange, AES encryption, signing)
/// - Sprint 3: Upgrade to peer-to-peer model with Peer class,
///             add peer discovery, heartbeat, and reconnection
/// </summary>
class Program
{
    private static Server _server = new();
    private static Client _client = new();
    private static ConsoleUI _ui = new();
    private static MessageHistory _history = new(_ui);

    // Sprint 3 additions:
    private static PeerDiscovery _peerDiscovery = new();
    private static HeartbeatMonitor _heartbeatMonitor = new();
    private static ReconnectionPolicy _reconnectionPolicy = new(_server);

    static async Task Main(string[] args)
    {
        _ui.WriteColoredLine("Secure Distributed Messenger");
        _ui.WriteColoredLine("============================");

        _client.LocalPeerId = _peerDiscovery.LocalPeerId;
        _ = _server.HeartbeatLoop(_heartbeatMonitor.HeartbeatInterval);
        _heartbeatMonitor.Start();

        // 1. Create Server for incoming connections
        // 2. Create Client for outgoing connection
        // 3. Create ConsoleUI for user interface
        // 4. (Optional) Create MessageQueue if using producer/consumer pattern

        // Server events:
        _server.OnClientConnected += peer => {
            _heartbeatMonitor.StartMonitoring(peer);
            peer.OnMessageReceived += (peer, message) => { _ = _client.HandleRawIncomingMessage(peer, message, _server); };
            peer.OnMessageReceived += (peer, message) =>
            {
                if (message.Type == MessageType.Heartbeat)
                {
                    _heartbeatMonitor.RecordHeartbeat(peer);
                }
            };
            peer.OnDisconnected += _client.RemovePeer;
            peer.OnDisconnected += _ => peer.Dispose();
            _client.BeginConnection(peer);
            _ui.DisplaySystem($"Client connected: {peer.Address}: {peer.Port}");
            _ui.ShowPrompt();
        };
        _client.OnMessageReceived += (peer, message) =>
        {
            _reconnectionPolicy.ResetAttempts(peer.Id);
            if (message.Type == MessageType.Text)
            {
                _ui.DisplayMessage(message);
                _ui.ShowPrompt();
                _history.SaveMessage(message);
            }
        };
        _client.OnPeerDiscovered += (id, addr, port) =>
        {
            if (!_client.HasPeerWithId(id))
                _ = _server.Connect(addr!.ToString(), port, id);
        };

        //PeerDiscovery Events:
        _peerDiscovery.OnPeerDiscovered += peer =>
        {
            if (!_client.HasPeerWithId(peer.Id))
                _ = _server.Connect(peer.Address!.ToString(), peer.Port, peer.Id);
        };
//         _peerDiscovery.OnPeerLost += peer =>
//         {
//             _heartbeatMonitor.StopMonitoring(peer);
//
//             //TODO
//         };

        //HeartbeatMonitor Events:
        _heartbeatMonitor.OnHeartbeatReceived += (peer, currTime) =>
        {
            peer.LastSeen = currTime;
            // _reconnectionPolicy.ResetAttempts(peer);
            // if (_client.HasPeerWithId(peerId))
            // {
            //     var peer = _client.GetPeer(peerId)!;
            //     peer.LastSeen = currTime;
            //     _reconnectionPolicy.ResetAttempts(peerId);
            // }
        };
        _heartbeatMonitor.OnConnectionFailed += peer =>
        {
            if (peer.Id != _client.LocalPeerId)
                _ = _reconnectionPolicy.TryReconnect(peer);
            peer.Stop();
            // if (_client.HasPeerWithId(peerId))
            // {
            //     var peer = _client.GetPeer(peerId)!;
            //     _ = _reconnectionPolicy.TryReconnect(peer);
            // }
        };

        //ReconnectionPolicy Events:
        // _reconnectionPolicy.OnReconnectAttempt += (peerId, attempt) =>
        // {
        //     if (_client.HasPeerWithId(peerId))
        //     {
        //         var peer = _client.GetPeer(peerId)!;
        //         peer.ReconnectAttempts = attempt;
        //     }
        // };
        // _reconnectionPolicy.OnReconnectSuccess += peerId =>
        // {
        //     if (_client.HasPeerWithId(peerId))
        //     {
        //         var peer = _client.GetPeer(peerId)!;
        //         peer.ReconnectAttempts = 0;
        //     }
        // };
        // _reconnectionPolicy.OnReconnectFailed += peerId =>
        // {
        //     if (_client.HasPeerWithId(peerId))
        //     {
        //         var peer = _client.GetPeer(peerId)!;
        //         peer.Stop();
        //     }
        // };

        Console.WriteLine("Type /help for available commands");
        Console.WriteLine();
        _ui.ShowPrompt();

        // Main loop - handle user input
        bool running = true;
        while (running)
        {
            // 1. Read a line from the console
            // 2. Skip empty input
            // 3. Parse the input using ConsoleUI.ParseCommand()
            // 4. Handle the command based on CommandType:
            //    - Connect: Call await _client.ConnectAsync(host, port)
            //    - Listen: Call _server.Start(port)
            //    - ListPeers: Display connection status
            //    - History: Show message history (Sprint 3)
            //    - Quit: Set running = false
            //    - Not a command: Send as a message

            var input = Console.ReadLine();
            if (string.IsNullOrEmpty(input))
            {
                _ui.ShowPrompt();
                continue;
            }

            CommandResult command = _ui.ParseCommand(input);

            if (command.IsCommand)
            {
                switch (command.CommandType)
                {
                    //TODO unsure of how we want to start PeerDiscovery & bootstrap
                    case CommandType.Connect:
                        {
                            bool success = Int32.TryParse(command.Args![1], out int port);
                            if (success)
                            {
                                await _server.Connect(command.Args![0], port);
                            }
                            else
                            {
                                _ui.WriteColoredLine("Invalid port number.");
                            }
                        }
                        break;
                    case CommandType.Listen:
                        if (_server.IsListening)
                        {
                            _ui.WriteColoredLine("Server is already listening.");
                        }
                        else
                        {
                            bool success = Int32.TryParse(command.Args![0], out int port);
                            if (success)
                            {
                                _server.Start(port);
                                _client.LocalPort = port;
                                try
                                {
                                    _peerDiscovery.Start(port);
                                    _ui.WriteColoredLine($"Server listening on port {port} and peer discovery active");
                                }
                                catch (SocketException e)
                                {
                                    _ui.WriteColoredLine($"Server listening on port {port}, peer discovery inactive due to: {e.Message}");
                                }
                            }
                            else
                            {
                                _ui.WriteColoredLine("Invalid port number.");
                            }
                        }
                        break;
                    case CommandType.User:
                        _client.Username = command.Args![0];
                        break;
                    case CommandType.Peers:
                        var peersList = _server.GetPeers();
                        if (peersList.Count == 0 && !_reconnectionPolicy.ZombieConnections.Any())
                        {
                            _ui.WriteColoredLine("No Connected Peers");
                        }
                        else
                        {
                            _ui.WriteColoredLine("Known Peers:");
                            foreach (Peer peer in peersList)
                            {
                                _ui.WriteColoredLine($"{peer.Name} ({peer.Address})");
                                if (peer.IsConnected) //Peer is alive
                                {
                                    _ui.WriteColoredLine($"\tStatus: Alive, Last Seen: {peer.LastSeen}");
                                } else //Peer is potentially dead, but still attempting reconnection
                                {
                                    _ui.WriteColoredLine($"\tStatus: Potentially Dead, Last Seen: {peer.LastSeen}");
                                    _ui.WriteColoredLine($"\tCurrently on Attempt #{peer.ReconnectAttempts} with last attempt at {peer.LastReconnectAttempt}");
                                }
                            }
                        }
                        break;
                    case CommandType.History:
                        _history.ShowHistory();
                        break;
                    case CommandType.Quit:
                        running = false;
                        break;
                    case CommandType.Help:
                        _ui.ShowHelp();
                        break;
                    case CommandType.Clear:
                        Console.Clear();
                        break;
                    case CommandType.Create:
                        await _client.CreateRoom(command.Args![0]);
                        break;
                    case CommandType.Join:
                        await _client.JoinRoom(command.Args![0]);
                        break;
                    case CommandType.Leave:
                        if (!await _client.LeaveRoom(command.Args![0]))
                        {
                            _ui.WriteColoredLine("Cannot leave a room that you're not already in.");
                        }
                        break;
                    case CommandType.Rooms:
                        _ui.WriteColoredLine("Joined rooms:");
                        foreach (string room in _client.Rooms)
                        {
                            Console.WriteLine("  - " + room);
                        }
                        break;
                    case CommandType.Message:
                        if (!_client.SetTarget(command.Args![0]))
                        {
                            _ui.WriteColoredLine("Cannot message non-joined target.");
                        }
                        else if (command.Args.Length >= 2) //Has optional argument of [msg]
                        {
                            await _client.Send(new Message() { Content = command.Args![1] });
                        }
                        break;
                    case CommandType.Unknown:
                        _ui.WriteColoredLine("Malformed command: /help to show help.");
                        break;
                }
            }
            else if (!_client.HasTarget)
            {
                _ui.WriteColoredLine("Cannot send message because no target for message.");
            }
            else
            {
                await _client.Send(new Message() { Content = input });
            }
            _ui.ShowPrompt();
        }

        // 1. Stop the server
        // 2. Disconnect the client
        // 3. (Sprint 3) Stop peer discovery and heartbeat monitor

        if (_server.IsListening)
        {
            _server.Stop();
            _peerDiscovery.Stop();
            _heartbeatMonitor.Stop();
        }
    }
}
