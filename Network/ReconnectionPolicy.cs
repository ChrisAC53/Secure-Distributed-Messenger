// Chris Carmichael
// CSCI 251 - Secure Distributed Messenger
//
// SPRINT 3: P2P & Advanced Features
// Due: Week 14 | Work on: Weeks 11-13
//
// NOTE: This file is NOT used in Sprint 1 or Sprint 2!
//
// In Sprint 1-2, if a connection drops, it's gone - the user must
// manually /connect again.
//
// In Sprint 3, this class enables automatic reconnection:
// - When HeartbeatMonitor detects a failed connection, this kicks in
// - Uses exponential backoff to avoid overwhelming a recovering server
// - Gives up after max attempts and notifies the user
//

using System.Collections.Concurrent;
using SecureMessenger.Core;

namespace SecureMessenger.Network;

/// <summary>
/// Sprint 3: Automatic reconnection with exponential backoff.
///
/// Exponential Backoff Strategy:
/// - Initial delay: 1 second
/// - Each retry doubles the delay: 1s -> 2s -> 4s -> 8s -> 16s
/// - Maximum delay capped at 30 seconds
/// - Maximum 5 attempts before giving up
///
/// Example retry sequence:
/// Attempt 1: immediate, then wait 1s
/// Attempt 2: retry, then wait 2s
/// Attempt 3: retry, then wait 4s
/// Attempt 4: retry, then wait 8s
/// Attempt 5: retry, then give up
/// </summary>
public class ReconnectionPolicy
{
    // private readonly ConcurrentDictionary<string, int> _attemptCount = new();
    private readonly ConcurrentDictionary<Peer, int> _zombies = [];
    private readonly Server _server;

    private const int MaxAttempts = 5;
    private const int InitialDelayMs = 1000;
    private const int MaxDelayMs = 30000;

    public event Action<string, int>? OnReconnectAttempt;   // peerId, attemptNumber
    public event Action<string>? OnReconnectSuccess;
    public event Action<string>? OnReconnectFailed;

    public IEnumerable<Peer> ZombieConnections => _zombies.Keys;

    public ReconnectionPolicy(Server server)
    {
        _server = server;
    }

    /// <summary>
    /// Attempt to reconnect to a peer with exponential backoff.
    ///
    /// TODO: test
    /// 1. Get current attempt count for this peer (default 1)
    /// 2. Loop while attempt <= MaxAttempts:
    ///    a. Increment attempt count and store in _attemptCount
    ///    b. Log reconnection attempt
    ///    c. Invoke OnReconnectAttempt event with peerId and attempt number
    ///    d. Calculate delay using exponential backoff:
    ///       delay = min(InitialDelayMs * 2^(attempt-1), MaxDelayMs)
    ///
    ///       Hint: Use Math.Min and bit shifting (1 << (attempt-1)) or Math.Pow
    ///    e. Try to connect using _client.ConnectAsync(peer.Address, peer.Port)
    ///    f. If successful:
    ///       - Log success
    ///       - Call ResetAttempts(peer.Id)
    ///       - Invoke OnReconnectSuccess
    ///       - Return true
    ///    g. If failed, log error and await Task.Delay for calculated delay
    /// 3. After max attempts:
    ///    - Log failure
    ///    - Invoke OnReconnectFailed
    ///    - Return false
    /// </summary>
    public async Task<bool> TryReconnect(Peer peer)
    {
        if (peer.Id == "" || peer.Port == 0)
            return false;
        _zombies.TryAdd(peer, 0);
        //curr attempt is value of peer.Id or 0 if no attempts have been made previously
        // int currAttempt = this._attemptCount.AddOrUpdate(peer.Id, 1, (_, value) => value + 1);
        int currAttempt = ++peer.ReconnectAttempts;

        while(currAttempt <= MaxAttempts)
        {
            Console.WriteLine($"Reconnection attempt #{currAttempt} for peer {peer.Id}");
            OnReconnectAttempt?.Invoke(peer.Id, currAttempt);
            int delay = Math.Min((InitialDelayMs * (1 << (currAttempt - 1))), MaxDelayMs);

            //If successfully reconnected
            if (await _server.Connect(peer.Address!.ToString(), peer.Port))
            {
                Console.WriteLine($"Successfully reconnect to {peer.Id}");
                // ResetAttempts(peer.Id);
                _zombies.Remove(peer, out _);
                OnReconnectSuccess?.Invoke(peer.Id);
                return true;
            }
            else
            {
                Console.WriteLine($"Reconnection attempt for peer {peer.Id} failed");
                await Task.Delay(delay);
            }
            currAttempt = ++peer.ReconnectAttempts;
        }
        Console.WriteLine($"Max reconnection attempts met for {peer.Id}, reconnection failed");
        OnReconnectFailed?.Invoke(peer.Id);
        return false;
    }
// TODO: delete (these fields are on the Peer)
//     /// <summary>
//     /// Reset attempt count for a peer.
//     /// Call this after a successful connection.
//     ///
//     /// TODO: test
//     /// 1. Remove the peer's entry from _attemptCount using TryRemove
//     /// </summary>
//     public void ResetAttempts(string peerId)
//     {
//         this._attemptCount.TryRemove(peerId, out _);
//     }
//
//     /// <summary>
//     /// Get current attempt count for a peer.
//     ///
//     /// TODO: test
//     /// 1. Try to get value from _attemptCount using TryGetValue
//     /// 2. Return the count, or 0 if not found
//     /// </summary>
//     public int GetAttemptCount(string peerId)
//     {
//         int value; //TODO I don't think this method is used literally anywhere??
//         return this._attemptCount.TryGetValue(peerId, out value) ? value : 0;
//     }
}
