using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Runs one command on a fresh fixture, on its own STA thread under a <see cref="WindowCreationGuard"/>, and hands the live editor with everything that
/// was measured to a consumer that runs on the same thread: the golden text of the effects is one consumer, the undo round trip is another.
/// </summary>
/// <remarks>
/// <para>
/// The command runs with no window owner (<c>CommandArgs.Window</c> is <see langword="null"/>). Three actions treat a missing owner as silent mode and skip a
/// confirmation: <c>EditorActions.DeleteObjects</c> (the commands Delete and Cut), <c>DeleteRooms</c> (DeleteRooms, Delete in the 2D map, Cut) and
/// <c>AutodetectAndAssignSounds</c>. The runner keeps that mode, because it records the data effect of an answered "Yes". That holds for the first two (the
/// confirmation only gates the deletion; the code after it is the same). It does not hold for AutodetectAndAssignSounds, where "Yes" first clears the selected
/// sounds and silent mode is the answer "No"; no covered command calls it (only the open level path and the level settings dialog do), so no golden depends on it.
/// The goldens of Delete and DeleteRooms say so in a <c>note</c> line. A command that asks without testing for the owner (the DeleteAll commands, the room
/// lock check) still reaches its message box, and the window guard refuses it, so those are skipped as dialogs.
/// </para>
/// <para>
/// The configuration of the fixture turns off what would act from the background (statistics, reloading changed files, autosave), so every event of a case comes
/// from the thread of the case; an event from another thread fails the case.
/// </para>
/// </remarks>
internal static partial class CommandRunner
{
    /// <summary>The commands whose golden carries a note about the missing owner of their confirmation.</summary>
    public static readonly string[] SilentOwnerCommands = ["Delete", "DeleteRooms"];

    // A dialog that cannot find an owner window fails before it creates a window; these frames in the stack of the exception tell it.
    private static readonly string[] s_dialogFrames = ["WindowHelper.FindViableOwner", "CustomMessageBox", "UserDialogs.Show", "DialogHost.Show", "InputBox.Show"];

    /// <summary>Runs a command on a fresh fixture and lets a consumer use the result and the live editor.</summary>
    /// <typeparam name="T">The type that the consumer returns.</typeparam>
    /// <param name="commandCase">The command and what is selected when it runs.</param>
    /// <param name="consume">The consumer; it runs on the thread of the editor, before the editor is disposed.</param>
    /// <param name="culture">The culture of the thread of the case, or <see langword="null"/> for the invariant culture.</param>
    /// <param name="withoutUiState">Whether to build the dumps without the state of the user interface too (the undo and random tests compare those).</param>
    public static T Run<T>(CommandCase commandCase, Func<CommandExecution, T> consume, CultureInfo? culture = null, bool withoutUiState = false)
        => StaWorker.Run($"The command {commandCase}", () => RunOnThread(commandCase, consume, withoutUiState), culture: culture);

    private static T RunOnThread<T>(CommandCase commandCase, Func<CommandExecution, T> consume, bool withoutUiState)
    {
        using var guard = new WindowCreationGuard();

        Editor editor;
        FixtureHandles handles;

        try
        {
            (editor, handles) = FixtureEditor.Create(commandCase.Selection.Fixture);
        }
        catch (Exception exception) when (guard.Refused.Count > 0)
        {
            throw new InvalidOperationException("The fixture could not be created; refused windows: " + string.Join("; ", guard.Refused), exception);
        }

        // The editor and its watchers are disposed before the next case starts: this method ends before the worker thread does, and the worker is joined.
        try
        {
            CommandObj command = CommandHandler.GetCommand(commandCase.Command);
            int threadId = Environment.CurrentManagedThreadId;
            object sync = new();
            var messages = new List<string>();
            var events = new List<string>();
            var foreignEvents = new List<string>();

            commandCase.Selection.Apply(editor, handles);

            foreach (string preparation in commandCase.Prelude ?? [])
                CommandHandler.GetCommand(preparation).Execute(new CommandArgs { Editor = editor });

            commandCase.Setup?.Invoke(editor, handles);

            editor.EditorEventRaised += eventObject =>
            {
                lock (sync)
                {
                    if (Environment.CurrentManagedThreadId != threadId)
                    {
                        foreignEvents.Add(eventObject.GetType().Name);
                        return;
                    }

                    if (eventObject is Editor.MessageEvent message)
                        messages.Add($"[{message.Type}] {message.Message.Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal)}");

                    events.Add(DescribeEvent(editor, eventObject));
                }
            };

            string before = LevelTextDump.Create(editor.Level);
            string beforeWithoutUiState = withoutUiState ? LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState) : string.Empty;
            string stateBefore = DescribeEditor(editor);
            Dictionary<string, string> configurationBefore = SnapshotConfiguration(editor.Configuration);
            Dictionary<string, string> settingsBefore = SnapshotSettings(editor.Settings);
            Exception? exception = null;

            try
            {
                if (commandCase.Action is { } action)
                    action(editor, handles);
                else
                    command.Execute(new CommandArgs { Editor = editor });
            }
            catch (Exception caught)
            {
                exception = caught;
            }

            lock (sync)
            {
                if (foreignEvents.Count > 0)
                    throw new InvalidOperationException($"The case {commandCase} raised events on another thread: {string.Join(", ", foreignEvents)}. Something acts in the background.");
            }

            string[] refused = guard.Refused.ToArray();

            if (refused.Length == 0 && exception is not null && DescribeDialogFailure(exception) is { } failure)
                refused = [failure];

            var execution = new CommandExecution
            {
                Case = commandCase,
                Command = command,
                Editor = editor,
                Handles = handles,
                DumpBefore = before,
                DumpBeforeWithoutUiState = beforeWithoutUiState,
                DumpAfter = LevelTextDump.Create(editor.Level),
                DumpAfterWithoutUiState = withoutUiState ? LevelTextDump.Create(editor.Level, LevelDumpOptions.WithoutUiState) : string.Empty,
                EditorBefore = stateBefore,
                EditorAfter = DescribeEditor(editor),
                Exception = exception,
                RefusedWindows = refused,
                Messages = messages,
                Events = events,
                ConfigurationChanges = [.. DescribeChanges(configurationBefore, SnapshotConfiguration(editor.Configuration)).Union(DescribeChanges(settingsBefore, SnapshotSettings(editor.Settings))).Order(StringComparer.Ordinal)]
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
            ? $"({editor.SelectedSectors.Bounds.X0},{editor.SelectedSectors.Bounds.Y0})-({editor.SelectedSectors.Bounds.X1},{editor.SelectedSectors.Bounds.Y1})"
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
            Editor.ConfigurationChangedEvent configuration => $"keys={configuration.UpdateKeyboardShortcuts} layout={configuration.UpdateLayout}",
            IEditorObjectChangedEvent changed => $"{changed.ChangeType} {DescribeObject(editor, changed.Object, changed.Room)}",
            IEditorRoomEvent roomEvent => "room " + Slot(roomEvent.Room),
            _ => string.Empty
        };

        return details.Length == 0 ? name : name + " " + details;
    }

    // A dialog that cannot find an owner window, or a dialog service that is not registered (there is no application), fails before it creates a window.
    // The service must be a dialog or a picker: another service that is missing is a different failure and is no dialog.
    private static string? DescribeDialogFailure(Exception exception)
    {
        if (s_dialogFrames.Any(frame => exception.ToString().Contains(frame, StringComparison.Ordinal)))
            return "dialog detector: " + exception.GetType().Name + " at " + TopFrame(exception);

        Match missing = MissingService().Match(exception.Message);

        if (exception is InvalidOperationException && missing.Success && DialogServiceName().IsMatch(missing.Groups["type"].Value))
            return "dialog detector: " + exception.GetType().Name + " at " + TopFrame(exception) + " (service " + missing.Groups["type"].Value + " is not registered)";

        return null;
    }

    [GeneratedRegex(@"^Service of type (?<type>\S+) is not registered\.$")]
    private static partial Regex MissingService();

    [GeneratedRegex("Dialog|Picker|InputBox|MessageBox")]
    private static partial Regex DialogServiceName();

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

    // The settings by the names that the goldens give them: the names of the properties of the old configuration, and of the properties of its layout and its tools.
    private static Dictionary<string, string> SnapshotSettings(ISettings settings)
    {
        var snapshot = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (LegacySetting setting in LegacyConfigurationMap.PlainSettings)
        {
            if (settings.GetValue(setting.Descriptor) is { } value && IsScalar(value))
                snapshot[setting.Property] = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        CollectScalars(snapshot, settings.Get(UiStateSettings.CurrentLayout), "Window_Layout.");
        CollectScalars(snapshot, settings.Get(UiStateSettings.LastGeometryTool), "UI_LastGeometryTool.");
        CollectScalars(snapshot, settings.Get(UiStateSettings.LastTexturingTool), "UI_LastTexturingTool.");
        CollectScalars(snapshot, settings.Get(UiStateSettings.LastObjectPlacementTool), "UI_LastObjectPlacementTool.");

        return snapshot;
    }

    private static void CollectScalars(Dictionary<string, string> snapshot, object instance, string prefix)
    {
        foreach (PropertyInfo property in instance.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length == 0 && property.GetValue(instance) is { } value && IsScalar(value))
                snapshot[prefix + property.Name] = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }
    }

    private static bool IsScalar(object value)
        => value is bool or string or Enum or int or float or double or short or byte or uint or long;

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

    /// <summary>Gets the dump of the fixture before the command, without the state of the user interface; empty unless the run asked for it.</summary>
    public required string DumpBeforeWithoutUiState { get; init; }

    /// <summary>Gets the full dump after the command.</summary>
    public required string DumpAfter { get; init; }

    /// <summary>Gets the dump after the command, without the state of the user interface; empty unless the run asked for it.</summary>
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
