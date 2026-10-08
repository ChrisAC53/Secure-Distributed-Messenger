# Sprint 1 Documentation
## Secure Distributed Messenger

**Team Name:** The Bigs D0G5

**Team Members:**
- Chris Carmichael - Multithreaded Architecture
- Matthew Cornell - Console User Interface
- Logan Penza - Basic TCP Communication

**Date:** [Submission Date]

---

## Build Instructions

### Prerequisites
- .NET 9.0
[List required software, e.g., .NET SDK version]
- [Any other dependencies]

### Building the Project
```
dotnet restore
dotnet build
```

---

## Run Instructions

### Starting the Application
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
| `/listen <port>` | Start listening for connections | `/listen 5000` |
| `/quit` | Exit the application | `/quit` |
| `/exit` | Exit the application | `/exit` |
| `/help` | Show help | `/help` |

---

## Architecture Overview

### Threading Model
[Describe your threading approach - which threads exist and what each does]

- **Main Thread:** [Functions as a wrapper to main funciton. Because main is
                    defined as an async task, the main thread blocks and the
                    body of main is added as a task to the thread pool to be
                    processed by worker threads]
- **Receive Thread:** [We do not use a receive or send thread as we use thread 
                    pools, which allows us to have .NET use background threads 
                    to manage and process tasks, including receiving/sending]
- **Send Thread:** [See above explanation]
- [Additional threads...]

### Thread-Safe Message Queue
We did not implement the thread-safe message queue class for sprint 1, instead 
when recieving commands we immediately handle/process it.

---

## Features Implemented

- [ X ] Multi-threaded architecture
- [ ] Thread-safe message queue
- [ X ] TCP server (listen for connections)
- [ X ] TCP client (connect to peers)
- [ X ] Send/receive text messages
- [ X ] Graceful disconnection handling
- [ X ] Console UI with commands

---

## Testing Performed

### Test Cases
| Test | Expected Result | Actual Result | Pass/Fail |
|------|-----------------|---------------|-----------|
| Two instances can connect | Connection established | | |
| Messages sent and received | Message appears on other instance | | |
| Disconnection handled | No crash, appropriate message | | |
| Thread safety under load | No race conditions | | |

---

## Known Issues

| Issue | Description | Workaround |
|-------|-------------|------------|
| | | |

---

## Video Demo Checklist

Your demo video (3-5 minutes) should show:
- [ ] Starting two instances of the application
- [ ] Connecting the instances
- [ ] Sending messages in both directions
- [ ] Disconnecting gracefully
- [ ] (Optional) Showing thread-safe behavior under load
