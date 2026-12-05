# Sprint 3 Documentation (Final)
## Secure Distributed Messenger

**Team Name:** The Bigs D0G5

**Team Members:**
- Chris Carmichael - Console UI, PeerDiscovery, Heartbeat Monitor, ReconnectionPolicy
- Matthew Cornell - Refactoring client/server model to P2P
- Logan Penza - Encrypted Message history

**Date:** December 4, 2026

---

## Build & Run Instructions

### Prerequisites
- .NET 9.0

### Building
```
dotnet restore
dotnet build
```

### Running
```
dotnet run
```

### Command Line Arguments
None
---

## Application Commands

| Command | Description | Example |
|---------|-------------|---------|
| `/connect <ip> <port>` | Connect to a peer | `/connect 192.168.1.100 5000` |
| `/listen <port>` | Start listening | `/listen 5000` |
| `/peers` | List known peers | `/peers` |
| `/history` | View message history | `/history` |
| `/quit` | Exit application | `/quit` |
| `/user <name>`| Set client username | `/user XxProGamer420xX` |
| `/clear` | Clears screen | `/clear` |
| `/help` | Lists help/usage messages with commmands and descriptions | `/help` |
| `/create <#room>`| Create a new chat room | `/create #hub` |
| `/join <#room>` | Joins the given room | `/join #hub` |
| `/leave <#room>` | Leave a room | `/leave #hub` |
| `/rooms` | Lists all rooms | `/rooms` |
| `/msg <#room> [message]` | Sets current target to room and sends message to that room if applicable | `/msg #hub This is a message` |
| `/msg <@peer> [message]` | Sets current target to peer (and connects if needed) and sends message to that peer if applicable | `/msg @XxProGamer420xX This is also a message` |
| `/msg <id> [message]` | Sets current target to peer with given id (and connects if needed) and sends message to that peer if applicable | `/msg d4207c37  This is also a message` |
=======

---

## Architecture Diagram

```
                        ┌───────────────┐                                                 
                     ┌──┤ PeerDiscovery │                                                 
                     │  └───────────────┘                          ┌───────┐              
                     │                                             │       │              
                     │      ┌────────┐  OnClientConnected ┌────────▼┐      │              
                     ├─────►│ Server ├─────▲─────────────►│ Client  ┼──────┴─────────────┐
                     │      └────┬───┘     │              └───▲─────┘  OnMessageReceived │
                     │   Creates │         │ Registered Via   │                          │
                     │       ┌───▼──┐      │                  │           ┌─────────┐    │
                     │       │ Peer ┼──────┘                  │           │ Console ◄────┘
┌──────────────────┐ │       └─▲───┬┘                         │           └─┬───────┘     
│ HeartbeatMonitor │◄┼─────────┼───┴──────────────────────────┘             │             
└────────┬─────────┘ │         │       OnMessageReceived                    │             
         │           │         │                                            │             
         │           └─────────┼────┬───────────────────────────────────────┘             
         └─────────────────────┤    │  Connect                                            
          OnConnectionFailed   │    │                                                     
            ┌──────────────────▼─┐  │                                                     
            │ ReconnectionPolicy ├──┘                                                     
            └────────────────────┘                                                        
```

### Component Descriptions

| Component | Responsibility |
|-----------|----------------|
| Program | Connect components with event handlers, run main UI loop |
| Client | Handles identity and encryption layers of our system, with key exchange, rooms, and ID/name-based lookup |
| Server | Handles incoming and outgoing connections, as well as heartbeats |
| ConsoleUI | Processes commmands issued by user (and sends it to Program) and prints relevant output and information to Console |
| PeerDiscovery | Use UDP packets to broadcast our availability and listening port, and forward that information to the server so it can establish a connection |
| HeartbeatMonitor | Record heartbeat messages and determine when a peer has been lost |
| ReconnectionPolicy | Handles reestablishing connections from a dead peer |
| Peer | Represents a live (or recently dead) connection to a peer, handles message framing and stores connection data |

---

## Protocol Specification

### Connection Establishment

Assume that Peer A is initiating a connection to Peer B.

```
Peer A                          Peer B
  |                                |
  |-------- KeyExchange A -------->|
  |<------- KeyExchange B ---------|
  |<------- PeerDiscovery -------->|
  |                                |
```

1. `KeyExchange A`: Peer A sends their public key to Peer B in a `KeyExchange` message. This message contains the public key, along with a signature attesting that Peer A has the corresponding private key.
2. `KeyExchange B`: Peer B generates a session key, then encrypts it with Peer A's public key. In this message, they also send across their public key, and a signature to attest that have their corresponding private key.
3. `PeerDiscovery`: Both peers simultaneously send across a `PeerDiscovery` message listing their name, ID, and the IDs and endpoints of all connected endpoints.

### Message Flow
Messages are received in the `Peer.ReceiveAsync` loop, then send to the `Peer.OnMessageReceived` handler. These are handled by both `Client.HandleRawIncomingMessage`, for key exchange and decryption, and `HearbeatMonitor.RecordHeartbeat` for keepalives. `Client.HandleRawIncomingMessage` directly handles key exchange messages, and for any others, verifies the signature, decrypts the content, and sends that to the `Client.OnMessageReceived` event. `Client.HandleValidIncomingMessage` then handles identity establishment, peer discovery, and any room changes, and an event handler in `Program` prints any text messages to the console.

Text messages being sent go through `Client.Send`, which resolves the peer (or set of peers) that a message must be sent to, then sends it to `Client.SendTo`, which encrypts the contents and adds a signature, and finally calls `Peer.Send` to actually send the message. Messages initiated from the within the client primarily join that chain at `Client.SendTo`, while unencrypted heartbeat messages operate directly via `Peer.Send`.

### Peer Discovery Protocol
When user starts running messenger program, a PeerDiscovery instance is created
which handles discovering peers through broadcasting/connecting over UDP and is
started when user input's `/listen` command (i.e. starts the server). Every 5
seconds, a `PeerDiscovery` message is broadcasted to all hosts on the local
network. If a user recieves a discovery message over the UDP client and doesn't
already know the peer, the OnPeerDiscovered event is invoked

#### Broadcast Message Format
```
"PEER:peerId:port"
```

#### Discovery Process
A peer broadcasts on UDP to port 5001 a broadcast message.

### Heartbeat Protocol
When user begins the program, the heartbeat loop begins which sends heartbeat messages
to all of a node's peers every 5 seconds. HeartbeatMonitor's MonitorLoop handles
recieving heartbeat messages from peers and updating corresponding peer's LastSeen
variable. If a peer hasn't sent a node a heartbeat message within the last 15 seconds,
it is considered timed out and attempts to reconnect begin.

- **Interval:** Sends heartbeats every 5 seconds
- **Timeout:** A peer is considered 'timed out' if 15 seconds have elapsed without recieving a heartbeat
- **Action on timeout:** Peer is marked as disconnected by removing its TCPConnection and reconnection attempts begin

---

## P2P Architecture

### Peer Management
Peers are tracked in `Server` as a flat list of peers, and in `Client` in two dictionaries, indexed by both their name and ID.

### Connection Strategy
Messages are established when one peer's `Server` initiates a connection to another, in which point they engage in the previously-mentioned handshake. Afterwards, the connections are kept alive with a `Heartbeat` message every five seconds.

### Message Routing
Messages are sent directly from one peer to another over a dedicated TCP stream.

---

## Resilience Features

### Failure Detection
Socket Exceptions are caught in case of minor network errors or blips and
regular heartbeat messages are sent to ensure that peers aren't stale and
to be proactive in purging them if necessary.

### Automatic Reconnection
When HeartbeatMonitor detects that a peer has timed out, it invokes the OnConnectionFailed
event, which then marks peer as disconnected and then start ReconnectionPolicy's TryReconnect.
TryReconnect attempts a maximum of 5 times to reconnection to the lost peer which exponential
backoff. If after that point, the peer is still unable to be connected to, mark it as Failed
and purge the peer.

- **Initial delay:** Delay between reconnection attempts begins at 1 second
- **Backoff strategy:** Each attempt at reconnection doubles the delay seconds up to 30 seconds
- **Max attempts:** A node will attempt to reconnect with a peer up to 5 times before giving up and invoking the OnReconnectFailed event

### Graceful Degradation
If a node's heartbeat monitor times out, it will be marked as a zombie, and reconnection attempts will begin. These run with exponential backoff until we hit our maximum reconnection attempts, at which point we consider the peer "lost".

---

## Message History

### Storage Format
Messages are stored locally in the file `message_history.json.aes` by default and the key
in `session_key.aes` by default, but customizable on compile. The session key is encrypted
via the hard-coded master key as per instructions, and the message history is re-encrypted
by the new session key every load of the history.

### File Location
Message history files are stored in the `data` directory.

### History Commands
Users only need to type the `/history` command to view the history.
New messages are automatically logged.

---

## User Guide

### Getting Started
1. Use `dotnet run` to start the program
2. Run `/user <username>` to set your username BEFORE YOU START LISTENING
3. Run `/listen <port>` to begin listening on a port

### Connecting to Peers
Peers auto-connect on discovery, but if you would like to manually establish a connection, you can use `/connect <host> <port>` to manually initiate a connection. The user's name and their known peers will be automatically established.

### Sending Messages
The `/msg` command sets a target for messages. `/msg cafebabe` messages a peer by ID, `/msg @UserName` messages them by their chosen name, and `/msg #room` messages a room Note that the room must be joined in order to message it.

Any additional arguments to `/msg` will be sent to the target, and any messages typed after the `/msg` use will send to the selected target.

### Viewing Peer Status
You can use `/peers` to see a list of peers, as well as their statuses.

### Troubleshooting
| Problem | Solution |
|---------|----------|
| Cannot connect to peer | Verify peer address and port, ensure a connection can be established |
| Messages not sending | Ensure peer connection with `/peers` |
| Peers have duplicate usernames | Must have set username prior to connecting to a node, so if theres duplicate usernames you must use peer's ids |
=======

---

## Features Implemented

### Core Features
- [x] P2P architecture (no central server)
- [x] Peer discovery (UDP broadcast)
- [x] Automatic peer connection
- [x] Heartbeat monitoring
- [x] Failure detection
- [x] Automatic reconnection
- [x] Message history (file-based)
- [x] Parallel message processing

### Security Features (from Sprint 2)
- [x] AES encryption
- [x] RSA key exchange
- [x] Message signing

### Bonus Features (if implemented)
- [ ] Message relay through intermediate peers
- [x] Encrypted history storage
- [ ] Peer persistence (save/load known peers)

---

## Testing Performed

### P2P Tests
| Test | Expected Result | Actual Result | Pass/Fail |
|------|-----------------|---------------|-----------|
| 3+ peers can form mesh | All peers connected | | |
| Peer discovery works | New peer found automatically | | |
| Peer leaving detected | Removed from peer list | Peer is removed | Pass |
| Reconnection after failure | Connection restored | Connection is restored | Pass |

### Resilience Tests
| Test | Expected Result | Actual Result | Pass/Fail |
|------|-----------------|---------------|-----------|
| Kill peer process | Detected as failed | Peer is marked as disconnected | Pass |
| Network interruption | Reconnection attempted | Reconnection with exponential backoff | Pass |
| Peer rejoins | Connection restored | Handshake is re-initiated | Pass |

---

## Known Issues

| Issue | Description | Severity | Workaround |
|-------|-------------|----------|------------|
| ID conflict | A peer, whether through unluck or malice, could have the same ID as another node | Moderate, this will take down a connection | We attempt to prioritize established connections in the case of conflict |
| Simultaneous connections | Both nodes attempt to connect to each other at the same time | None (Severe if unhandled) | We keep the connection initiated by the peer with the lower ID |

---

## Future Improvements

The UI could always be more polished, and peers could relay encrypted messages in the future.

---

## Video Demo Checklist

Your demo video (8-10 minutes) should show:
- [ ] Starting 3+ peer instances
- [ ] Peer discovery in action
- [ ] Messages between multiple peers
- [ ] Killing a peer and showing failure detection
- [ ] Automatic reconnection when peer returns
- [ ] Message history feature
- [ ] `/peers` command showing connected peers
