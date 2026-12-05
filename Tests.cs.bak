// Logan Penza
// CSCI 251 - Secure Distributed Messenger
// Group Project

// using SecureMessenger.Core;
using SecureMessenger.Network;
// using SecureMessenger.Security;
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

    public static async void RunTests()
    {
        Console.WriteLine("Messenger Tests");
        Console.WriteLine("===============");

        // Initialization
        _server = new Server();
        _client = new Client();
        _server.Start(33333);
        await _client.ConnectAsync("127.0.0.1", 33333);

        // TODO
        _server.OnClientConnected += (endpoint) => { /* new connection */ };
        _server.OnClientDisconnected += (endpoint) => { /* client left */ };
        _server.OnMessageReceived += (message) => { /* got message */ };

        _client.OnConnected += (endpoint) => { /* connected to server */ };
        _client.OnDisconnected += (endpoint) => { /* disconnected */ };
        _client.OnMessageReceived += (message) => { /* got message */ };

        // Tests
        (int passed, int failed) count = (0, 0);
        var tests = new Func<int>[] {
            // Insert testing methods here
            FailTest,
            SucceedTest,
            ErrorTest,
        };

        foreach (Func<int> a in tests)
        {
            int exitCode;
            try { exitCode = a(); }
            catch
            {
                count.failed++;
                Console.WriteLine("Failed test: " + a.Method.Name);
                continue;
            }

            if (exitCode == 0) count.passed++;
            else
            {
                count.failed++;
                Console.WriteLine("Failed test: " + a.Method.Name);
            }
        }

        // Cleanup
        _server.Stop();
        _client.Disconnect();

        Console.WriteLine($"Passed {count.passed}; Failed {count.failed}");
    }

    static int SucceedTest()
    {
        return 0;
    }

    static int FailTest()
    {
        return 1;
    }

    static int ErrorTest()
    {
        throw new EntryPointNotFoundException("This is a random exception");
    }
}
