# Sprint 2 Documentation
## Secure Distributed Messenger

**Team Name:** The Bigs D0G5

**Team Members:**
- Chris Carmichael - Asymmetric Encryption/Key Exchange Protocol
- Matthew Cornell - [Role/Responsibilities]
- Logan Penza - [Role/Responsibilities]

**Date:** [Submission Date]

---

## Build & Run Instructions
dotnet restore
dotnet build
[Update from Sprint 1 if needed, or reference Sprint 1 documentation]

---

## Security Protocol Overview

### Encryption Protocol

#### Key Exchange Process
[Describe step-by-step how keys are exchanged when two peers connect]

1. [Step 1]
2. [Step 2]
3. [Step 3]
4. ...

#### Message Encryption
[Describe how messages are encrypted before sending]

- **Algorithm:** [e.g., AES-256-CBC]
- **Key Size:** [e.g., 256 bits]
- **IV Generation:** [How IVs are generated]

#### Message Signing
[Describe how messages are signed and verified]

- **Algorithm:** [e.g., RSA with SHA-256]
- **Key Size:** [e.g., 2048 bits]

---

## Key Management

### Key Generation
[Describe when and how keys are generated]

- **RSA Key Pair:** Each client generates their RSA key pair by creating a 
	KeyExchange instance before sending messages and storing their KeyExchange
	instance as state in their client instance (which stores their RSA key pair)
- **AES Session Key:** [When generated, lifetime]

### Key Storage
The RSA Key Pairs are stored in the KeyExchange instances in each client along with the 
public key of whatever peer they're listening to. The server also stores all of the 
connected client's public RSA keys.
[Describe how keys are stored during runtime]

### Key Lifetime
| Key Type | Generated When | Expires When |
|----------|----------------|--------------|
| RSA Key Pair | User connects to server | User disconnects from server |
| AES Session Key | User attempts to message a specific user or room | TODO |

---

## Wire Protocol

### Message Format
```
[Describe your message format, e.g.:]
[4 bytes: length][1 byte: type][payload]
```

### Message Types
| Type ID | Name | Description |
|---------|------|-------------|
| 0x01 | PUBLIC_KEY | RSA public key exchange |
| 0x02 | SESSION_KEY | Encrypted AES session key |
| 0x03 | MESSAGE | Encrypted chat message |
| 0x04 | SIGNED_MESSAGE | Signed and encrypted message |
| | | |

---

## Threat Model

### Assets Protected
- The main asset we are protecting is the message content by encrypting
- messages using end-to-end encryption. When a user attempts to send a
- message, they must already have a keyExchange setup with either the
- other user or room. If not, the asymmetric RSA key exchange process
- is initiated and the corresponding session key is stored in the client by
- corresponding room/id. When a message is sent, it is encrypted using AES
- with the current target's session key. Therefore when a message is broadcast
- only users that have a matching session key (either because they are in
- target room or are target user) can decrypt the message.
== [What are you protecting? e.g., message content, user identity]

### Threats Addressed
| Threat | Mitigation |
|--------|------------|
| Eavesdropping | AES encryption of all messages |
| Man-in-the-middle | [Your mitigation] |
| Message tampering | Digital signatures |
| Replay attacks | [Your mitigation, if any] |
| | |

### Known Limitations

[What threats are NOT addressed by your implementation?]

---

## Features Implemented

- [ ] AES encryption of messages
- [ X ] RSA key pair generation
- [ X ] RSA key exchange
- [ ] AES session key exchange (encrypted with RSA)
- [ ] Message signing
- [ ] Signature verification
- [ ] Multiple simultaneous conversations
- [ ] Per-conversation encryption keys

---

## Testing Performed

### Security Tests
| Test | Expected Result | Actual Result | Pass/Fail |
|------|-----------------|---------------|-----------|
| Messages are encrypted on wire | Cannot read plaintext in network capture | | |
| Key exchange completes | Both peers have shared session key | | |
| Tampered message rejected | Signature verification fails | | |
| Different keys per conversation | Each peer pair has unique keys | | |

---

## Known Issues

| Issue | Description | Workaround |
|-------|-------------|------------|
| AES Session Key Expiration | If two users are messaging/have a session key, if one of those users leaves we don't have a way to handle/dispose of stale session keys.| Our servers uptime is never long enough to necessitate having to clean up old session keys. If our server was running for days and there were hundreds of connections and stale session keys, it would begin to become a problem |

---

## Video Demo Checklist

Your demo video (5-7 minutes) should show:
- [ ] Two peers connecting and exchanging keys
- [ ] Sending encrypted messages
- [ ] Showing that messages are encrypted (e.g., log output)
- [ ] Demonstrating signature verification
- [ ] Showing what happens with a tampered message (if possible)
- [ ] Multiple simultaneous conversations
