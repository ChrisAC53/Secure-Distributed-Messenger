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
    // TODO: delete once more confident in refactor
    // private TcpClient? _client;
    // private NetworkStream? _stream;
    // private readonly CancellationTokenSource _cancellationTokenSource = new();
	private readonly RsaEncryption _rsaEncryption = new();
    public string Username { get; set; } = "User";
    private string? _target;
    // private Dictionary<string, byte[]> _sessionKeys = new();
    private readonly Lock _clientsLock = new();
    private readonly Dictionary<string, Peer> _byIdLookup = [];
    private readonly Dictionary<string, Peer> _byNameLookup = [];
    private readonly Dictionary<string, HashSet<string>> _roomMembers = [];

    // TODO: do we need these in our lifecycle?
    // public event Action<Peer>? OnConnected;
    // public event Action<Peer>? OnDisconnected;
    public event Action<Peer, Message> OnMessageReceived;
    public event Action<string, IPAddress, int>? OnPeerDiscovered;

    public bool HasTarget => _target is not null;
    public Dictionary<string, HashSet<string>>.KeyCollection Rooms => _roomMembers.Keys;
    public string? LocalPeerId { get; set; }

    public Client()
    {
        OnMessageReceived += HandleValidIncomingMessage;
    }

    /// <summary>
    /// Receive loop - runs on background thread.
    /// Uses length-prefix framing: 4 bytes for length, then JSON payload.
    ///
    /// TODO: Implement Sprint 3
    /// 1. Create a 4-byte buffer for reading message length
    /// 2. Loop while not cancelled and client is connected:
    ///    a. Read 4 bytes for the message length
    ///    b. If bytesRead == 0, server disconnected - break
    ///    c. Convert bytes to int using BitConverter.ToInt32
    ///    d. Validate length (> 0 and < 1,000,000)
    ///    e. Create a buffer for the message payload
    ///    f. Read the full payload (may require multiple reads)
    ///    g. Convert to string using Encoding.UTF8.GetString
    ///    h. Deserialize JSON to Message using JsonSerializer.Deserialize
    ///    i. Invoke OnMessageReceived event
    /// 3. Catch OperationCanceledException (normal shutdown)
    /// 4. Catch other exceptions and log them
    /// 5. In finally block, invoke OnDisconnected event
    ///
    /// Sprint 3: Will be enhanced to update Peer.LastSeen and
    /// trigger reconnection attempts on unexpected disconnect.
    /// </summary>
    // TODO: remove when confident in Peer
    //     private async Task ReceiveAsync()
    //     {
    //         if (_stream is null)
    //             throw new InvalidOperationException("Cannot have null input stream before calling `ReceiveAsync()`");
    //         if (_serverEndpoint is null)
    //             throw new InvalidOperationException("Cannot have null endpoint before calling `ReceiveAsync()`");
    //
    //         const int bufLen = 1024;
    //         try
    //         {
    //             while (IsConnected)
    //             {
    //                 var lengthBuf = new byte[4];
    //                 for (int lenBytesRead = 0; lenBytesRead < 4;)
    //                 {
    //                     int numRead = await _stream.ReadAsync(lengthBuf, lenBytesRead, 4 - lenBytesRead, _cancellationTokenSource!.Token);
    //                     if (numRead == 0)
    //                         throw new OperationCanceledException();
    //
    //                     lenBytesRead += numRead;
    //                 }
    //                 int length = BitConverter.ToInt32(lengthBuf);
    //                 if (length <= 0 || 1_000_000 <= length)
    //                     throw new InvalidDataException("Length of received message invalid: " + length);
    //
    //                 var msgBuf = new byte[bufLen];
    //                 StringBuilder msg = new();
    //                 for (int totalReceived = 0, received = 0; totalReceived < length; totalReceived += received)
    //                 {
    //                     received = await _stream.ReadAsync(msgBuf, 0, Math.Min(bufLen, length - totalReceived), _cancellationTokenSource!.Token);
    //                     if (received > bufLen)
    //                         throw new IOException("Received more bytes than expected");
    //                     if (received == 0)
    //                         break;
    //
    //                     msg.Append(Encoding.UTF8.GetString(msgBuf, 0, received));
    //                 }
    //
    //                 var msgStr = msg.ToString().TrimEnd('\0');
    //                 Message? jsonMsg = JsonSerializer.Deserialize<Message>(msgStr);
    //                 if (jsonMsg is null)
    //                     throw new InvalidDataException("Malformed received message: " + msgStr);
    //                 if (_rsaEncryption!.Signer.VerifyMessage(jsonMsg) && decryptMessage(jsonMsg))
    //                     OnMessageReceived?.Invoke(jsonMsg);
    //             }
    //         }
    //         catch (OperationCanceledException) { }
    //         catch (Exception e)
    //         {
    //             Console.WriteLine(e.Message);
    //         }
    //         finally
    //         {
    //             OnDisconnected?.Invoke(_serverEndpoint);
    //             this.Disconnect();
    //         }
    //     }

    /// <summary>
    /// Send a message to a peer.
    ///
    /// This doesn't need to change the target or look at rooms, but it should
    /// ensure that we have a signature on the message and encrypt its content
    /// if we have a session key.
    /// </summary>
    private async Task SendTo(Peer peer, Message message)
    {
        if (peer.AesKey is not null)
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
                                tasks.Add(SendTo(peer, message));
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
                var message = new Message()
                {
                    Type = MessageType.RoomChange,
                    Content = "+" + name[1..]
                };
                List<Task> tasks = [];
                foreach (var peer in _byIdLookup.Values)
                {
                    tasks.Add(SendTo(peer, message));
                }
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
            var message = new Message()
            {
                Type = MessageType.RoomChange,
                Content = "-" + name[1..]
            };
            List<Task> tasks = [];
            lock (_clientsLock)
            {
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
            if (_byNameLookup.ContainsKey(target) || _byIdLookup.ContainsKey(target) || _roomMembers.ContainsKey(target))
            {
                _target = target;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Begin a key exchange with a target.
    ///
    /// This sends a KeyExchange message with a designated target (and of course,
    /// the public key). The rest of the key exchange happens in HandleKeyExchange.
    /// </summary>
    // TODO: delete
    // private void beginKeyExchange(string target)
    // {
    //     Message msg = new();
    //     //these are set when we send the message
    //     //msg.PublicKey = this._keyExchange!.GetPublicKey();
    //     //msg.Sender = this.Username;
    //     msg.TargetPeerId = target;
    //     msg.Type = MessageType.KeyExchange;
    //     Send(msg);
    // }

    /// <summary>
    /// Handle incoming messages for the key exchange.
    ///
    /// If this receives a KeyExchange message, it generates a new session key
    /// for a user, or retrieves the session key for a room if a room was requested.
    /// If this receives a SessionKey message, it adds it to the session keys
    /// dictionary. All other message types are ignored.
    /// </summary>
    // TODO: keep this at around least until we have rooms implemented
    // private void handleKeyExchange(Message message)
    // {
    //     try
    //     {
    //         switch (message.Type)
    //         {
    //             case MessageType.KeyExchange:
    //                 Message response = new();
    //                 if (message.TargetPeerId![0] == '#')
    //                 {
    //                     response.Content = message.TargetPeerId;
    //                     _roomMembers[message.TargetPeerId].Add(message.Sender);
    //                 }
    //                 byte[]? sessionKey;
    //                 if (!_sessionKeys.TryGetValue(message.Sender, out sessionKey))
    //                 {
    //                     sessionKey = AesEncryption.GenerateKey();
    //                     _sessionKeys[message.Sender] = sessionKey;
    //                 }
    //                 response.EncryptedContent = _rsaEncryption!.EncryptSessionKey(sessionKey!, message.PublicKey!);
    //                 response.Type = MessageType.SessionKey;
    //                 response.TargetPeerId = message.Sender;
    //                 Send(response);
    //                 break;
    //             case MessageType.SessionKey:
    //                 HashSet<string>? members;
    //                 bool isRemove = message.Content.Length > 0 && message.Content[0] == '-';
    //                 string room = isRemove ? message.Content.Substring(1) : message.Content;
    //                 if (_roomMembers.TryGetValue(room, out members))
    //                 {
    //                     if (isRemove)
    //                         members.Remove(message.Sender);
    //                     else
    //                         members.Add(message.Sender);
    //                 }
    //                 if (!isRemove)
    //                     _sessionKeys[message.Sender] = _rsaEncryption!.DecryptSessionKey(message.EncryptedContent!);
    //                 break;
    //         }
    //     } catch (Exception e)
    //     {
    //         // we don't want an invalid key exchange to crash our client
    //         Console.WriteLine($"Error in key exchange: {e}");
    //     }
    // }

    /// <summary>
    /// Check if a message is for us and if so, decrypt the message.
    ///
    /// A message is "for us" if the target is either our username or a room
    /// that we're in. Furthermore, if it has encrypted content, then we must
    /// have completed the key exchange, and then we can decrypt the encrypted
    /// message here.
    /// </summary>
    // TODO: delete this
    // private bool decryptMessage(Message message)
    // {
    //     if (String.IsNullOrEmpty(message.TargetPeerId))
    //         return false;
    //     //if message's target is a room
    //     if (message.TargetPeerId![0] == '#')
    //     {
    //         return _roomMembers.ContainsKey(message.TargetPeerId);
    //     }
    //     else if (message.TargetPeerId == this.Username)
    //     {
    //         if (message.Type == MessageType.Text)
    //         {
    //             byte[]? sessionKey;
    //             if (_sessionKeys.TryGetValue(message.Sender, out sessionKey))
    //             {
    //                 try
    //                 {
    //                     message.Content = new AesEncryption(sessionKey).Decrypt(message.EncryptedContent!);
    //                 }
    //                 catch (Exception e)
    //                 {
    //                     Console.WriteLine($"Failed to decrypt message: {e}");
    //                 }
    //             }
    //         }
    //         return true;
    //     }
    //     else
    //     {
    //         return false;
    //     }
    // }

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
            StringBuilder contentBuilder = new($"{Username}:{LocalPeerId}");
            foreach (var room in _roomMembers.Keys)
            {
                contentBuilder.Append(':');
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
        // if this is not a key exchange, we should attempt to signa nd decrypt it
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
                    string[] fields = lines[0].Split(':');
                    if (fields.Length < 2)
                        throw new InvalidDataException();
                    string username = fields[0];
                    string id = fields[1];
                    peer.Name = username;
                    peer.Id = id;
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
                        fields = lines[i].Split(':');
                        if (fields.Length != 3)
                            continue;
                        string peerId = fields[0];
                        if (HasPeerWithId(peerId))
                            continue;
                        if (!IPAddress.TryParse(fields[1], out var addr) || !Int32.TryParse(fields[2], out int port))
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
        return _byIdLookup.ContainsKey(id);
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

    /// <summary>
    /// Disconnect from the server.
    ///
    ///
    /// 1. Cancel the cancellation toke n
    /// 2. Close the stream
    /// 3. Close the client
    /// </summary>
    // TODO: delete
    // public void Disconnect()
    // {
    //     // TODO: do we need this method?
    //     // if (_cancellationTokenSource is null || _client is null)
    //     //     throw new InvalidOperationException("Cannot disconnect client without TcpClient or cancelation tokens");
    //     // if (_stream is null)
    //     //     throw new InvalidOperationException("Cannot have null input stream before disconnecting");
    //     // _cancellationTokenSource.Cancel();
    //     // _stream.Close();
    //     // _client.Close();
    // }
}
