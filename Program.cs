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

    // TODO: Declare your components as fields for access across methods
    // Sprint 1-2 components:
    // private static Server? _server;
    // private static Client? _client;
    // private static ConsoleUI? _ui;
    // private static string _username = "User"; // Limit this to 16 characters
    //
    // Sprint 3 additions:
    // private static PeerDiscovery? _peerDiscovery;
    // private static HeartbeatMonitor? _heartbeatMonitor;

    static async Task Main(string[] args)
    {
        Console.WriteLine("Secure Distributed Messenger");
        Console.WriteLine("============================");

        // TODO: Initialize components
        // 1. Create Server for incoming connections
        // 2. Create Client for outgoing connection
        // 3. Create ConsoleUI for user interface
        // 4. (Optional) Create MessageQueue if using producer/consumer pattern

        // TODO: Subscribe to events
        // Server events:
        _server.OnClientConnected += endpoint => {
            _ui.DisplaySystem($"Client connected: {endpoint}");
        };
        _server.OnClientDisconnected += endpoint => {
            _ui.DisplaySystem($"Client disconnected: {endpoint}");
        };
        _server.OnMessageReceived += message => {
            _ui.DisplayMessage(message);
            _server.Broadcast(message);
        };
        //
        // Client events:
        _client.OnConnected += endpoint => {
            _ui.DisplaySystem($"Connected to: {endpoint}");
        };
        _client.OnDisconnected += endpoint => {
            _ui.DisplaySystem($"Disconnected from: {endpoint}");
        };
        _client.OnMessageReceived += message => {
            _ui.DisplayMessage(message);
        };



        Console.WriteLine("Type /help for available commands");
        Console.WriteLine();

        // Main loop - handle user input
        bool running = true;
        while (running)
        {
            // TODO: Implement the main input loop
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
            if (string.IsNullOrEmpty(input)) continue;

            CommandResult command = _ui.ParseCommand(input);

            if (command.IsCommand)
            {
                switch (command.CommandType)
                {
                    case CommandType.Connect:
                        if (_client.IsConnected)
                        {
                            Console.WriteLine("Client is already connected.");
                        }
                        else
                        {
                            int port = 0;
                            bool success = Int32.TryParse(command.Args[1], out port);
                            if (success)
                            {
                                await _client.ConnectAsync(command.Args[0], port);
                            }
                            else
                            {
                                Console.WriteLine("Invalid port number.");
                            }
                        }
                        break;
                    case CommandType.Listen:
                        if (_server.IsListening)
                        {
                            Console.WriteLine("Server is already listening.");
                        }
                        else
                        {
                            int port = 0;
                            bool success = Int32.TryParse(command.Args[0], out port);
                            if (success)
                            {
                                _server.Start(port);
                            }
                            else
                            {
                                Console.WriteLine("Invalid port number.");
                            }
                        }
                        break;
                    case CommandType.Peers:
                        Console.WriteLine("/peers not implemented until Sprint 3.");
                        break;
                    case CommandType.History:
                        Console.WriteLine("/history not implemented until Sprint 3.");
                        break;
                    case CommandType.Quit:
                        running = false;
                        break;
                    case CommandType.Help:
                        _ui.ShowHelp();
                        break;
                }
            }
            else if (_client.IsConnected)
            {
                Message msg = new();
                msg.Content = input;
                _client.Send(msg);
            }
            else
            {
                Console.WriteLine("Cannot send message because client is disconnected.");
            }
        }

        // TODO: Implement graceful shutdown
        // 1. Stop the server
        // 2. Disconnect the client
        // 3. (Sprint 3) Stop peer discovery and heartbeat monitor

        Console.WriteLine("Goodbye!");
    }

    // TODO: Add helper methods as needed
    // Examples:
    // - HandleListen(string[] args) - start the server
    // - HandleConnect(string[] args) - connect to a server
    // - HandlePeers() - show connection status
    // - SendMessage(string content) - send to all connections
}
