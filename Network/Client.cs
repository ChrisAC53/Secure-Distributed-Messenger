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
    private TcpClient? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cancellationTokenSource;
	private RsaEncryption? _rsaEncryption;
    public string Username { get; set; } = "User";
    private string? _target;
	private Dictionary<string, byte[]> _sessionKeys = new();
	private Dictionary<string, HashSet<string>> _roomMembers = new();

    private string _serverEndpoint = "";

    public event Action<Peer>? OnConnected;
    public event Action<Peer>? OnDisconnected;
    public event Action<Message>? OnMessageReceived;

    public bool IsConnected => _client?.Connected ?? false;
    public bool HasTarget => _target is not null;
    public Dictionary<string, HashSet<string>>.KeyCollection Rooms => _roomMembers.Keys;

	public Client() //TODO CHANGE/DELETE
	{
	    OnMessageReceived += handleKeyExchange;
	}

    /// <summary>
    /// Connect to a server at the specified address and port.
    ///
    /// TODO: Implement Sprint 3
    /// 1. Create a new CancellationTokenSource
    /// 2. Create a new TcpClient
    /// 3. Connect asynchronously using await _client.ConnectAsync(host, port)
    /// 4. Get the NetworkStream from the client
    /// 5. Store the endpoint string (e.g., "192.168.1.5:5000")
    /// 6. Invoke OnConnected event
    /// 7. Start ReceiveAsync on a background Task
    /// 8. Return true on success
    /// 9. Catch exceptions, log error, and return false
    ///
    /// Sprint 3: This will be enhanced to create a Peer object and
    /// register it with the connection manager for reconnection support.
    /// </summary>
    public async Task<bool> ConnectAsync(string host, int port)
    {
        _cancellationTokenSource = new();
        _client = new();
        try { await _client.ConnectAsync(host, port); }
        catch (SocketException e)
        {
            Console.WriteLine(e.Message);
            return false;
        }
        var peer = new Peer();
        peer.Client = _client;
        peer.Stream = _client.GetStream(); //TODO this & line 102 feel very redundant? I feel like I'm missing something
        //TODO key exchange should happen here
        //TODO perhaps we make key exchange async?

		_rsaEncryption = new RsaEncryption(); //Create RSA keypair

        _stream = _client.GetStream();

        _serverEndpoint = _client.Client.RemoteEndPoint!.ToString()!;


        OnConnected?.Invoke(peer);
        _ = Task.Run(() => ReceiveAsync());
        return true;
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
    private async Task ReceiveAsync()
    {
        if (_stream is null)
            throw new InvalidOperationException("Cannot have null input stream before calling `ReceiveAsync()`");
        if (_serverEndpoint is null)
            throw new InvalidOperationException("Cannot have null endpoint before calling `ReceiveAsync()`");

        const int bufLen = 1024;
        try
        {
            while (IsConnected)
            {
                var lengthBuf = new byte[4];
                for (int lenBytesRead = 0; lenBytesRead < 4;)
                {
                    int numRead = await _stream.ReadAsync(lengthBuf, lenBytesRead, 4 - lenBytesRead, _cancellationTokenSource!.Token);
                    if (numRead == 0)
                        throw new OperationCanceledException();

                    lenBytesRead += numRead;
                }
                int length = BitConverter.ToInt32(lengthBuf);
                if (length <= 0 || 1_000_000 <= length)
                    throw new InvalidDataException("Length of received message invalid: " + length);

                var msgBuf = new byte[bufLen];
                StringBuilder msg = new();
                for (int totalReceived = 0, received = 0; totalReceived < length; totalReceived += received)
                {
                    received = await _stream.ReadAsync(msgBuf, 0, Math.Min(bufLen, length - totalReceived), _cancellationTokenSource!.Token);
                    if (received > bufLen)
                        throw new IOException("Received more bytes than expected");
                    if (received == 0)
                        break;

                    msg.Append(Encoding.UTF8.GetString(msgBuf, 0, received));
                }

                var msgStr = msg.ToString().TrimEnd('\0');
                Message? jsonMsg = JsonSerializer.Deserialize<Message>(msgStr);
                if (jsonMsg is null)
                    throw new InvalidDataException("Malformed received message: " + msgStr);
                if (_rsaEncryption!.Signer.VerifyMessage(jsonMsg) && decryptMessage(jsonMsg))
                    OnMessageReceived?.Invoke(jsonMsg);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            Console.WriteLine(e.Message);
        }
        finally
        {
            OnDisconnected?.Invoke(_serverEndpoint);
            this.Disconnect();
        }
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
    public void Send(Message message)
    {
        if (_stream is null)
            throw new InvalidOperationException("Cannot have null input stream before sending message");
        if (!IsConnected)
            throw new InvalidOperationException("Client can not send message while disconnected");

        if (String.IsNullOrEmpty(message.Sender))
            message.Sender = this.Username;
        message.TargetPeerId ??= this._target;

        if (message.Type == MessageType.Text && message.TargetPeerId![0] == '#')
        {
            HashSet<string>? peers = new();
            if (_roomMembers.TryGetValue(message.TargetPeerId, out peers))
            {
                foreach (string peer in peers)
                {
                    Message copy = new();
                    copy.Content = message.Content;
                    copy.Timestamp = message.Timestamp;
                    copy.Type = message.Type;
                    copy.TargetPeerId = peer;
                    Send(copy);
                }
            }
            return;
        }

        if (message.TargetPeerId is null)
            throw new InvalidOperationException("Client cannot send message without a target");

        // if we have plaintext content, we should encrypt it
        if (message.Type == MessageType.Text)
        {
            byte[]? sessionKey;
            if (this._sessionKeys.TryGetValue(message.TargetPeerId, out sessionKey))
                message.EncryptedContent = new AesEncryption(sessionKey!).Encrypt(message.Content);
            // what happens if we don't have an exchanged key? it's probably fine
            // remove the unencrypted content here
            message.Content = string.Empty;
        }

		this._rsaEncryption!.Signer.SignMessage(message);

        var json_msg = JsonSerializer.Serialize(message);
        var bytes_msg = Encoding.UTF8.GetBytes(json_msg);
        var len = bytes_msg.Length;
        var bytes_len = BitConverter.GetBytes(len);

        try
        {
            _stream.Write(bytes_len, 0, 4);
            _stream.Write(bytes_msg, 0, len);
        }
        catch (IOException)
        {
            OnDisconnected?.Invoke(_serverEndpoint);
            this.Disconnect();
        }
    }

    /// <summary>
    /// Create a room, or join it if it doesn't exist.
    ///
    /// This method creates an entry with a new session key in the session keys
    /// dictionary, then attempts to join the room (which, if done successfully,
    /// will overwrite the session key for the room).
    /// </summary>
    public void CreateRoom(string name)
    {
        JoinRoom(name);
    }

    /// <summary>
    /// Join an existing room.
    ///
    /// This method begins the key exchange with a room, which upon successful
    /// completion, creates (or overwrites) the entry for a room in the session
    /// keys dictionary.
    /// </summary>
    public void JoinRoom(string name)
    {
		if(name[0] != '#') //If not already prepended with '#', prepend it
			name = '#' + name;
		_roomMembers.TryAdd(name, []);
        beginKeyExchange(name);
    }

    /// <summary>
    /// Leave a room.
    ///
    /// Removing the given name entry for the room from the session
    /// keys dictionary. If the entry was not present, this returns false.
    /// </summary>
    public bool LeaveRoom(string name)
    {
		if(name[0] != '#') //If not already prepended with '#', prepend it
			name = '#' + name;
		if (_target == name)
		    _target = null;
		Message message = new();
		message.Type = MessageType.SessionKey;
		message.Content = "-" + name;
		message.TargetPeerId = name;
		Send(message);
        return _roomMembers.Remove(name);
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
        // if we're already listening then we don't need to reexchange keys
        if (this._sessionKeys.ContainsKey(target) || this._roomMembers.ContainsKey(target))
        {
            this._target = target;
            return true;
        }
		//if target is a room but the user hasn't joined it yet, return false
		if(target[0] == '#') //Target is room
			return false;

		this._target = target;
		beginKeyExchange(target);
		return true;
    }

    /// <summary>
    /// Begin a key exchange with a target.
    ///
    /// This sends a KeyExchange message with a designated target (and of course,
    /// the public key). The rest of the key exchange happens in HandleKeyExchange.
    /// </summary>
    private void beginKeyExchange(string target)
    {
		Message msg = new();
		//these are set when we send the message
		//msg.PublicKey = this._keyExchange!.GetPublicKey();
		//msg.Sender = this.Username;
		msg.TargetPeerId = target;
		msg.Type = MessageType.KeyExchange;
		Send(msg);
    }

    /// <summary>
    /// Handle incoming messages for the key exchange.
    ///
    /// If this receives a KeyExchange message, it generates a new session key
    /// for a user, or retrieves the session key for a room if a room was requested.
    /// If this receives a SessionKey message, it adds it to the session keys
    /// dictionary. All other message types are ignored.
    /// </summary>
    private void handleKeyExchange(Message message)
    {
        try
        {
            switch (message.Type)
            {
                case MessageType.KeyExchange:
                    Message response = new();
                    if (message.TargetPeerId![0] == '#')
                    {
                        response.Content = message.TargetPeerId;
                        _roomMembers[message.TargetPeerId].Add(message.Sender);
                    }
                    byte[]? sessionKey;
                    if (!_sessionKeys.TryGetValue(message.Sender, out sessionKey))
                    {
                        sessionKey = AesEncryption.GenerateKey();
                        _sessionKeys[message.Sender] = sessionKey;
                    }
                    response.EncryptedContent = _rsaEncryption!.EncryptSessionKey(sessionKey!, message.PublicKey!);
                    response.Type = MessageType.SessionKey;
                    response.TargetPeerId = message.Sender;
                    Send(response);
                    break;
                case MessageType.SessionKey:
                    HashSet<string>? members;
                    bool isRemove = message.Content.Length > 0 && message.Content[0] == '-';
                    string room = isRemove ? message.Content.Substring(1) : message.Content;
                    if (_roomMembers.TryGetValue(room, out members))
                    {
                        if (isRemove)
                            members.Remove(message.Sender);
                        else
                            members.Add(message.Sender);
                    }
                    if (!isRemove)
                        _sessionKeys[message.Sender] = _rsaEncryption!.DecryptSessionKey(message.EncryptedContent!);
                    break;
            }
        } catch (Exception e)
        {
            // we don't want an invalid key exchange to crash our client
            Console.WriteLine($"Error in key exchange: {e}");
        }
    }

    /// <summary>
    /// Check if a message is for us and if so, decrypt the message.
    ///
    /// A message is "for us" if the target is either our username or a room
    /// that we're in. Furthermore, if it has encrypted content, then we must
    /// have completed the key exchange, and then we can decrypt the encrypted
    /// message here.
    /// </summary>
    private bool decryptMessage(Message message)
    {
        if (String.IsNullOrEmpty(message.TargetPeerId))
            return false;
        //if message's target is a room
        if (message.TargetPeerId![0] == '#')
        {
            return _roomMembers.ContainsKey(message.TargetPeerId);
        }
        else if (message.TargetPeerId == this.Username)
        {
            if (message.Type == MessageType.Text)
            {
                byte[]? sessionKey;
                if (_sessionKeys.TryGetValue(message.Sender, out sessionKey))
                {
                    try
                    {
                        message.Content = new AesEncryption(sessionKey).Decrypt(message.EncryptedContent!);
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine($"Failed to decrypt message: {e}");
                    }
                }
            }
            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// Handle incoming messages.
    ///
    /// This method is meant to be called in an event handler. See the comment
    /// in the body for more details.
    /// </summary>
    public void HandleIncomingMessage(Peer peer, Message message)
    {
        // TODO: implement a request handler
        // - For a Heartbeat message, no work needs to be done (handled by the Server)
        // - For a KeyExchange, there are two cases:
        //   - If the connection was LocallyInitialized, the message should have
        //     an encrypted session key, and we should move on to peer discovery
        //   - If it wasn't, then we should generate and encrypt a session key,
        //     then immediately send a peer discovery message after
        // - For a PeerDiscovery message, we should:
        //   - Validate its signature and decrypt it
        //   - Invoke an event to notify the server that we have new endpoints
        //   - Try to use the username and user ID to insert into our map
        //     - It's at this point that we determine which connection to keep
        //       if we have a conflict
        //     - If the existing connection has 
    }

    /// <summary>
    /// Disconnect from the server.
    ///
    ///
    /// 1. Cancel the cancellation toke n
    /// 2. Close the stream
    /// 3. Close the client
    /// </summary>
    public void Disconnect()
    {
        if (_cancellationTokenSource is null || _client is null)
            throw new InvalidOperationException("Cannot disconnect client without TcpClient or cancelation tokens");
        if (_stream is null)
            throw new InvalidOperationException("Cannot have null input stream before disconnecting");
        _cancellationTokenSource.Cancel();
        _stream.Close();
        _client.Close();
    }
}
