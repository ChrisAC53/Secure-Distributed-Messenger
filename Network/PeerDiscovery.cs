// Chris Carmichael
// CSCI 251 - Secure Distributed Messenger
//
// SPRINT 3: P2P & Advanced Features
// Due: Week 14 | Work on: Weeks 11-13
//
// NOTE: This file is NOT used in Sprint 1 or Sprint 2!
//
// In Sprint 1-2, users manually connect using /connect and /listen.
// In Sprint 3, this class enables automatic peer discovery:
// - Broadcasts presence on the local network via UDP
// - Discovers other messengers automatically
// - Triggers automatic connection attempts
//

using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Collections.Concurrent;
using SecureMessenger.Core;
using System.Text.Json;

namespace SecureMessenger.Network;

/// <summary>
/// Sprint 3: UDP-based peer discovery using broadcast.
/// Broadcasts presence and listens for other peers on the local network.
///
/// Discovery Protocol:
/// - Message format: "PEER:{peerId}:{tcpPort}"
/// - Example: "PEER:abc12345:5000"
/// - Broadcast every 5 seconds
/// - Peers timeout after 30 seconds of no broadcasts
/// </summary>
public class PeerDiscovery
{
    private UdpClient? _udpClient;
    private CancellationTokenSource? _cancellationTokenSource;
    private readonly ConcurrentDictionary<string, Peer> _knownPeers = new();
    private readonly int _broadcastPort = 5001;
    private Thread? _listenThread;
    private Thread? _broadcastThread;

    public event Action<Peer>? OnPeerDiscovered;
    public event Action<Peer>? OnPeerLost;

    public int TcpPort { get; private set; }
    public string LocalPeerId { get; } = Guid.NewGuid().ToString()[..8];

    /// <summary>
    /// Start broadcasting presence and listening for other peers.
    ///
    /// TODO: test
    /// 1. Store the TCP port
    /// 2. Create a new CancellationTokenSource
    /// 3. Create a UdpClient on the broadcast port
    /// 4. Enable broadcast on the UDP client
    /// 5. Create and start a thread for ListenLoop
    /// 6. Create and start a thread for BroadcastLoop
    /// 7. Start a background task for TimeoutCheckLoop
    /// </summary>
    public void Start(int tcpPort)
    {
        this.TcpPort = tcpPort;
        _cancellationTokenSource = new CancellationTokenSource();
        this._udpClient = new UdpClient(_broadcastPort); //TODO correct? feels weird
        this._udpClient.EnableBroadcast = true;
        
        //Start our threads and background tasks for looping
        this._listenThread = new Thread(ListenLoop);
        this._listenThread.Start();
        this._broadcastThread = new Thread(BroadcastLoop);
        this._broadcastThread.Start();
        _ = Task.Run(() => TimeoutCheckLoop());
    }

    /// <summary>
    /// Periodically broadcast our presence to the network.
    ///
    /// TODO: test
    /// 1. Create an IPEndPoint for broadcast (IPAddress.Broadcast, _broadcastPort)
    /// 2. Loop while cancellation not requested:
    ///    a. Create discovery message: "PEER:{LocalPeerId}:{TcpPort}"
    ///    b. Convert to bytes using UTF8 encoding
    ///    c. Send via UDP client to the broadcast endpoint
    ///    d. Handle SocketException (ignore broadcast errors)
    ///    e. Sleep for 5 seconds between broadcasts
    /// </summary>
    private void BroadcastLoop()
    {
        var endpoint = new IPEndPoint(IPAddress.Broadcast, _broadcastPort);
        while (!_cancellationTokenSource!.IsCancellationRequested)
        {
            try
            {
                var msg = new Message();
                msg.Type = MessageType.PeerDiscovery;
                msg.Content = $"PEER:{this.LocalPeerId}:{this.TcpPort}";

                var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(msg));
                this._udpClient!.Send(bytes, endpoint);
                Thread.Sleep(5000);
            } catch (SocketException)
            {
                Console.WriteLine("Network/Socket Error");
            }
        }
    }

    /// <summary>
    /// Listen for peer broadcast messages.
    ///
    /// TODO: test
    /// 1. Create an IPEndPoint for receiving (IPAddress.Any, _broadcastPort)
    /// 2. Loop while cancellation not requested:
    ///    a. Receive data from UDP client (blocks until data available)
    ///    b. Convert bytes to string using UTF8 encoding
    ///    c. If message starts with "PEER:", call ProcessDiscoveryMessage
    ///    d. Handle SocketException (ignore receive errors)
    /// </summary>
    private void ListenLoop()
    {
        var endpoint = new IPEndPoint(IPAddress.Any, _broadcastPort);
        while (!_cancellationTokenSource!.IsCancellationRequested)
        {
            try
            {
                if (this._udpClient!.Available != 0) //TODO is this best way to "block until data availible?
                {
                    var bytes = this._udpClient!.Receive(ref endpoint);
                    var msg = Encoding.UTF8.GetString(bytes);
                    if(msg.StartsWith("PEER:"))
                        ProcessDiscoveryMessage(msg, endpoint.Address);
                }
                
            } catch (SocketException)
            {
                Console.WriteLine("Network/Socket Error");
            }
        }
    }

    /// <summary>
    /// Parse a discovery message and add/update the peer.
    ///
    /// TODO: test
    /// 1. Split the message by ':' - format is "PEER:peerId:port"
    /// 2. Validate we have at least 3 parts
    /// 3. Extract peerId (parts[1]) and port (parts[2])
    /// 4. If peerId equals LocalPeerId, return (don't add ourselves)
    /// 5. Create a Peer object with the extracted info and current timestamp
    /// 6. Try to add to _knownPeers:
    ///    - If new peer, invoke OnPeerDiscovered
    ///    - If existing peer, update LastSeen timestamp
    /// </summary>
    private void ProcessDiscoveryMessage(string message, IPAddress senderAddress)
    {
        var msg = message.Split(':');
        if(msg.Length < 3)
            throw new ArgumentException($"Expected discovery message of format: \"PEER:peerId:port\", received: {message}");
        var peerId = msg[1];
        if(peerId.Equals(this.LocalPeerId)) //The peer we've descovered is ourself
            return;
        var port = int.Parse(msg[2]); //TODO parse? try parse? Convert.ToInt32?
        
        var peer = new Peer();
        peer.Id = peerId;
        peer.Port = port;
        peer.LastSeen = DateTime.Now; //TODO will this have issues if systems clocks aren't synced?
        //TODO any other info we need? names? -- maybe relay that?
        if (!_knownPeers.ContainsKey(peerId))
            OnPeerDiscovered!.Invoke(peer);
        _knownPeers.AddOrUpdate(peerId, peer, (id, oldpeer) => peer);
    }

    /// <summary>
    /// Periodically check for peers that have timed out (no broadcast in 30 seconds).
    ///
    /// TODO: test
    /// 1. Loop while cancellation not requested:
    ///    a. Define timeout as 30 seconds
    ///    b. Get current time
    ///    c. Iterate through _knownPeers
    ///    d. If (now - peer.LastSeen) > timeout:
    ///       - Remove from _knownPeers
    ///       - Invoke OnPeerLost
    ///    e. Delay 5 seconds between checks
    /// </summary>
    private async Task TimeoutCheckLoop()
    {
        while (!_cancellationTokenSource!.IsCancellationRequested)
        {
            int timeout = 30;
            var currTime = DateTime.Now;
            foreach(KeyValuePair<String, Peer> pair in _knownPeers)
            {
                //If current peer was last seen more than timeout (30) seconds ago
                if((currTime - pair.Value.LastSeen).Seconds > timeout)
                {
                    //Remove the peer and relay that it has been declared dead to other peers
                    _knownPeers.TryRemove(pair);
                    OnPeerLost?.Invoke(pair.Value);
                }
            }
            await Task.Delay(5000);
        }
        //TODO should this not be used somewhere -- like heartbeatMonitor??
    }

    /// <summary>
    /// Get list of known peers.
    /// </summary>
    public IEnumerable<Peer> GetKnownPeers()
    {
        return _knownPeers.Values.ToList();
    }

    /// <summary>
    /// Stop discovery.
    ///
    /// TODO: test
    /// 1. Cancel the cancellation token
    /// 2. Close the UDP client
    /// 3. Wait for threads to finish (with timeout)
    /// </summary>
    public void Stop()
    {
        this._cancellationTokenSource?.Cancel();
        this._udpClient?.Close();
        //TODO I assume timeout is still 30s?
        this._broadcastThread?.Join(30000);
        this._listenThread?.Join(30000);
    }
}
