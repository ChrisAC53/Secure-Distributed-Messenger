# Sprint 2 Documentation
## Secure Distributed Messenger

**Team Name:** The Bigs D0G5

**Team Members:**
- Chris Carmichael - Asymmetric Encryption/Key Exchange Protocol
- Matthew Cornell - Symmetric Encryption/Key Exchange Protocol/Rooms
- Logan Penza - Console UI

**Date:** 11/13/26

---

## Build & Run Instructions
dotnet restore
dotnet build

---

## Security Protocol Overview

### Encryption Protocol

#### Key Exchange Process

Say that Alice wants to send a message to Bob.

1. Alice sends a `KeyExchange` message with an empty content and a target ID
  of "Bob". Since all messages are signed, this contains her public key, as well
  as a signature.
2. Bob receives this message.
3. Bob generates an AES session key and inserts a mapping from "Alice" to the key
  in his users dictionary.
4. Bob encrypts the session key with Alice's public key (present in the initial
  message).
5. Bob sends a `SessionKey` message with an encrypted content of the encrypted
  session key and a target ID of "Alice".
6. Alice receives this message and decrypts the session key using her private key.
7. Alice and Bob now share a session key.

#### Message Encryption
Messages are padded to a multiple of 16 bytes with `0xff` as a padding byte (since
it is not valid UTF-8, it can be later stripped), then encrypted with AES-256-CBC.

- **Algorithm:** AES-256-CBC
- **Key Size:** 256 bits
- **IV Generation:** Generated using AES' built in generate IV method, each message has unique IV

#### Message Signing
Messages are signed and verified by using the SHA-256 hash of the message, along
with PKCS 1 padding.

- **Algorithm:** RSA with SHA-256
- **Key Size:** 2048 bits

---

## Key Management

### Key Generation

- **RSA Key Pair:** Each client generates their RSA key pair by creating a 
	`RsaEncryption` instance before sending messages and storing their `RsaEncryption`
	instance as state in their client instance (which stores their RSA key pair)
- **AES Session Key:** The session key is generated when a message would first
  be sent to a peer (either through DMs or a chat room).

### Key Storage
The RSA Key Pairs are stored in the KeyExchange instances in each client along with the 
public key of whatever peer they're listening to. The server also stores all of the 
connected client's public RSA keys.

AES session keys are stored in a hash map with usernames as keys. When a message
is sent to a user, their username is used to determine the session key to use.

### Key Lifetime
| Key Type | Generated When | Expires When |
|----------|----------------|--------------|
| RSA Key Pair | User connects to server | User disconnects from server |
| AES Session Key | User attempts to message a specific user | When user disconnects, their session keys are cleared |

---

## Wire Protocol

### Message Format
```
[4 bytes: length][JSON payload]
```

### Message Types
| Type ID | Name | Description |
|---------|------|-------------|
| 0 | Text | Signed/encrypted chat message |
| 1 | KeyExchange | Public key request |
| 2 | SessionKey | Response with encrypted session key (also pulls double duty as a "leave room") |

---

## Threat Model

### Assets Protected
The main asset we are protecting is the message content by encrypting
messages using end-to-end encryption. When a user attempts to send a
message, they must already have a keyExchange setup with either the
other user or room. If not, the asymmetric RSA key exchange process
is initiated and the corresponding session key is stored in the client by
corresponding room/id. When a message is sent, it is encrypted using AES
with the current target's session key. Therefore when a message is broadcast
only users that have a matching session key (either because they are in
target room or are target user) can decrypt the message.

### Threats Addressed
| Threat | Mitigation |
|--------|------------|
| Eavesdropping | AES encryption of all messages |
| Man-in-the-middle | AES encryption + Digial signatures |
| Message tampering | Digital signatures |

### Known Limitations

We trust usernames as authentication, and while we check that messages are signed
by the public key that they present, there's no check that the public key corresponds
to the actual user. This means that you can trivially impersonate someone by
just setting your username to theirs.

In addition, no validation is done for message uniqueness, so a replay attack is
trivial. This is considered to not be of significant risk, though, because this
would only allow an attack to resend messages.

---

## Features Implemented

- [x] AES encryption of messages
- [x] RSA key pair generation
- [x] RSA key exchange
- [x] AES session key exchange (encrypted with RSA)
- [x] Message signing
- [x] Signature verification
- [x] Multiple simultaneous conversations
- [x] Per-conversation encryption keys

---

## Testing Performed

### Security Tests
| Test | Expected Result | Actual Result | Pass/Fail |
|------|-----------------|---------------|-----------|
| Messages are encrypted on wire | Cannot read plaintext in network capture | Cannot read plaintext | Pass |
| Key exchange completes | Both peers have shared session key | Both peers have shared session key | Pass |
| Tampered message rejected | Signature verification fails | Signature verification fails | Pass |
| Different keys per conversation | Each peer pair has unique keys | Unique keys | Pass |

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
