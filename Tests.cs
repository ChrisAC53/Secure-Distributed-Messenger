// Logan Penza
// CSCI 251 - Secure Distributed Messenger
// Group Project

using SecureMessenger.Core;
using SecureMessenger.Network;
using SecureMessenger.Security;
using SecureMessenger.UI;

namespace SecureMessenger;

/// <summary>
/// Secondary entry point for the Secure Distributed Messenger integration testing.
/// </summary>
class Tests
{
    private static Server? _server;
    private static Client? _client;
    private static ConsoleUI? _ui;
    private static string _username = "Anonymous"; // Limit this to 16 characters

    // Sprint 3 additions:
    // private static PeerDiscovery? _peerDiscovery;
    // private static HeartbeatMonitor? _heartbeatMonitor;

    static async Task Main(string[] args)
    {
        Console.WriteLine("Messenger Tests");
        Console.WriteLine("===============");

        // TODO: Initialize components
        // 1. Create Server for incoming connections
        // 2. Create Client for outgoing connection
        // 3. Create ConsoleUI for user interface
        // 4. (Optional) Create MessageQueue if using producer/consumer pattern

        // TODO: Subscribe to events
        // Server events:
        // - _server.OnClientConnected += endpoint => { ... };
        // - _server.OnClientDisconnected += endpoint => { ... };
        // - _server.OnMessageReceived += message => { ... };
        //
        // Client events:
        // - _client.OnConnected += endpoint => { ... };
        // - _client.OnDisconnected += endpoint => { ... };
        // - _client.OnMessageReceived += message => { ... };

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
