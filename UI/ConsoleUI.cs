// Chris Carmichael & Matthew Cornell & Logan Penza
// CSCI 251 - Secure Distributed Messenger
//
// SPRINT 1: Threading & Basic Networking
// Due: Week 5 | Work on: Weeks 3-4
//

using SecureMessenger.Core;

namespace SecureMessenger.UI;

/// <summary>
/// Console-based user interface.
/// Handles user input parsing and message display.
///
/// Supported Commands:
/// - /connect host port  - Connect to another messenger
/// - /listen port        - Start listening for connections
/// - /user username      - Sets session username
/// - /peers              - Show connection status
/// - /history            - View message history (Sprint 3)
/// - /quit or /exit      - Exit the application
/// - /clear              - Clears the screen
/// - Any other text      - Send as a message
/// - etc... Refer to help message below
/// </summary>
public class ConsoleUI
{
    private static readonly int _senderLength = 16;

    /// <summary>
    /// Display a message to the console.
    ///
    /// This handles properly escaping newlines: a message that spans multiple
    /// lines is indented with a "> " on each line.
    /// </summary>
    private void formatContent(string content)
    {
        string[] lines = content.Split('\n');
        switch (lines.Length)
        {
            case 0:
                // [Sender          @ HH:mm:ss]
                Console.WriteLine();
                break;
            case 1:
                // [Sender          @ HH:mm:ss]: Hello!
                WriteColored(": ");
                Console.WriteLine(lines[0]);
                break;
            default:
                // [Sender          @ HH:mm:ss]:
                // > this is my
                // > multiline message
                WriteColoredLine(":");
                foreach (string line in lines)
                {
                    WriteColored("> ");
                    Console.WriteLine(line);
                }
                break;
        }
    }

    /// <summary>
    /// Print a prompt.
    /// </summary>
    public void ShowPrompt()
    {
        Console.Out.Write("\n>>> ");
        Console.Out.Flush();
    }

    /// <summary>
    /// Display a received message to the console.
    ///
    /// The message will be properly escaped and indented for multiline messages.
    /// User messages have their message header in brackets.
    /// </summary>
    public void DisplayMessage(Message message)
    {
        if (message.Type != MessageType.Text) return;
        string sender = message.Sender.PadRight(_senderLength).Substring(0, _senderLength);
        WriteColored($"\r[{sender} @ {message.Timestamp:HH:mm:ss}]");
        formatContent(message.Content);
    }

    /// <summary>
    /// Display a system message to the console.
    ///
    /// System messages are indented and have a system message header in braces.
    /// </summary>
    public void DisplaySystem(string message)
    {
        WriteColored($"\r{{System Message   @ {DateTime.Now:HH:mm:ss}}}");
        formatContent(message);
    }

    /// <summary>
    /// Show available commands to the user.
    /// </summary>
    public void ShowHelp()
    {
        WriteColoredLine("Available commands:");
        WriteColoredLine("  /connect <host> <port>   - connect to a server at the given host and port");
        WriteColoredLine("  /listen <port>           - start a server listening on the given port");
        WriteColoredLine("  /user <name>             - sets the username for the session");
        WriteColoredLine("  /peers                   - list connected peers");
        WriteColoredLine("  /history                 - show message history");
        WriteColoredLine("  /clear                   - clears the screen");
        WriteColoredLine("  /quit                    - Disconnect and exit the program");
        WriteColoredLine("  /help                    - show this help message");
        WriteColoredLine("  /create <#room>          - creates a new room");
        WriteColoredLine("  /join <#room>            - joins the specified room");
        WriteColoredLine("  /leave <#room>           - leaves the specified room");
        WriteColoredLine("  /rooms                   - lists all rooms");
        WriteColoredLine("  /msg <#room/@user> [msg] - change messaging target to specified room or user");
        WriteColoredLine("  /peers                   - list known peers");
        WriteColoredLine("  /history                 - view message history");
    }

    /// <summary>
    /// Parse user input and return a CommandResult.
    ///
    /// TODO: test
    /// 1. Check if input starts with "/" - if not, it's a regular message:
    ///    - Return CommandResult with IsCommand = false, Message = input
    ///
    /// 2. If it's a command, split by spaces and parse:
    ///    - "/connect host port" -> CommandType.Connect with Args = [host, port]
    ///    - "/listen port" -> CommandType.Listen with Args = [port]
    ///    - "/peers" -> CommandType.Peers
    ///    - "/history" -> CommandType.History
    ///    - "/quit" or "/exit" -> CommandType.Quit
    ///    - "/help" -> CommandType.Help
    ///    - Unknown command -> CommandType.Unknown with error message
    ///
    /// 3. Validate arguments:
    ///    - /connect requires 2 args (host and port)
    ///    - /listen requires 1 arg (port)
    ///
    /// Hint: Use input.Split(' ', StringSplitOptions.RemoveEmptyEntries)
    /// Hint: Use a switch expression for clean command matching
    /// </summary>
    public CommandResult ParseCommand(string input)
    {
        CommandResult result = new CommandResult();
        if (input.StartsWith("/"))
        {
            result.IsCommand = true;
            result.CommandType = CommandType.Unknown;
            string[] words = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            switch (words[0])
            {
                case "/connect":
                    if (words.Length == 3)
                    {
                        result.CommandType = CommandType.Connect;
                        result.Args = new string[] { words[1], words[2] };
                    }
                    else
                    {
                        WriteColoredLine("Usage: /connect <host> <port>");
                    }
                    break;
                case "/listen":
                    if (words.Length == 2)
                    {
                        result.CommandType = CommandType.Listen;
                        result.Args = new string[] { words[1] };
                    }
                    else
                    {
                        WriteColoredLine("Usage: /listen <port>");
                    }
                    break;
                case "/user":
                    if (words.Length == 2)
                    {
                        result.CommandType = CommandType.User;
                        result.Args = new string[] { words[1] };
                    }
                    else
                    {
                        WriteColoredLine("Usage: /user <username>");
                    }
                    break;
                case "/peers":
                    if (words.Length == 1)
                    {
                        result.CommandType = CommandType.Peers;
                    }
                    else
                    {
                        WriteColoredLine("Usage: /peers");
                    }
                    break;
                case "/history":
                    if (words.Length == 1)
                    {
                        result.CommandType = CommandType.History;
                    }
                    else
                    {
                        WriteColoredLine("Usage: /history");
                    }
                    break;
                case "/quit":
                case "/exit":
                    if (words.Length == 1)
                    {
                        result.CommandType = CommandType.Quit;
                    }
                    else
                    {
                        WriteColoredLine("Usage: /quit");
                    }
                    break;
                case "/help":
                    if (words.Length == 1)
                    {
                        result.CommandType = CommandType.Help;
                    }
                    else
                    {
                        WriteColoredLine("Usage: /help");
                    }
                    break;
                case "/clear":
                    if (words.Length == 1)
                    {
                        result.CommandType = CommandType.Clear;
                    }
                    else
                    {
                        WriteColoredLine("Usage: /clear");
                    }
                    break;
                case "/create":
                    if (words.Length == 2 && words[1][0] == '#')
                    {
                        result.CommandType = CommandType.Create;
                        result.Args = new string[] { words[1] };
                    }
                    else
                    {
                        WriteColoredLine("Usage: /create <#room>");
                    }
                    break;
                case "/join":
                    if (words.Length == 2 && words[1][0] == '#')
                    {
                        result.CommandType = CommandType.Join;
                        result.Args = new string[] { words[1] };
                    }
                    else
                    {
                        WriteColoredLine("Usage: /join <#room>");
                    }
                    break;
                case "/leave":
                    if (words.Length == 2 && words[1][0] == '#')
                    {
                        result.CommandType = CommandType.Leave;
                        result.Args = new string[] { words[1] };
                    }
                    else
                    {
                        WriteColoredLine("Usage: /leave <#room>");
                    }
                    break;
                case "/rooms":
                    if (words.Length == 1)
                    {
                        result.CommandType = CommandType.Rooms;
                    }
                    else
                    {
                        WriteColoredLine("Usage: /rooms");
                    }
                    break;
                case "/msg":
                    if (words.Length == 2)
                    {
                        result.CommandType = CommandType.Message;
                        result.Args = [words[1]];
                    }
                    else if (words.Length >= 3)
                    {
                        result.CommandType = CommandType.Message;
                        String message = String.Join(" ", words, 2, words.Length - 2);
                        result.Args = [words[1], message];
                    }
                    else
                    {
                        WriteColoredLine("Usage: /msg <#room/@user/ID>");
                    }
                    break;
            }
        }
        else
        {
            result.IsCommand = false;
            result.Message = input;
        }
        return result;
    }

    public void WriteColoredLine(string input)
    {
        Console.WriteLine("\x1b[38;5;177m" + input + "\x1b[0m");
    }

    public void WriteColored(string input)
    {
        Console.Write("\x1b[38;5;177m" + input + "\x1b[0m");
    }
}

/// <summary>
/// Types of commands the user can enter
/// </summary>
public enum CommandType
{
    Unknown,
    Connect,
    Listen,
    User,
    Peers,
    History,
    Help,
    Quit,
    Clear,
    Create,
    Join,
    Leave,
    Rooms,
    Message,
}

/// <summary>
/// Result of parsing a user input line
/// </summary>
public class CommandResult
{
    /// <summary>True if the input was a command (started with /)</summary>
    public bool IsCommand { get; set; }

    /// <summary>The type of command parsed</summary>
    public CommandType CommandType { get; set; }

    /// <summary>Arguments for the command (e.g., host and port for /connect)</summary>
    public string[]? Args { get; set; }

    /// <summary>The message content (for non-commands or error messages)</summary>
    public string? Message { get; set; }
}
