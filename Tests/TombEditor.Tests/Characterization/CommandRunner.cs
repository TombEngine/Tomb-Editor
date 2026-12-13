using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using TestSupport;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Runs one command on a fresh fixture, on its own STA thread under a <see cref="WindowCreationGuard"/>, and hands the live editor with everything that
/// was measured to a consumer that runs on the same thread: the golden text of the effects is one consumer, the undo round trip is another.
/// </summary>
internal static class CommandRunner
{
    // A dialog that cannot find an owner window fails before it creates a window; these frames in the stack of the exception tell it.
    private static readonly string[] s_dialogFrames =
        ["WindowHelper.FindViableOwner", "CustomMessageBox", "UserDialogs.Show", "DialogHost.Show", "ServiceLocator.ResolveService"];

    /// <summary>Runs a command on a fresh fixture and lets a consumer use the result and the live editor.</summary>
    /// <typeparam name="T">The type that the consumer returns.</typeparam>
    /// <param name="commandCase">The command and what is selected when it runs.</param>
    /// <param name="consume">The consumer; it runs on the thread of the editor, before the editor is disposed.</param>
    public static T Run<T>(CommandCase commandCase, Func<CommandExecution, T> consume)
        => StaWorker.Run($"The command {commandCase}", () => RunOnThread(commandCase, consume));

    private static T RunOnThread<T>(CommandCase commandCase, Func<CommandExecution, T> consume)
    {
        using var guard = new WindowCreationGuard();

        Editor editor;
        FixtureHandles handles;

        try
        {
            (editor, handles) = FixtureLevel.CreateEditor(commandCase.Selection.Fixture);
        }
        catch (Exception exception) when (guard.Refused.Count > 0)
        {
            throw new InvalidOperationException("The fixture could not be created; refused windows: " + string.Join("; ", guard.Refused), exception);
        }

        try
        {
            CommandObj command = CommandHandler.GetCommand(commandCase.Command);
            var messages = new List<string>();
            var events = new List<string>();

            commandCase.Selection.Apply(editor, handles);

            foreach (string preparation in commandCase.Prelude ?? [])
                CommandHandler.GetCommand(preparation).Execute(new CommandArgs { Editor = editor });

            editor.EditorEventRaised += eventObject =>
            {
                if (eventObject is Editor.MessageEvent message)
                    messages.Add($"[{message.Type}] {message.Message.Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal)}");

                events.Add(DescribeEvent(editor, eventObject));
            };

            string before = LevelTextDump.Create(editor.Level);
            string beforeWithoutUiState = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState);
            string stateBefore = DescribeEditor(editor);
            Dictionary<string, string> configurationBefore = SnapshotConfiguration(editor.Configuration);
            Exception? exception = null;

            try
            {
                command.Execute(new CommandArgs { Editor = editor });
            }
            catch (Exception caught)
            {
                exception = caught;
            }

            string[] refused = guard.Refused.ToArray();

            if (refused.Length == 0 && exception?.ToString() is { } trace && s_dialogFrames.Any(frame => trace.Contains(frame, StringComparison.Ordinal)))
                refused = ["a dialog or message box, which failed before it created a window (" + TopFrame(exception) + ")"];

            var execution = new CommandExecution
            {
                Case = commandCase,
                Command = command,
                Editor = editor,
                Handles = handles,
                DumpBefore = before,
                DumpBeforeWithoutUiState = beforeWithoutUiState,
                DumpAfter = LevelTextDump.Create(editor.Level),
                DumpAfterWithoutUiState = LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState),
                EditorBefore = stateBefore,
                EditorAfter = DescribeEditor(editor),
                Exception = exception,
                RefusedWindows = refused,
                Messages = messages,
                Events = events,
                ConfigurationChanges = DescribeChanges(configurationBefore, SnapshotConfiguration(editor.Configuration))
            };

            return consume(execution);
        }
        finally
        {
            editor.Dispose();
        }
    }

    /// <summary>Describes the state of an editor in one line: mode, selection, action, undo and redo, texture and tool.</summary>
    /// <param name="editor">The editor.</param>
    public static string DescribeEditor(Editor editor)
    {
        Level level = editor.Level;
        string Slot(Room? room) => room is null ? "none" : Array.IndexOf(level.Rooms, room).ToString(CultureInfo.InvariantCulture);

        string selectedObject = editor.SelectedObject is { } instance ? DescribeObject(editor, instance) : "none";
        string sectors = editor.SelectedSectors.Valid
            ? $"({editor.SelectedSectors.Area.X0},{editor.SelectedSectors.Area.Y0})-({editor.SelectedSectors.Area.X1},{editor.SelectedSectors.Area.Y1})"
            : "none";

        return $"mode={editor.Mode} room={Slot(editor.SelectedRoom)} rooms=[{string.Join(", ", editor.SelectedRooms.Select(Slot))}] sectors={sectors}"
            + $" object={selectedObject} action={editor.Action?.GetType().Name ?? "none"} highlightedSplit={editor.HighlightedSplit}"
            + $" bookmark={(editor.BookmarkedObject is { } bookmark ? DescribeObject(editor, bookmark) : "none")} flyMode={editor.FlyMode}"
            + $" cameraPreview={editor.CameraPreviewMode} unsavedChanges={editor.HasUnsavedChanges} undo={editor.UndoManager.UndoPossible}"
            + $" redo={editor.UndoManager.RedoPossible} tool={editor.Tool.Tool} texture={DescribeTexture(editor.SelectedTexture)}"
            + $" chosenItems={editor.ChosenItems.Count}";
    }

    private static string DescribeTexture(TextureArea texture)
    {
        static string Coordinate(float value)
            => value.ToString("0.###", CultureInfo.InvariantCulture);

        static string Point(Vector2 point)
            => "(" + Coordinate(point.X) + "," + Coordinate(point.Y) + ")";

        if (texture == TextureArea.None)
            return "none";

        if (texture.TextureIsInvisible)
            return "invisible";

        return $"{texture.BlendMode}/{(texture.DoubleSided ? "double" : "single")}/{Point(texture.TexCoord0)}{Point(texture.TexCoord1)}{Point(texture.TexCoord2)}{Point(texture.TexCoord3)}";
    }

    private static string DescribeObject(Editor editor, ObjectInstance instance, Room? roomOverride = null)
    {
        Room? room = instance.Room ?? roomOverride;
        int slot = room is null ? -1 : Array.IndexOf(editor.Level.Rooms, room);
        int index = instance is PositionBasedObjectInstance position && room is not null ? room.Objects.ToList().IndexOf(position) : -1;

        return $"{instance.GetType().Name}(room {slot.ToString(CultureInfo.InvariantCulture)}{(index >= 0 ? ", obj " + index.ToString(CultureInfo.InvariantCulture) : string.Empty)})";
    }

    // The name of every event with what identifies its room or object, so a change in what the editor tells its views shows in the goldens.
    private static string DescribeEvent(Editor editor, IEditorEvent eventObject)
    {
        string name = eventObject.GetType().Name;
        string Slot(Room? room) => room is null ? "none" : Array.IndexOf(editor.Level.Rooms, room).ToString(CultureInfo.InvariantCulture);

        string details = eventObject switch
        {
            Editor.ToolWindowToggleEvent toggle => toggle.Name,
            Editor.SwitchLayoutEvent layout => layout.LayoutIndex.ToString(CultureInfo.InvariantCulture),
            Editor.DefaultControlActivationEvent control => control.ContainerName,
            Editor.ToggleFlyModeEvent fly => fly.FlyModeState.ToString(),
            Editor.ToggleCameraPreviewEvent preview => preview.PreviewState.ToString(),
            Editor.StepHeightChangedEvent step => $"{step.Previous} -> {step.Current}",
            Editor.HighlightedSplitChangedEvent split => $"{split.Previous} -> {split.Current}",
            Editor.ModeChangedEvent mode => $"{mode.Previous} -> {mode.Current}",
            Editor.ActionChangedEvent action => $"{action.Previous?.GetType().Name ?? "none"} -> {action.Current?.GetType().Name ?? "none"}",
            Editor.SelectedRoomsChangedEvent rooms => $"[{string.Join(", ", rooms.Current.Select(Slot))}]",
            Editor.SelectedObjectChangedEvent selected => $"{(selected.Previous is { } previous ? DescribeObject(editor, previous) : "none")} -> {(selected.Current is { } current ? DescribeObject(editor, current) : "none")}",
            Editor.HasUnsavedChangesChangedEvent unsaved => unsaved.Current.ToString(),
            Editor.UndoStackChangedEvent stack => $"undo={stack.UndoPossible} redo={stack.RedoPossible}",
            Editor.ConfigurationChangedEvent configuration => $"keys={configuration.UpdateKeyboardShortcuts} layout={configuration.UpdateLayout} save={configuration.Save}",
            IEditorObjectChangedEvent changed => $"{changed.ChangeType} {DescribeObject(editor, changed.Object, changed.Room)}",
            IEditorRoomEvent roomEvent => "room " + Slot(roomEvent.Room),
            _ => string.Empty
        };

        return details.Length == 0 ? name : name + " " + details;
    }

    /// <summary>Describes an exception by its type, its first message line and the method that threw it.</summary>
    /// <param name="exception">The exception.</param>
    public static string DescribeException(Exception exception)
        => $"{exception.GetType().Name}: {exception.Message.Split('\n')[0].TrimEnd('\r')} (at {TopFrame(exception)})";

    private static string TopFrame(Exception exception)
    {
        MethodBase? method = new StackTrace(exception).GetFrame(0)?.GetMethod();

        return method is null ? "unknown" : method.DeclaringType?.Name + "." + method.Name;
    }

    private static Dictionary<string, string> SnapshotConfiguration(Configuration configuration)
    {
        var snapshot = new Dictionary<string, string>(StringComparer.Ordinal);

        Collect(snapshot, configuration, string.Empty, 0);
        return snapshot;
    }

    private static void Collect(Dictionary<string, string> snapshot, object instance, string prefix, int depth)
    {
        foreach (PropertyInfo property in instance.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanRead || !property.CanWrite || property.GetIndexParameters().Length != 0)
                continue;

            object? value = property.GetValue(instance);
            Type type = property.PropertyType;

            if (value is bool or string or Enum or int or float or double or short or byte or uint or long)
                snapshot[prefix + property.Name] = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            else if (value is not null && depth < 2 && type.Namespace == "TombEditor" && type != typeof(HotkeySets))
                Collect(snapshot, value, prefix + property.Name + ".", depth + 1);
        }
    }

    private static List<string> DescribeChanges(Dictionary<string, string> before, Dictionary<string, string> after)
        => after.Where(pair => !before.TryGetValue(pair.Key, out string? old) || old != pair.Value)
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => $"{pair.Key}: {(before.TryGetValue(pair.Key, out string? old) ? old : "(none)")} -> {pair.Value}")
            .ToList();
}

/// <summary>Everything that was measured when one command ran, with the live editor. It is valid on the thread of the editor, while the consumer runs.</summary>
internal sealed class CommandExecution
{
    /// <summary>Gets the command and the selection.</summary>
    public required CommandCase Case { get; init; }

    /// <summary>Gets the command.</summary>
    public required CommandObj Command { get; init; }

    /// <summary>Gets the live editor after the command ran.</summary>
    public required Editor Editor { get; init; }

    /// <summary>Gets the objects of the fixture.</summary>
    public required FixtureHandles Handles { get; init; }

    /// <summary>Gets the full dump of the fixture before the command.</summary>
    public required string DumpBefore { get; init; }

    /// <summary>Gets the dump of the fixture before the command, without the state of the user interface.</summary>
    public required string DumpBeforeWithoutUiState { get; init; }

    /// <summary>Gets the full dump after the command.</summary>
    public required string DumpAfter { get; init; }

    /// <summary>Gets the dump after the command, without the state of the user interface.</summary>
    public required string DumpAfterWithoutUiState { get; init; }

    /// <summary>Gets the state of the editor before the command.</summary>
    public required string EditorBefore { get; init; }

    /// <summary>Gets the state of the editor after the command.</summary>
    public required string EditorAfter { get; init; }

    /// <summary>Gets the exception that the command threw, or <see langword="null"/>.</summary>
    public required Exception? Exception { get; init; }

    /// <summary>Gets the windows that the command tried to open (the guard refused them), or a note about a dialog that failed before it made a window.</summary>
    public required string[] RefusedWindows { get; init; }

    /// <summary>Gets the messages that the command sent to the user.</summary>
    public required IReadOnlyList<string> Messages { get; init; }

    /// <summary>Gets every editor event that the command raised, in order, with its room or object.</summary>
    public required IReadOnlyList<string> Events { get; init; }

    /// <summary>Gets the changes that the command made to the configuration.</summary>
    public required IReadOnlyList<string> ConfigurationChanges { get; init; }

    /// <summary>Creates the dump of the live level, as it is now.</summary>
    /// <param name="options">What to write.</param>
    public string Dump(LevelDumpOptions options)
        => LevelTextDump.Create(Editor.Level, options);
}
