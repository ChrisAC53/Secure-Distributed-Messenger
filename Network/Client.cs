// Logan Penza
// CSCI 251 - Secure Distributed Messenger
//
// SPRINT 1: Threading & Basic Networking
// Due: Week 5 | Work on: Weeks 3-4
//
// KEY CONCEPTS USED IN THIS FILE:
//   - TcpClient: initiates outgoing connections (see HINTS.md)
//   - async/await: ConnectAsync, ReadAsync, WriteAsync
//   - NetworkStream: read/write bytes over network
//   - Length-prefix framing: 4-byte length + JSON payload
//
// CLIENT vs SERVER:
//   - Server (Server.cs) waits for others to connect TO it
//   - Client (this file) connects TO other servers
//   - Test: Terminal 1 runs /listen, Terminal 2 runs /connect
//
// SPRINT PROGRESSION:
//   - Sprint 1: Basic client for outgoing connections (this file)
//   - Sprint 2: Add encryption to message sending/receiving
//   - Sprint 3: Refactor to track connections as Peer objects,
//               integrate with PeerDiscovery for automatic connections
//

using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using SecureMessenger.Core;
using SecureMessenger.Security;

namespace SecureMessenger.Network;

/// <summary>
/// TCP client that connects to a server and handles message sending/receiving.
///
/// In Sprint 1-2, this handles a single outgoing connection.
///
/// In Sprint 3, connections are upgraded to "peers" with:
/// - Richer state tracking (see Peer.cs)
/// - Automatic reconnection on disconnect
/// - Integration with PeerDiscovery
/// </summary>
public class Client
{
	private readonly RsaEncryption _rsaEncryption = new();
    public string Username { get; set; } = "User";
    private string? _target;
    private readonly Lock _clientsLock = new();
    private readonly Dictionary<string, Peer> _byIdLookup = [];
    private readonly Dictionary<string, Peer> _byNameLookup = [];
    private readonly Dictionary<string, HashSet<string>> _roomMembers = [];

    public event Action<Peer, Message> OnMessageReceived;
    public event Action<string, IPAddress, int>? OnPeerDiscovered;

    public bool HasTarget => _target is not null;
    public Dictionary<string, HashSet<string>>.KeyCollection Rooms => _roomMembers.Keys;
    public string? LocalPeerId { get; set; }
    public int LocalPort { get; set; }

    public Client()
    {
        OnMessageReceived += HandleValidIncomingMessage;
    }

    /// <summary>
    /// Send a message to a peer.
    ///
    /// This doesn't need to change the target or look at rooms, but it should
    /// ensure that we have a signature on the message and encrypt its content
    /// if we have a session key.
    /// </summary>
    private async Task SendTo(Peer peer, Message message)
    {
        if (peer.AesKey is not null && message.EncryptedContent is null)
        {
            message.EncryptedContent = new AesEncryption(peer.AesKey).Encrypt(message.Content);
            message.Content = "";
        }
        _rsaEncryption!.Signer.SignMessage(message);
        await peer.Send(message);
    }

    /// <summary>
    /// Send a message to the server.
    ///
    /// TODO: Implement the following:
    /// 1. Check if connected - if not, log error and return
    /// 2. Serialize the message to JSON using JsonSerializer.Serialize
    /// 3. Convert to bytes using Encoding.UTF8.GetBytes
    /// 4. Create a 4-byte length prefix using BitConverter.GetBytes
    /// 5. Write the length prefix to the stream
    /// 6. Write the payload to the stream
    /// 7. Handle exceptions
    ///
    /// Sprint 2: Add encryption before serialization
    /// Sprint 3: Will send to Peer instead of raw stream
    /// </summary>
    public Task Send(Message message)
    {
        if (String.IsNullOrEmpty(message.Sender))
            message.Sender = this.Username;
        message.TargetPeerId ??= this._target;

        lock (_clientsLock)
        {
            switch (message.TargetPeerId![0])
            {
                case '#':
                    if (_roomMembers.TryGetValue(message.TargetPeerId, out var peers))
                    {
                        List<Task> tasks = [];
                        foreach (var peerId in peers)
                            if (_byIdLookup.TryGetValue(peerId, out var peer))
                            {
                                var copy = new Message()
                                {
                                    Type = message.Type,
                                    Sender = message.Sender,
                                    Content = message.Content,
                                    TargetPeerId = peerId,
                                };
                                tasks.Add(SendTo(peer, copy));
                            }
                        return Task.WhenAll(tasks);
                    }
                    break;
                case '@':
                    {
                        if (_byNameLookup.TryGetValue(message.TargetPeerId[1..], out var peer))
                            return SendTo(peer, message);
                    }
                    break;
                default:
                    {
                        if (_byIdLookup.TryGetValue(message.TargetPeerId, out var peer))
                            return SendTo(peer, message);
                    }
                    break;
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Create a room, or join it if it doesn't exist.
    ///
    /// This method creates an entry with a new session key in the session keys
    /// dictionary, then attempts to join the room (which, if done successfully,
    /// will overwrite the session key for the room).
    /// </summary>
    public Task CreateRoom(string name)
    {
        return JoinRoom(name);
    }

    /// <summary>
    /// Join an existing room.
    ///
    /// This method begins the key exchange with a room, which upon successful
    /// completion, creates (or overwrites) the entry for a room in the session
    /// keys dictionary.
    /// </summary>
    public Task JoinRoom(string name)
    {
        if (name[0] != '#') //If not already prepended with '#', prepend it
            name = '#' + name;
        lock (_clientsLock)
        {
            if (_roomMembers.TryAdd(name, []))
            {
                List<Task> tasks = [];
                foreach (var peer in _byIdLookup.Values)
                {
                    var message = new Message()
                    {
                        Type = MessageType.RoomChange,
                        Content = "+" + name[1..]
                    };
                    tasks.Add(SendTo(peer, message));
                }
                return Task.WhenAll(tasks);
            }
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// Leave a room.
    ///
    /// Removing the given name entry for the room from the session
    /// keys dictionary. If the entry was not present, this returns false.
    /// </summary>
    public async Task<bool> LeaveRoom(string name)
    {
		if(name[0] != '#') //If not already prepended with '#', prepend it
			name = '#' + name;
        if (_target == name)
            _target = null;

        bool left;
        HashSet<string>? members;
        lock (_clientsLock)
        {
            left = _roomMembers.Remove(name, out members);
        }
        if (left)
        {
            List<Task> tasks = [];
            lock (_clientsLock)
            {
                var message = new Message()
                {
                    Type = MessageType.RoomChange,
                    Content = "-" + name[1..]
                };
                foreach (var peerId in members!)
                    if (_byIdLookup.TryGetValue(peerId, out var peer))
                        tasks.Add(SendTo(peer, message));
            }
            await Task.WhenAll(tasks);
        }
        return left;
    }

    /// <summary>
    /// Set the target for messages.
    ///
    /// If the target is a room (with a leading "#"), this checks if the room has
    /// already been joined and returns false if it hasn't. Otherwise, (if the target
    /// is a user), this begins a key exchange with the user as a target.
    /// </summary>
    public bool SetTarget(string target)
    {
        // TODO: this should check our named members instead of session keys
        // if we're already listening then we don't need to reexchange keys
        lock (_clientsLock)
        {
            if (target[0] == '@' && _byNameLookup.ContainsKey(target[1..]))
            {
                _target = target;
                return true;
            }
            if (target[0] == '#' && _roomMembers.ContainsKey(target))
            {
                _target = target;
                return true;
            }
            if (_byIdLookup.ContainsKey(target))
            {
                _target = target;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Begin a connection to a peer.
    ///
    /// If we're initiating the connection, we need to send our public key to the
    /// peer. Otherwise, this can be a no-op.
    /// </summary>
    public void BeginConnection(Peer peer)
    {
        if (peer.Id.Length > 0)
        {
            // this is tentative, we'll add more concretely during the key exchange/peer discovery step
            _byIdLookup.TryAdd(peer.Id, peer);
        }
        if (peer.LocallyInitiated)
        {
            var msg = new Message()
            {
                Type = MessageType.KeyExchange,
                PublicKey = _rsaEncryption!.ExportPublicKey(),
            };
            // intentionally fire-and-forget this message
            // if it fails, our connection will close, and we don't care
            _ = SendTo(peer, msg);
        }
    }

    /// <summary>
    /// Handle incoming messages.
    ///
    /// This method is meant to be called in an event handler. See the comment
    /// in the body for more details.
    /// </summary>
    public async Task HandleRawIncomingMessage(Peer peer, Message message, Server server)
    {
        // - For a Heartbeat message, no work needs to be done (handled by the Server)
        // - For a KeyExchange, there are two cases:
        //   - If the connection was LocallyInitialized, the message should have
        //     an encrypted session key, and we should move on to peer discovery
        //   - If it wasn't, then we should generate and encrypt a session key,
        //     then immediately send a peer discovery message after
        // - At this point we should verify the message and decrypt it, then pass it on
        if (message.Type == MessageType.KeyExchange)
        {
            if (message.PublicKey is null || peer.PublicKey is not null || peer.AesKey is not null)
            {
                // no public key? key exchange already happened? something has gone terribly wrong
                peer.Stop();
                return;
            }
            if (!_rsaEncryption.Signer.VerifyMessage(message, message.PublicKey))
            {
                // you aren't who you say you are >:(
                return;
            }
            peer.PublicKey = message.PublicKey;
            if (peer.LocallyInitiated)
            {
                // we initialized the connection and have already sent our public
                // key, so we should have a session key in this message.
                try
                {
                    peer.AesKey = _rsaEncryption!.DecryptSessionKey(message.EncryptedContent!);
                }
                catch
                {
                    peer.Stop();
                    return;
                }
            }
            else
            {
                // we need to generate a session key here and send it across
                peer.AesKey = AesEncryption.GenerateKey();
                byte[] content = _rsaEncryption!.EncryptSessionKey(peer.AesKey, peer.PublicKey);
                var keyExMsg = new Message()
                {
                    Type = MessageType.KeyExchange,
                    PublicKey = _rsaEncryption!.ExportPublicKey(),
                    EncryptedContent = content
                };
                await SendTo(peer, keyExMsg);
            }
            StringBuilder contentBuilder = new($"{Username};{LocalPeerId};{LocalPort}");
            foreach (var room in _roomMembers.Keys)
            {
                contentBuilder.Append(';');
                contentBuilder.Append(room);
            }
            server.AugmentPeerDiscoveryContent(contentBuilder);
            var peerDiscMsg = new Message()
            {
                Type = MessageType.PeerDiscovery,
                Content = contentBuilder.ToString()
            };
            await SendTo(peer, peerDiscMsg);
        }
        // if this is not a key exchange, we should attempt to sign and decrypt it
        else if (peer.PublicKey is not null && peer.AesKey is not null && _rsaEncryption!.Signer.VerifyMessage(message, peer.PublicKey!))
        {
            if (message.EncryptedContent is not null && message.Content == "")
            {
                message.Content = new AesEncryption(peer.AesKey).Decrypt(message.EncryptedContent);
            }
            OnMessageReceived.Invoke(peer, message);
        }
    }

    /// <summary>
    /// Handle a raw, decrypted incoming message.
    ///
    /// This is primarily for peer discovery, but could be used for additional
    /// message types if we need them.
    /// </summary>
    private void HandleValidIncomingMessage(Peer peer, Message message)
    {
        // TODO: implement
        // - For a PeerDiscovery message, we should:
        //   - Validate its signature and decrypt it
        //   - Invoke an event to notify the server that we have new endpoints
        //   - Try to use the username and user ID to insert into our map
        //     - It's at this point that we determine which connection to keep
        //       if we have a conflict
        //     - If the existing connection was initiated by the node with the
        //       lower ID, we keep the older one
        //     - If the existing connection was initiated by the node with the
        //       higher ID, we replace it with the new one
        switch (message.Type)
        {
            case MessageType.PeerDiscovery:
                // there's a lot that can go wrong with indexing that I don't care to handle individually
                try
                {
                    string[] lines = message.Content.Split('\n');
                    string[] fields = lines[0].Split(';');
                    if (fields.Length < 3)
                        throw new InvalidDataException();
                    if (!Int32.TryParse(fields[2], out int port))
                        throw new InvalidDataException();
                    string username = fields[0];
                    string id = fields[1];
                    peer.Name = username;
                    peer.Id = id;
                    if (peer.Port == 0)
                        peer.Port = port;
                    InsertPeer(peer);
                    lock (_clientsLock)
                    {
                        for (int i = 2; i < fields.Length; ++i)
                        {
                            if (_roomMembers.TryGetValue(fields[i], out var members))
                                members.Add(peer.Id);
                        }
                    }
                    for (int i = 1; i < lines.Length; ++i)
                    {
                        fields = lines[i].Split(';');
                        if (fields.Length != 3)
                            continue;
                        string peerId = fields[0];
                        if (peerId == "" || HasPeerWithId(peerId))
                            continue;
                        if (!IPAddress.TryParse(fields[1], out var addr) || !Int32.TryParse(fields[2], out port))
                            throw new InvalidDataException();
                        OnPeerDiscovered?.Invoke(peerId, addr, port);
                    }
                }
                catch
                {
                    peer.Stop();
                }
                break;
            case MessageType.RoomChange:
                if (message.Content.Length > 0)
                {
                    var roomName = '#' + message.Content[1..];
                    lock (_clientsLock)
                    {
                        if (_roomMembers.TryGetValue(roomName, out var room))
                        {
                            switch (message.Content[0])
                            {
                                case '+':
                                    room.Add(peer.Id);
                                    _ = SendTo(peer, new Message() { Type = MessageType.RoomChange, Content = roomName });
                                    break;
                                case '-':
                                    room.Remove(peer.Id);
                                    break;
                                case '#':
                                    room.Add(peer.Id);
                                    break;
                            }
                        }
                    }
                }
                break;
        }
    }

    /// <summary>
    /// Add a peer to our dictionaries, potentially closing it or an existing connection.
    /// </summary>
    private void InsertPeer(Peer peer)
    {
        lock (_clientsLock)
        {
            if (_byIdLookup.TryGetValue(peer.Id, out var idMatch))
            {
                if (idMatch != peer)
                {
                    string oldInit = idMatch.LocallyInitiated ? LocalPeerId! : idMatch.Id;
                    string newInit = peer.LocallyInitiated ? LocalPeerId! : peer.Id;
                    if (newInit.CompareTo(oldInit) >= 0)
                    {
                        peer.Stop();
                        return;
                    }
                    idMatch.Stop();
                    _byIdLookup[peer.Id] = peer;
                }
            }
            else
            {
                _byIdLookup.Add(peer.Id, peer);
            }
            // If we already knew someone by a name, we shouldn't overwrite our connection with them
            // We should, however, do so if we're replacing the connection that we just stopped
            if (!(_byNameLookup.TryGetValue(peer.Name, out var nameMatch) && nameMatch != idMatch))
                _byNameLookup[peer.Name] = peer;
        }
    }

    /// <summary>
    /// Check if we have a peer with an ID.
    /// </summary>
    public bool HasPeerWithId(string id)
    {
        return id == LocalPeerId || _byIdLookup.ContainsKey(id);
    }

    /// <summary>
    /// If we have peer with ID, return corresponding peer
    /// </summary>
    public Peer? GetPeer(string id)
    {
        lock (_clientsLock)
        {
            if(_byIdLookup.TryGetValue(id, out var peer))
                return peer;
        }
        return null;
    }

    /// <summary>
    /// Remove a peer from our lookups.
    /// </summary>
    public void RemovePeer(Peer peer)
    {
        lock (_clientsLock)
        {
            if (_byIdLookup.TryGetValue(peer.Id, out var p2) && p2 == peer)
                _byIdLookup.Remove(peer.Id);
            if (_byNameLookup.TryGetValue(peer.Name, out p2) && p2 == peer)
                _byNameLookup.Remove(peer.Id);
        }
    }
}
