using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Shell;
using TombEditor.Statistics;
using TombLib.LevelData;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// Writes down what an action tells the views and asks of the main window (<see cref="RequestWindow"/>, in place of the one of the workspace): the messages and the requests in their order, each with its room or its object, as short lines that a test compares, under the names of the recorded files (<see cref="MessageNames"/>).
/// The message of the statistics is left out: it comes from the background.
/// </summary>
internal static class HeardMessages
{
    /// <summary>Runs an action and gives the messages that it sent.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="action">The action.</param>
    /// <returns>One line for each message, such as <c>RoomGeometryChanged Room 0</c>.</returns>
    public static List<string> Of(Workspace workspace, Action action)
    {
        var lines = new List<string>();

        Write(workspace, action, lines.Add);
        return lines;
    }

    /// <summary>Runs an action and gives a line for each message at the moment when it is heard, for a test that writes other things between them.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="action">The action.</param>
    /// <param name="write">Takes the line, on the thread of the views.</param>
    public static void Write(Workspace workspace, Action action, Action<string> write)
    {
        // The statistics are counted in the background, so their message can come at any time.
        using IDisposable listening = workspace.Hear(message =>
        {
            if (message is LevelStatisticsChangedMessage)
                return;

            foreach (object part in MessageNames.Split(message))
                write(Describe(part));
        });

        using IDisposable window = workspace.Get<ShellCommands>().Attach(new RequestWindow(request => write(Shorten(request))));

        action();
    }

    /// <summary>Gives the lines by which the recorded reactions of the main window name a message: the text of a notification, the name of every other message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>One line, or one for each room.</returns>
    public static IEnumerable<string> Lines(object message)
        => MessageNames.Split(message).Select(static part => part switch
        {
            NotificationPostedMessage note => $"message {note.Type} {note.Text.ReplaceLineEndings(" ")}",
            NotificationsClearedMessage => "message None ",
            _ => "event " + MessageNames.Of(part)
        });

    private static string Describe(object message)
    {
        string name = Shorten(MessageNames.Of(message));

        return message switch
        {
            NotificationPostedMessage note => $"{name} {note.Type}: {note.Text.ReplaceLineEndings("|")}",
            NotificationsClearedMessage => $"{name} None: ",
            ObjectChangedMessage change => $"{name} {change.ChangeType} {Name(change.Object)} in {change.Room?.Name ?? "no room"}",
            ObjectSelectionChangedMessage change => $"{name} {Name(change.Current)}",
            RoomSelectionChangedMessage change => $"{name} {string.Join(", ", change.Current.Select(room => room.Name))}",
            _ => MessageNames.RoomOf(message) is { } room ? $"{name} {room.Name}" : name
        };
    }

    private static string Shorten(string name)
        => name.EndsWith("Event", StringComparison.Ordinal) ? name[..^"Event".Length] : name;

    private static string Name(ObjectInstance? instance)
        => instance?.GetType().Name ?? "nothing";
}
