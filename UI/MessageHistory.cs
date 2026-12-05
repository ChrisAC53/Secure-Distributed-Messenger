// Logan Penza
// CSCI 251 - Secure Distributed Messenger
//
// SPRINT 3: P2P & Advanced Features
// Due: Week 14 | Work on: Weeks 11-13

using System.Text.Json;
using System.Text;
using System.IO;

using SecureMessenger.Core;
using SecureMessenger.Security;

namespace SecureMessenger.UI;

/// <summary>
/// Sprint 3: Message history storage and retrieval.
/// Persists messages to a JSON file for retrieval across sessions.
///
/// Features:
/// - Thread-safe message storage
/// - JSON serialization/deserialization
/// - Automatic loading on startup
/// - Configurable history display limit
///
/// File Format: JSON array of Message objects
/// Default file: "message_history.json"
/// </summary>
public class MessageHistory
{
    private readonly ConsoleUI _ui;

    private readonly string _historyFile;
    private List<Message> _messages = new();
    private readonly object _lock = new();

    private readonly string _keyFile;
    private byte[] _key;
    private AesEncryption _aes;

    private readonly static string _masterKey = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    private readonly AesEncryption _masterAes = new(Encoding.UTF8.GetBytes(_masterKey));

    /// <summary>
    /// Create a MessageHistory with optional custom file path.
    /// Automatically loads existing history from file.
    ///
    /// TODO: test
    /// 1. Store the history file path
    /// 2. Call Load() to load existing history
    /// </summary>
    public MessageHistory(ConsoleUI ui, string historyFile = "message_history.json.aes", string keyFile = "session_key.aes")
    {
        _ui = ui;

        _historyFile = historyFile;
        _keyFile = keyFile;

        Load();

        _key = AesEncryption.GenerateKey();
        _aes = new(_key);

        PersistToFile();
    }

    /// <summary>
    /// Save a message to history and persist to file.
    ///
    /// TODO: test
    /// 1. Lock on _lock for thread safety
    /// 2. Add the message to _messages list
    /// 3. Call PersistToFile() to save to disk
    /// </summary>
    public void SaveMessage(Message message)
    {
        lock (_lock)
        {
            _messages.Add(message);
            PersistToFile();
        }
    }

    /// <summary>
    /// Load history from file on startup.
    ///
    /// TODO: test
    /// 1. Check if the history file exists
    /// 2. If it exists:
    ///    a. Read the file contents as a string
    ///    b. Deserialize from JSON to List<Message>
    ///    c. Lock on _lock and replace _messages with loaded data
    /// 3. Handle exceptions (file errors, JSON errors):
    ///    a. Print error message but don't crash
    ///    b. Start with empty history if load fails
    ///
    /// Hint: Use JsonSerializer.Deserialize<List<Message>>()
    /// </summary>
    public void Load()
    {
        try {
            if (File.Exists(_keyFile) && File.Exists(_historyFile)) {
                string plainKey = _masterAes.Decrypt(File.ReadAllBytes(_keyFile));
                _key = Convert.FromBase64String(plainKey);
                _aes = new(_key);

                string plainHistory = _aes.Decrypt(File.ReadAllBytes(_historyFile));
                _messages = JsonSerializer.Deserialize<List<Message>>(plainHistory) ?? new();
            } else if (File.Exists(_historyFile)) {
                _ui.WriteColoredLine($"MessageHistory session key file missing: `{_keyFile}`. Refusing to continue to avoid data loss.");
                return;
            }
        } catch (Exception ex) {
            Console.WriteLine(ex.ToString());
            _ui.WriteColoredLine("Failed to load message history.");
            if (_messages == null)
                _messages = new();
            _messages.Clear();
        }
    }

    /// <summary>
    /// Write the current messages to the history file.
    ///
    /// TODO: test
    /// 1. Serialize _messages to JSON
    ///    - Use JsonSerializerOptions with WriteIndented = true for readability
    /// 2. Write the JSON string to the history file
    /// 3. Handle exceptions:
    ///    a. Print error message but don't crash
    ///
    /// Note: This is called while holding _lock, so don't lock again
    /// </summary>
    private void PersistToFile()
    {
        string plainMsgs = JsonSerializer.Serialize(_messages, new JsonSerializerOptions{WriteIndented = true});
        string plainKey = Convert.ToBase64String(_key);

        byte[] msgCipherJson = _aes.Encrypt(plainMsgs);
        byte[] cipherKey = _masterAes.Encrypt(plainKey);

        try {
            File.WriteAllBytes(_historyFile, msgCipherJson);
            File.WriteAllBytes(_keyFile, cipherKey);
        } catch {
            _ui.WriteColoredLine("Failed to save message history. Message history state may be invalid.");
        }
    }

    /// <summary>
    /// Get messages from history.
    ///
    /// TODO: test
    /// 1. Lock on _lock for thread safety
    /// 2. Order messages by Timestamp descending (newest first)
    /// 3. If limit is specified, take only that many messages
    /// 4. Return as a new List (don't return the internal list)
    ///
    /// Hint: Use LINQ OrderByDescending, Take, and ToList
    /// </summary>
    public IEnumerable<Message> GetHistory(int? limit = null)
    {
        IEnumerable<Message> longList;
        lock (_lock) {
            longList = _messages.OrderByDescending(msg => msg.Timestamp);
        }
        if (limit != null) {
            return longList.Take((int)limit).ToList();
        } else {
            return longList.ToList();
        }
    }

    /// <summary>
    /// Display history to console.
    ///
    /// TODO: test
    /// 1. Print a header: "--- Message History (last N messages) ---"
    /// 2. Get history with the specified limit
    /// 3. Reverse the order (so oldest is first, newest is last)
    /// 4. Print each message using its ToString()
    /// 5. Print a footer: "--- End of History ---"
    /// </summary>
    public void ShowHistory(int limit = 50)
    {
        _ui.WriteColoredLine($"--- Message History (last `{limit}` messages) ---");
        var history = GetHistory(limit).Reverse();
        foreach (Message m in history) {
            _ui.WriteColoredLine(m.ToString());
        }
        _ui.WriteColoredLine("--- End of History ---");
    }

    /// <summary>
    /// Clear all history from memory and disk.
    ///
    /// TODO: test
    /// 1. Lock on _lock for thread safety
    /// 2. Clear the _messages list
    /// 3. Delete the history file if it exists
    /// </summary>
    public void Clear()
    {
        lock (_lock) {
            _messages.Clear();
            PersistToFile();
        }
    }
}
