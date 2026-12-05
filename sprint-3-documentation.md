# Sprint 3 Documentation (Final)
## Secure Distributed Messenger

**Team Name:** The Bigs D0G5

**Team Members:**
- Chris Carmichael - Console UI, PeerDiscovery, Heartbeat Monitor, ReconnectionPolicy
- Matthew Cornell - Refactoring client/server model to P2P[Role/Responsibilities]
- Logan Penza - [Role/Responsibilities]

**Date:** [Submission Date]

---

## Build & Run Instructions

### Prerequisites
- .NET 9.0
- [List all required software]

### Building
```
dotnet restore
dotnet build
```

### Running
```
dotnet run //TODO ??
[Commands to run]
```

### Command Line Arguments
| Argument | Description | Default |
|----------|-------------|---------|
| | | |
TODO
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
| `msg <@peer> [message]` | Sets current target to peer (and connects if needed) and sends message to that peer if applicable | `/msg @XxProGamer420xX This is also a message` |

---

## Architecture Diagram

```
[Insert ASCII diagram of your system architecture]
[Show major components and how they interact]

+------------------+     +------------------+
|                  |     |                  |
|                  |<--->|                  |
|                  |     |                  |
+------------------+     +------------------+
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
[Describe how messages flow through the system]

### Peer Discovery Protocol
When user starts running messenger program, a PeerDiscovery instance is created
which handles discovering peers through broadcasting/connecting over UDP and is
started when user input's '\listen' command (i.e. starts the server). Every 5
seconds, a 'PeerDiscovery' message is broadcasted to all hosts on the local
network. If a user recieves a discovery message over the UDP client and doesn't
already know the peer, the OnPeerDiscovered event is invoked ==
[Describe UDP broadcast format and discovery process]

#### Broadcast Message Format
```
"PEER:peerId:port"
```

#### Discovery Process
1. [Step 1]
2. [Step 2]
3. ...

### Heartbeat Protocol
[Describe heartbeat mechanism]

- **Interval:** Sends heartbeats every 5 seconds
- **Timeout:** A peer is considered 'timedout' if 15 seconds have elapsed without recieving a heartbeat
- **Action on timeout:** Peer is marked as disconnected by removing its TCPConnection and reconnection attempts begin

---

## P2P Architecture

### Peer Management
[Describe how peers are tracked and managed]

### Connection Strategy
[Describe how connections are established and maintained]

### Message Routing
[Describe how messages are routed between peers]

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
[Describe how the system behaves when peers are unavailable]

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
4. Run `/connect <host> <port>` to connect to a node by host and port

### Connecting to Peers
[Instructions for connecting]

### Sending Messages
[Instructions for messaging]

### Viewing Peer Status
[Instructions for checking peer status]

### Troubleshooting
| Problem | Solution |
|---------|----------|
| Cannot connect to peer | [Check firewall, verify IP/port] |
| Messages not sending | [Check connection status] |
| | |

---

## Features Implemented

### Core Features
- [ ] P2P architecture (no central server)
- [ X ] Peer discovery (UDP broadcast)
- [ ] Automatic peer connection
- [ X ] Heartbeat monitoring
- [ X ] Failure detection
- [ ] Automatic reconnection
- [ ] Message history (file-based)
- [ ] Parallel message processing

### Security Features (from Sprint 2)
- [ ] AES encryption
- [ ] RSA key exchange
- [ ] Message signing

### Bonus Features (if implemented)
- [ ] Message relay through intermediate peers
- [ ] Encrypted history storage
- [ ] Peer persistence (save/load known peers)

---

## Testing Performed

### P2P Tests
| Test | Expected Result | Actual Result | Pass/Fail |
|------|-----------------|---------------|-----------|
| 3+ peers can form mesh | All peers connected | | |
| Peer discovery works | New peer found automatically | | |
| Peer leaving detected | Removed from peer list | | |
| Reconnection after failure | Connection restored | | |

### Resilience Tests
| Test | Expected Result | Actual Result | Pass/Fail |
|------|-----------------|---------------|-----------|
| Kill peer process | Detected as failed | | |
| Network interruption | Reconnection attempted | | |
| Peer rejoins | Connection restored | | |

---

## Known Issues

| Issue | Description | Severity | Workaround |
|-------|-------------|----------|------------|
| | | | |
TODO == [random id could potentially conflict]

---

## Future Improvements

[What would you improve with more time?]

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
