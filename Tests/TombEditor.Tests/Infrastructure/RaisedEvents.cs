using TombLib.LevelData;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// Writes down what an action tells the views: the events of the editor in their order, each with its room or its object, as short lines that a test compares. The event of the statistics is left out: it comes from the
/// background.
/// </summary>
internal static class RaisedEvents
{
    /// <summary>Runs an action and gives the events that it raised.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="action">The action.</param>
    /// <returns>One line for each event, such as <c>RoomGeometryChanged Room 0</c>.</returns>
    public static List<string> Of(Editor editor, Action action)
    {
        var lines = new List<string>();

        // The statistics are counted in the background, so their event can come at any time.
        void Write(IEditorEvent raised)
        {
            if (raised is not Editor.StatisticsChangedEvent)
                lines.Add(Describe(raised));
        }

        editor.EditorEventRaised += Write;

        try
        {
            action();
        }
        finally
        {
            editor.EditorEventRaised -= Write;
        }

        return lines;
    }

    private static string Describe(IEditorEvent raised)
    {
        string name = raised.GetType().Name;

        if (name.EndsWith("Event", StringComparison.Ordinal))
            name = name[..^"Event".Length];

        return raised switch
        {
            Editor.MessageEvent message => $"{name} {message.Type}: {message.Message.ReplaceLineEndings("|")}",
            Editor.ObjectChangedEvent change => $"{name} {change.ChangeType} {Name(change.Object)} in {change.Room?.Name ?? "no room"}",
            Editor.SelectedObjectChangedEvent change => $"{name} {Name(change.Current)}",
            Editor.SelectedRoomsChangedEvent change => $"{name} {string.Join(", ", change.Current.Select(room => room.Name))}",
            IEditorRoomEvent change => $"{name} {change.Room.Name}",
            _ => name
        };
    }

    private static string Name(ObjectInstance? instance)
        => instance?.GetType().Name ?? "nothing";
}
