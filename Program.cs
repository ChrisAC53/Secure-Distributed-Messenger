// Chris Carmichael, Matthew Cornell, Logan Penza
// CSCI 251 - Secure Distributed Messenger
// Group Project
//
// SPRINT 1: Threading & Basic Networking
// Due: Week 5 | Work on: Weeks 3-4
// (Continue enhancing in Sprints 2 & 3)
//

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

    // Sprint 3 additions:
    // TODO: assess if peer discovery should be owned by the server
    private static PeerDiscovery _peerDiscovery = new();
    // TODO: move heartbeat monitor to the server
    private static HeartbeatMonitor _heartbeatMonitor = new();

    static async Task Main(string[] args)
    {
        _ui.WriteColoredLine("Secure Distributed Messenger");
        _ui.WriteColoredLine("============================");

        // 1. Create Server for incoming connections
        // 2. Create Client for outgoing connection
        // 3. Create ConsoleUI for user interface
        // 4. (Optional) Create MessageQueue if using producer/consumer pattern

        // Server events:
        _server.OnClientConnected += peer => {
            _ui.DisplaySystem($"Client connected: {peer.Address}: {peer.Port}");
            _ui.ShowPrompt();
        };
        _server.OnClientDisconnected += peer => {
            _ui.DisplaySystem($"Client disconnected: {peer.Address}: {peer.Port}");
            _ui.ShowPrompt();
        };
        _server.OnMessageReceived += message => {
            _server.Broadcast(message);
        };
        //
        // Client events:
        _client.OnConnected += peer => {
            _ui.DisplaySystem($"Connected to: {peer.Address}: {peer.Port}");
            _ui.ShowPrompt();
        };
        _client.OnDisconnected += peer => {
            _ui.DisplaySystem($"Disconnected from: {peer.Address}: {peer.Port}");
            _ui.ShowPrompt();
        };
        _client.OnMessageReceived += message => {
            if (message.Type == MessageType.Text)
            {
                _ui.DisplayMessage(message);
                _ui.ShowPrompt();
            }
        };

        //PeerDiscovery Events:
        _peerDiscovery.OnPeerDiscovered += peer =>
        {
            _heartbeatMonitor?.StartMonitoring(peer.Id); //TODO this should only occur if we actually want to connect?
            //TODO
        };
        _peerDiscovery.OnPeerLost += peer =>
        {
            _heartbeatMonitor?.StopMonitoring(peer.Id);
            //TODO
        };
        //HeartbeatMonitor Events:
        _heartbeatMonitor.OnConnectionFailed += peerId =>
        {
            //TODO
        };
        _heartbeatMonitor.OnHeartbeatReceived += peerId =>
        {
            //TODO peer
            //TODO
        };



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
                        if (_client.IsConnected)
                        {
                            _ui.WriteColoredLine("Client is already connected.");
                        }
                        else
                        {
                            int port = 0;
                            bool success = Int32.TryParse(command.Args![1], out port);
                            if (success)
                            {
                                await _client.ConnectAsync(command.Args![0], port);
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
                            int port = 0;
                            bool success = Int32.TryParse(command.Args![0], out port);
                            if (success)
                            {
                                _server.Start(port);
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
                    case CommandType.Peers: //TODO
                        _ui.WriteColoredLine("/peers not implemented until Sprint 3.");
                        break;
                    case CommandType.History: //TODO
                        _ui.WriteColoredLine("/history not implemented until Sprint 3.");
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
                        if (_client.IsConnected)
                        {
                            _client.CreateRoom(command.Args![0]);
                        } else
                        {
                            _ui.WriteColoredLine("Cannot join a room because client is disconnected.");
                        }
                        break;
                    case CommandType.Join:
                        if (_client.IsConnected)
                        {
                            _client.JoinRoom(command.Args![0]);
                        } else
                        {
                            _ui.WriteColoredLine("Cannot join a room because client is disconnected.");
                        }
                        break;
                    case CommandType.Leave:
                        if (_client.IsConnected)
                        {
                            if (!_client.LeaveRoom(command.Args![0]))
                            {
                                _ui.WriteColoredLine("Cannot leave a room that you're not already in.");
                            }
                        } else
                        {
                            _ui.WriteColoredLine("Cannot join a room because client is disconnected.");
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
                        if (_client.IsConnected)
                        {
                            if (!_client.SetTarget(command.Args![0]))
                            {
                                _ui.WriteColoredLine("Cannot message non-joined target.");
                            }
                            if (command.Args.Length >= 2) //Has optional argument of [msg]
                            {
                                Message msg = new();
                                msg.Content = input;
                                _client.Send(msg);
                            }
                        } else
                        {
                            _ui.WriteColoredLine("Cannot join a room because client is disconnected.");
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
            else if (_client.IsConnected)
            {
                Message msg = new();
                msg.Content = input;
                _client.Send(msg);
            }
            else
            {
                _ui.WriteColoredLine("Cannot send message because client is disconnected.");
            }
            _ui.ShowPrompt();
        }

        // 1. Stop the server
        // 2. Disconnect the client
        // 3. (Sprint 3) Stop peer discovery and heartbeat monitor
        //TODO implement sprint 3

        if (_server.IsListening)
        {
            _server.Stop();
        }
        if (_client.IsConnected)
        {
            _client.Disconnect();
        }
    }
}
