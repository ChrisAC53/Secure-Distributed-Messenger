// [Your Name Here]
// CSCI 251 - Secure Distributed Messenger
//
// SPRINT 3: P2P & Advanced Features
// Due: Week 14 | Work on: Weeks 11-13
//
// NOTE: This file is NOT used in Sprint 1 or Sprint 2!
//
// In Sprint 1-2, connections are tracked as simple TcpClient objects
// in Server.cs and Client.cs. The terminology is "client/server".
//
// In Sprint 3, you'll refactor to use this Peer class to enable:
// - Richer connection state (LastSeen, reconnection status)
// - Peer discovery via UDP broadcast
// - Heartbeat monitoring
// - Automatic reconnection
//
// When you reach Sprint 3, update Server.cs and Client.cs to use
// List<Peer> instead of List<TcpClient>, and update event signatures
// to pass Peer objects instead of endpoint strings.
//

using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace SecureMessenger.Core;

/// <summary>
/// Represents a connected peer in the network.
///
/// Sprint 3 introduces the "peer" concept for true P2P networking:
/// - Each peer can both send and receive messages
/// - Peers are discovered automatically via UDP broadcast
/// - Connections are monitored with heartbeats
/// - Disconnected peers trigger automatic reconnection attempts
///
/// This replaces the simple client/server model from Sprint 1-2
/// with a more sophisticated peer-to-peer architecture.
/// </summary>
public class Peer
{
    /// <summary>Unique identifier for this peer (first 8 chars of GUID)</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Display name of the peer</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>IP address of the peer</summary>
    public IPAddress? Address { get; set; }

    /// <summary>TCP port the peer is listening on</summary>
    public int Port { get; set; }

    /// <summary>Last time we received data from this peer (for heartbeat timeout)</summary>
    public DateTime LastSeen { get; set; } = DateTime.Now;

    /// <summary>Whether we currently have an active connection to this peer</summary>
    public bool IsConnected => Client?.Connected ?? false;

    // Network connection handles
    public TcpClient? Client { get; set; }
    public NetworkStream? Stream { get; set; }

    // Convenience wrappers for text-based messaging
    // These simplify reading/writing JSON lines over the network
    public StreamReader? Reader { get; set; }
    public StreamWriter? Writer { get; set; }

    // Sprint 2 security: Per-peer encryption keys
    // These are negotiated during the key exchange handshake
    public byte[]? AesKey { get; set; }
    public byte[]? PublicKey { get; set; }

    // Sprint 3: Reconnection tracking
    public int ReconnectAttempts { get; set; }
    public DateTime? LastReconnectAttempt { get; set; }

    // Callback for when messages are received, without any processing or filtering
    public event Action<Peer, Message>? OnMessageReceived;
    // Callback for when a peer disconnects
    // There's no need for one when we connect, since we should simply run events
    // when we connect.
    public event Action<Peer>? OnDisconnected;

    public CancellationTokenSource TokenSource { get; set;  } = new();

    // whether or not we initiated the peer connection
    public bool LocallyInitiated { get; set; }

    public override string ToString()
    {
        var status = IsConnected ? "Connected" : "Disconnected";
        return $"{Name} ({Address}:{Port}) - {status}";
    }

    /// <summary>
    /// Clean up all resources associated with this peer connection.
    /// Call this when disconnecting a peer.
    /// </summary>
    public void Dispose()
    {
        TokenSource.Cancel();
        try { Reader?.Dispose(); } catch { }
        try { Writer?.Dispose(); } catch { }
        try { Stream?.Dispose(); } catch { }
        try { Client?.Dispose(); } catch { }
    }

    /// <summary>
    /// Send the peer a raw message.
    ///
    /// This doesn't handle any encryption or room broadcast, it just sends the
    /// message (with JSON encoding and framing) over the stream.
    /// </summary>
    public async Task Send(Message message)
    {
        var json_msg = JsonSerializer.Serialize(message);
        var bytes_msg = Encoding.UTF8.GetBytes(json_msg);
        var len = bytes_msg.Length;
        var bytes_len = BitConverter.GetBytes(len);

        try
        {
            await Stream!.WriteAsync(bytes_len, 0, 4, TokenSource.Token);
            await Stream!.WriteAsync(bytes_msg, 0, len, TokenSource.Token);
        }
        catch (IOException)
        {
            Stop();
        }
    }

    /// <summary>
    /// Listen for messages.
    ///
    /// This task should run a loop that listens for framed messages, decodes
    /// the JSON, and invokes `OnMessageReceived`. If the stream disconnects,
    /// this should invoke `OnDisconnect` and exit.
    /// </summary>
    public async Task ReceiveAsync()
    {
        if (Stream is null)
            throw new InvalidOperationException("Cannot have null input stream before calling `ReceiveAsync()`");

        const int bufLen = 1024;
        try
        {
            while (IsConnected)
            {
                var lengthBuf = new byte[4];
                for (int lenBytesRead = 0; lenBytesRead < 4;)
                {
                    int numRead = await Stream.ReadAsync(lengthBuf, lenBytesRead, 4 - lenBytesRead, TokenSource!.Token);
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
                    received = await Stream.ReadAsync(msgBuf, 0, Math.Min(bufLen, length - totalReceived), TokenSource!.Token);
                    if (received > bufLen)
                        throw new IOException("Received more bytes than expected");
                    if (received == 0)
                        break;

                    msg.Append(Encoding.UTF8.GetString(msgBuf, 0, received));
                }

                var msgStr = msg.ToString().TrimEnd('\0');
                Message? jsonMsg = JsonSerializer.Deserialize<Message>(msgStr);
                OnMessageReceived?.Invoke(this, jsonMsg ?? throw new InvalidDataException("Malformed received message: " + msgStr));
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            Console.WriteLine(e.Message);
        }
        finally
        {
            OnDisconnected?.Invoke(this);
        }
    }

    /// <summary>
    /// Stop the client loop and notify recipients that we've stopped.
    ///
    /// This does not need to actually *dispose* of the object, since that will
    /// happen after we unregister from everything.
    /// </summary>
    public void Stop()
    {
        TokenSource.Cancel();
        OnDisconnected?.Invoke(this);
    }
}
