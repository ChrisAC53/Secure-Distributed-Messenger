// Chris Carmichael, Logan Penza
// CSCI 251 - Secure Distributed Messenger
//
// SPRINT 1: Threading & Basic Networking
// Due: Week 5 | Work on: Weeks 3-4
//
// KEY CONCEPTS USED IN THIS FILE:
//   - TcpListener: accepts incoming connections (see HINTS.md)
//   - Threads/Tasks: accept loop runs on background thread
//   - Events (Action<T>): notify Program.cs when things happen
//   - Locking: protect _clients list from concurrent access
//
// SPRINT PROGRESSION:
//   - Sprint 1: Basic server with client connections (this file)
//   - Sprint 2: Add encryption to message sending/receiving
//   - Sprint 3: Refactor to use Peer class for richer connection tracking,
//               add heartbeat monitoring and reconnection support
//

using System.Net;
using System.Net.Sockets;
using SecureMessenger.Core;
using System.Text.Json;
using System.Text;

namespace SecureMessenger.Network;

/// <summary>
/// TCP server that listens for incoming connections.
///
/// In Sprint 1-2, we use simple client/server terminology:
/// - Server listens for incoming connections
/// - Connected parties are tracked as "clients"
///
/// In Sprint 3, this evolves to peer-to-peer:
/// - Connections become "peers" with richer state (see Peer.cs)
/// - Add peer discovery, heartbeats, and reconnection
/// </summary>
public class Server
{
    private TcpListener? _listener;
    private readonly List<Peer> _clients = new();
    private readonly object _clientsLock = new();
    private CancellationTokenSource? _cancellationTokenSource;

    // Events: invoke these with OnXxx?.Invoke(...) when something happens
    // Program.cs subscribes with: server.OnXxx += (args) => { ... };
    public event Action<Peer>? OnClientConnected;      // endpoint string, e.g. "192.168.1.5:54321"


    public int Port { get; private set; }
    public bool IsListening { get; private set; }

    /// <summary>
    /// Start listening for incoming connections on the specified port.
    ///
    /// TODO: test
    /// 1. Store the port number in the Port property
    /// 2. Create a new CancellationTokenSource
    /// 3. Create a TcpListener on IPAddress.Any and the specified port
    /// 4. Call Start() on the listener
    /// 5. Set IsListening to true
    /// 6. Start AcceptClientsAsync on a background Task
    /// 7. Print a message indicating the server is listening
    /// </summary>
    public void Start(int port)
    {
        // TODO: start the reconnection policy, heartbeat monitor, and peer discovery (if used)
        // start heartbeat loop
        Port = port;
        _cancellationTokenSource = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start();
        IsListening = true;
        _ = Task.Run(() => AcceptClientsAsync());
        Console.WriteLine("The Server is Listening");
    }

    /// <summary>
    /// Main loop that accepts incoming connections.
    ///
    /// TODO: test
    /// 1. Loop while cancellation is not requested
    /// 2. Use await _listener.AcceptTcpClientAsync(_cancellationTokenSource.Token)
    /// 3. Get the endpoint string from client.Client.RemoteEndPoint
    /// 4. Add the client to _clients (with proper locking)
    /// 5. Invoke OnClientConnected event with the endpoint
    /// 6. Start ReceiveFromClientAsync for this client on a background Task
    /// 7. Catch OperationCanceledException (normal shutdown - just break)
    /// 8. Catch other exceptions and log them
    /// </summary>
    private async Task AcceptClientsAsync()
    {
        while (!(_cancellationTokenSource!.IsCancellationRequested))
        {
            try
            {
                //TODO create peer?
                TcpClient client = await _listener!.AcceptTcpClientAsync(_cancellationTokenSource!.Token); //We are now forgiven if we are null
                RegisterPeer(client, false, "");
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception e)
            {
                Console.WriteLine(e.ToString());
            }
        }
    }

    /// <summary>
    /// Create a peer, wire event handlers, and begin event loops.
    /// </summary>
    private void RegisterPeer(TcpClient client, bool locallyInit, string id)
    {
        var ep = client.Client.RemoteEndPoint as IPEndPoint;
        var peer = new Peer()
        {
            Id = id,
            Client = client,
            Stream = client.GetStream(),
            Address = ep!.Address,
            Port = ep!.Port,
            LocallyInitiated = locallyInit,
        };
        peer.OnDisconnected += RemovePeer;
        _ = Task.Run(() => peer.ReceiveAsync());
        lock (_clientsLock)
        {
            _clients.Add(peer);
        }
        OnClientConnected?.Invoke(peer);
    }

    public void RemovePeer(Peer peer)
    {
        lock (_clientsLock)
        {
            _clients.Remove(peer);
        }
    }

    public List<Peer> GetPeers()
    {
        lock (_clientsLock)
        {
            return new List<Peer>(_clients);
        }
    }

    /// <summary>
    /// Connect to an endpoint, create a peer, and add it to the peer list.
    ///
    /// This should also invoke the OnClientConnected event so the client is made aware.
    /// </summary>
    public async Task<bool> Connect(string host, int port, string id = "")
    {
        TcpClient client = new();
        try { await client.ConnectAsync(host, port); }
        catch (SocketException e)
        {
            Console.WriteLine(e.Message);
            return false;
        }
        RegisterPeer(client, true, id); //TODO check if already connection previously?
        return true;
    }

    /// <summary>
    /// Send a message to all connected clients (broadcast).
    ///
    /// TODO: test
    /// 1. Serialize the message to JSON using JsonSerializer.Serialize
    /// 2. Convert to bytes using Encoding.UTF8.GetBytes
    /// 3. Create a 4-byte length prefix using BitConverter.GetBytes
    /// 4. Get a copy of _clients (with proper locking)
    /// 5. For each connected client:
    ///    a. Get the NetworkStream
    ///    b. Write the length prefix (4 bytes)
    ///    c. Write the payload
    /// 6. Handle exceptions for individual clients (don't stop broadcast)
    /// </summary>
    public void Broadcast(Message message)
    {
        // TODO: we probably need this for heartbeats and room changes, but it
        // should be as simple as just iterating through our list
        // TODO: do we need encryption on those messages?
        var msgJson = JsonSerializer.Serialize(message);
        var bytes = Encoding.UTF8.GetBytes(msgJson);
        var lenBytes = BitConverter.GetBytes(bytes.Length);
        lock (_clientsLock)
        {
            foreach (Peer c in _clients)
            {
                try
                {
                    var s = c.Stream!;
                    s.Write(lenBytes, 0, 4);
                    s.Write(bytes, 0, bytes.Length);
                }
                catch (ObjectDisposedException)
                {
                    RemovePeer(c);
                }
                catch (IOException) { }
            }
        }
    }

    /// <summary>
    /// Augment the content of a PeerDiscovery message with the serialized peer information.
    /// </summary>
    public void AugmentPeerDiscoveryContent(StringBuilder builder)
    {
        lock (_clientsLock)
        {
            foreach (Peer peer in _clients)
                builder.Append($"\n{peer.Id};{peer.Address};{peer.Port}");
        }
    }

    /// <summary>
    /// Stop the server and close all connections.
    ///
    /// TODO: Test
    /// 1. Cancel the cancellation token
    /// 2. Stop the listener
    /// 3. Set IsListening to false
    /// 4. Close all clients (with proper locking)
    /// 5. Clear the _clients list
    /// </summary>
    public void Stop()
    {
        _cancellationTokenSource?.Cancel();
        _listener?.Stop();
        IsListening = false;

        lock (_clientsLock)
        {
            foreach (Peer curr in _clients)
            {
                curr.Dispose();
            }
            _clients.Clear();
        }
    }

    /// <summary>
    /// Get the count of currently connected clients.
    /// </summary>
    public int ClientCount
    {
        get
        {
            lock (_clientsLock)
            {
                return _clients.Count;
            }
        }
    }
}
