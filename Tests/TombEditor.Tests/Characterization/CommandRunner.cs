using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Statistics;
using TombEditor.Tests.Infrastructure;
using TombEditor.Undo;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Runs one command on a fresh fixture, on its own STA thread under a <see cref="WindowCreationGuard"/>, and hands the live workspace with everything that
/// was measured to a consumer that runs on the same thread: the golden text of the effects is one consumer, the undo round trip is another.
/// </summary>
/// <remarks>
/// <para>
/// The command runs with no window owner (<c>CommandArgs.Window</c> is <see langword="null"/>). Three actions treat a missing owner as silent mode and skip a
/// confirmation: <c>ObjectDeletionCommands.Delete</c> (the commands Delete and Cut), <c>DeleteRooms</c> (DeleteRooms, Delete in the 2D map, Cut) and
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

    /// <summary>Runs a command on a fresh fixture and lets a consumer use the result and the live workspace.</summary>
    /// <typeparam name="T">The type that the consumer returns.</typeparam>
    /// <param name="commandCase">The command and what is selected when it runs.</param>
    /// <param name="consume">The consumer; it runs on the thread of the run, before the workspace is disposed.</param>
    /// <param name="culture">The culture of the thread of the case, or <see langword="null"/> for the invariant culture.</param>
    /// <param name="withoutUiState">Whether to build the dumps without the state of the user interface too (the undo and random tests compare those).</param>
    public static T Run<T>(CommandCase commandCase, Func<CommandExecution, T> consume, CultureInfo? culture = null, bool withoutUiState = false)
        => StaWorker.Run($"The command {commandCase}", () => RunOnThread(commandCase, consume, withoutUiState), culture: culture);

    private static T RunOnThread<T>(CommandCase commandCase, Func<CommandExecution, T> consume, bool withoutUiState)
    {
        // As the UI thread of the program does, this thread gets the end of its background work as a message. Without that, the end would come on a thread of the pool, now and then in the middle of the
        // case. Nothing reads the messages, because a case ends with its command.
        SynchronizationContext.SetSynchronizationContext(new QueuedSynchronizationContext());

        // The messages of the commands come from the language files, whichever test runs first.
        if (AppLocalization.Instance.LanguageTag is null)
            _ = AppLocalization.Instance.LoadLanguage("en");

        using var guard = new WindowCreationGuard();

        Workspace workspace;
        FixtureHandles handles;

        try
        {
            (workspace, handles) = FixtureWorkspace.Create(commandCase.Selection.Fixture);
        }
        catch (Exception exception) when (guard.Refused.Count > 0)
        {
            throw new InvalidOperationException("The fixture could not be created; refused windows: " + string.Join("; ", guard.Refused), exception);
        }

        // The workspace and its watchers are disposed before the next case starts: this method ends before the worker thread does, and the worker is joined.
        try
        {
            CommandObj command = CommandHandler.GetCommand(commandCase.Command);
            int threadId = Environment.CurrentManagedThreadId;
            object sync = new();
            var messages = new List<string>();
            var events = new List<string>();
            var foreignEvents = new List<string>();

            commandCase.Selection.Apply(workspace, handles);

            foreach (string preparation in commandCase.Prelude ?? [])
                CommandHandler.GetCommand(preparation).Execute(new CommandArgs(null, workspace.Get<LevelSession>()));

            commandCase.Setup?.Invoke(workspace, handles);

            workspace.Hear(eventObject =>
            {
                // The statistics are counted in the background, so their event can come at any time.
                if (eventObject is LevelStatisticsChangedMessage)
                    return;

                lock (sync)
                {
                    if (Environment.CurrentManagedThreadId != threadId)
                    {
                        foreignEvents.Add(MessageNames.Of(eventObject));
                        return;
                    }

                    if (eventObject is NotificationsClearedMessage)
                        messages.Add("[None] ");

                    if (eventObject is NotificationPostedMessage message)
                        messages.Add($"[{message.Type}] {message.Text.Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal)}");

                    events.AddRange(MessageNames.Split(eventObject).Select(part => DescribeEvent(workspace, part)));
                }
            });

            using IDisposable window = workspace.Get<ShellCommands>().Attach(new RequestWindow(request =>
            {
                lock (sync)
                    (Environment.CurrentManagedThreadId == threadId ? events : foreignEvents).Add(request);
            }));

            string before = LevelTextDump.Create(workspace.Level);
            string beforeWithoutUiState = withoutUiState ? LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState) : string.Empty;
            string stateBefore = DescribeEditor(workspace);
            Dictionary<string, string> settingsBefore = SnapshotSettings(workspace.Settings);
            Exception? exception = null;

            try
            {
                if (commandCase.Action is { } action)
                    action(workspace, handles);
                else
                    command.Execute(new CommandArgs(null, workspace.Get<LevelSession>()));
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
                Workspace = workspace,
                Handles = handles,
                DumpBefore = before,
                DumpBeforeWithoutUiState = beforeWithoutUiState,
                DumpAfter = LevelTextDump.Create(workspace.Level),
                DumpAfterWithoutUiState = withoutUiState ? LevelTextDump.Create(workspace.Level, LevelDumpOptions.WithoutUiState) : string.Empty,
                EditorBefore = stateBefore,
                EditorAfter = DescribeEditor(workspace),
                Exception = exception,
                RefusedWindows = refused,
                Messages = messages,
                Events = events,
                ConfigurationChanges = DescribeChanges(settingsBefore, SnapshotSettings(workspace.Settings))
            };

            return consume(execution);
        }
        finally
        {
            workspace.Dispose();
        }
    }

    /// <summary>Describes the state of a workspace in one line: mode, selection, action, undo and redo, texture and tool.</summary>
    /// <param name="workspace">The workspace.</param>
    public static string DescribeEditor(Workspace workspace)
    {
        Level level = workspace.Level;
        string Slot(Room? room) => room is null ? "none" : Array.IndexOf(level.Rooms, room).ToString(CultureInfo.InvariantCulture);

        string selectedObject = workspace.Selection.Object is { } instance ? DescribeObject(workspace, instance) : "none";
        string sectors = workspace.Selection.Sectors.Valid
            ? $"({workspace.Selection.Sectors.Bounds.X0},{workspace.Selection.Sectors.Bounds.Y0})-({workspace.Selection.Sectors.Bounds.X1},{workspace.Selection.Sectors.Bounds.Y1})"
            : "none";

        return $"mode={workspace.Modes.Mode} room={Slot(workspace.Room)} rooms=[{string.Join(", ", workspace.Selection.Rooms.Select(Slot))}] sectors={sectors}"
            + $" object={selectedObject} action={workspace.Modes.Action?.GetType().Name ?? "none"} highlightedSplit={workspace.Modes.HighlightedSplit}"
            + $" bookmark={(workspace.Picks.Bookmark is { } bookmark ? DescribeObject(workspace, bookmark) : "none")} flyMode={workspace.Get<IViewportService>().FlyMode}"
            + $" cameraPreview={workspace.Get<IViewportService>().CameraPreview} unsavedChanges={workspace.Document.HasUnsavedChanges} undo={workspace.Undo.UndoPossible}"
            + $" redo={workspace.Undo.RedoPossible} tool={workspace.Modes.Tool.Tool} texture={DescribeTexture(workspace.Picks.Texture)}"
            + $" chosenItems={workspace.Picks.ChosenItems.Count}";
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

    private static string DescribeObject(Workspace workspace, ObjectInstance instance, Room? roomOverride = null)
    {
        Room? room = instance.Room ?? roomOverride;
        int slot = room is null ? -1 : Array.IndexOf(workspace.Level.Rooms, room);
        int index = instance is PositionBasedObjectInstance position && room is not null ? room.Objects.ToList().IndexOf(position) : -1;

        return $"{instance.GetType().Name}(room {slot.ToString(CultureInfo.InvariantCulture)}{(index >= 0 ? ", obj " + index.ToString(CultureInfo.InvariantCulture) : string.Empty)})";
    }

    // The name of every event with what identifies its room or object, so a change in what the editor tells its views shows in the goldens.
    private static string DescribeEvent(Workspace workspace, object eventObject)
    {
        string name = MessageNames.Of(eventObject);
        string Slot(Room? room) => room is null ? "none" : Array.IndexOf(workspace.Level.Rooms, room).ToString(CultureInfo.InvariantCulture);

        string details = eventObject switch
        {
            ToolWindowToggleRequestedMessage toggle => toggle.Name,
            LayoutSwitchRequestedMessage layout => layout.LayoutIndex.ToString(CultureInfo.InvariantCulture),
            FlyModeToggledMessage fly => fly.On.ToString(),
            CameraPreviewToggledMessage preview => preview.On.ToString(),
            StepHeightChangedMessage step => $"{step.Previous} -> {step.Current}",
            HighlightedSplitChangedMessage split => $"{split.Previous} -> {split.Current}",
            ModeChangedMessage mode => $"{mode.Previous} -> {mode.Current}",
            ActionChangedMessage action => $"{action.Previous?.GetType().Name ?? "none"} -> {action.Current?.GetType().Name ?? "none"}",
            RoomSelectionChangedMessage rooms => $"[{string.Join(", ", rooms.Current.Select(Slot))}]",
            ObjectSelectionChangedMessage selected => $"{(selected.Previous is { } previous ? DescribeObject(workspace, previous) : "none")} -> {(selected.Current is { } current ? DescribeObject(workspace, current) : "none")}",
            UnsavedChangesChangedMessage unsaved => unsaved.Current.ToString(),
            UndoStackChangedMessage stack => $"undo={stack.UndoPossible} redo={stack.RedoPossible}",
            SettingsAppliedMessage configuration => $"keys={configuration.UpdateKeyboardShortcuts} layout={configuration.UpdateLayout}",
            ObjectChangedMessage changed => $"{changed.ChangeType} {DescribeObject(workspace, changed.Object, changed.Room)}",
            _ => MessageNames.RoomOf(eventObject) is { } room ? "room " + Slot(room) : string.Empty
        };

        return details.Length == 0 ? name : name + " " + details;
    }

    // A dialog that cannot find an owner window, or a dialog service that is not registered (there is no application), fails before it creates a window.
    // The service must be a dialog or a picker: another service that is missing is a different failure and is no dialog.
    // The method that threw is not named: a build that is optimized can put a small one into its caller, so its name depends on how long the tests have run.
    private static string? DescribeDialogFailure(Exception exception)
    {
        Match missing = MissingService().Match(exception.Message);

        if (exception is InvalidOperationException && missing.Success && DialogServiceName().IsMatch(missing.Groups["type"].Value))
            return "dialog detector: " + exception.GetType().Name + ", service " + missing.Groups["type"].Value + " is not registered";

        string stack = exception.ToString();

        return s_dialogFrames.FirstOrDefault(frame => stack.Contains(frame, StringComparison.Ordinal)) is { } dialog
            ? "dialog detector: " + exception.GetType().Name + " in " + dialog
            : null;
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

    private static List<string> DescribeChanges(Dictionary<string, string> before, Dictionary<string, string> after)
        => after.Where(pair => !before.TryGetValue(pair.Key, out string? old) || old != pair.Value)
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => $"{pair.Key}: {(before.TryGetValue(pair.Key, out string? old) ? old : "(none)")} -> {pair.Value}")
            .ToList();
}

/// <summary>Everything that was measured when one command ran, with the live workspace. It is valid on the thread of the run, while the consumer runs.</summary>
internal sealed class CommandExecution
{
    /// <summary>Gets the command and the selection.</summary>
    public required CommandCase Case { get; init; }

    /// <summary>Gets the command.</summary>
    public required CommandObj Command { get; init; }

    /// <summary>Gets the live workspace after the command ran.</summary>
    public required Workspace Workspace { get; init; }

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
        => LevelTextDump.Create(Workspace.Level, options);
}
