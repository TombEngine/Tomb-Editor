using System.Globalization;
using System.Reflection;
using System.Text;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Runs one command on a fresh fixture, on its own STA thread under a <see cref="WindowCreationGuard"/>, and describes what it did: the difference of the
/// level dump, and what happened to the editor (mode, selection, messages, view events, configuration).
/// </summary>
internal static class CommandRunner
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    // A dialog that cannot find an owner window fails before it creates a window; these frames in the stack of the exception tell it.
    private static readonly string[] s_dialogFrames = ["WindowHelper.FindViableOwner", "CustomMessageBox", "UserDialogs.Show", "DialogHost.Show", "ServiceLocator.ResolveService"];

    /// <summary>Runs a command of the fixture and describes the effect.</summary>
    /// <param name="commandName">The name of the command.</param>
    /// <param name="caseName">The name of the case, or an empty string for the primary case.</param>
    /// <param name="selection">What is selected when the command runs.</param>
    public static CommandRunResult Run(string commandName, string caseName, Selection selection)
    {
        CommandRunResult? result = null;
        Exception? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                result = RunOnThread(commandName, caseName, selection);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        if (!thread.Join(s_timeout))
            Assert.Fail($"The command {commandName} did not return within {s_timeout.TotalSeconds:0} seconds; it probably waits for a window.");

        if (failure is not null)
            throw new InvalidOperationException($"The harness failed to run the command {commandName}: {failure.Message}", failure);

        return result!;
    }

    private static CommandRunResult RunOnThread(string commandName, string caseName, Selection selection)
    {
        using var guard = new WindowCreationGuard();

        Editor editor;
        FixtureHandles handles;

        try
        {
            (editor, handles) = FixtureLevel.CreateEditor();
        }
        catch (Exception exception) when (guard.Refused.Count > 0)
        {
            throw new InvalidOperationException("The fixture could not be created; refused windows: " + string.Join("; ", guard.Refused), exception);
        }

        try
        {
            CommandObj command = CommandHandler.GetCommand(commandName);
            var messages = new List<string>();
            var viewEvents = new List<string>();

            selection.Apply(editor, handles);

            editor.EditorEventRaised += eventObject =>
            {
                if (eventObject is Editor.MessageEvent message)
                    messages.Add($"[{message.Type}] {message.Message.Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal)}");
                else if (DescribeViewEvent(eventObject) is { } description)
                    viewEvents.Add(description);
            };

            string before = LevelTextDump.Create(editor.Level);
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

            string after = LevelTextDump.Create(editor.Level);
            List<string> difference = LineDiff.Compare(before, after);
            var text = new StringBuilder();

            text.AppendLine("command: " + command.Name);
            text.AppendLine("friendly name: " + command.FriendlyName);
            text.AppendLine("type: " + command.Type);
            text.AppendLine("case: " + (caseName.Length == 0 ? "(primary)" : caseName));
            text.AppendLine("selection: " + selection.Describe());
            text.AppendLine();
            text.AppendLine("outcome: " + (exception is null ? "completed" : "threw " + exception.GetType().Name + ": " + FirstLine(exception.Message) + " (at " + TopFrame(exception) + ")"));
            text.AppendLine("level: " + (difference.Count == 0 ? "unchanged" : "changed, " + difference.Count + " lines differ from the fixture"));
            AppendSection(text, "messages", messages);
            AppendSection(text, "view events", viewEvents);
            AppendSection(text, "configuration changes", DescribeChanges(configurationBefore, SnapshotConfiguration(editor.Configuration)));
            text.AppendLine("editor before: " + stateBefore);
            text.AppendLine("editor after: " + DescribeEditor(editor));

            if (difference.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("level difference (- fixture, + after the command):");

                foreach (string line in difference)
                    text.AppendLine(line);
            }

            string[] refused = guard.Refused.ToArray();

            if (refused.Length == 0 && exception?.ToString() is { } trace && s_dialogFrames.Any(frame => trace.Contains(frame, StringComparison.Ordinal)))
                refused = ["a dialog or message box, which failed before it created a window (" + TopFrame(exception) + ")"];

            return new CommandRunResult(text.ToString(), refused, exception);
        }
        finally
        {
            editor.Dispose();
        }
    }

    private static void AppendSection(StringBuilder text, string title, IReadOnlyList<string> lines)
    {
        text.AppendLine(title + ": " + (lines.Count == 0 ? "none" : string.Empty));

        foreach (string line in lines)
            text.AppendLine("  " + line);
    }

    private static string TopFrame(Exception exception)
    {
        System.Reflection.MethodBase? method = new System.Diagnostics.StackTrace(exception).GetFrame(0)?.GetMethod();

        return method is null ? "unknown" : method.DeclaringType?.Name + "." + method.Name;
    }

    private static string FirstLine(string text)
        => text.Split('\n')[0].TrimEnd('\r');

    private static string? DescribeViewEvent(IEditorEvent eventObject)
        => eventObject switch
        {
            Editor.ToolWindowToggleEvent toggle => "ToolWindowToggle " + toggle.Name,
            Editor.SwitchLayoutEvent layout => "SwitchLayout " + layout.LayoutIndex,
            Editor.DefaultControlActivationEvent control => "DefaultControlActivation " + control.ContainerName,
            Editor.ToggleFlyModeEvent fly => "ToggleFlyMode " + fly.FlyModeState,
            Editor.ToggleCameraPreviewEvent preview => "ToggleCameraPreview " + preview.PreviewState,
            Editor.ResetCameraEvent => "ResetCamera",
            Editor.MoveCameraToSectorEvent => "MoveCameraToSector",
            Editor.HideSelectionEvent => "HideSelection",
            Editor.ResetPaletteEvent => "ResetPalette",
            Editor.EditorQuitEvent => "EditorQuit",
            Editor.StepHeightChangedEvent step => $"StepHeightChanged {step.Previous} -> {step.Current}",
            Editor.HighlightedSplitChangedEvent split => $"HighlightedSplitChanged {split.Previous} -> {split.Current}",
            Editor.SelectTextureAndCenterViewEvent => "SelectTextureAndCenterView",
            _ => null
        };

    private static string DescribeEditor(Editor editor)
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

    private static string DescribeTexture(TombLib.Utils.TextureArea texture)
        => texture == TombLib.Utils.TextureArea.None ? "none"
            : texture.TextureIsInvisible ? "invisible"
            : $"{texture.BlendMode}/{(texture.DoubleSided ? "double" : "single")}/({texture.TexCoord0.X:0.###},{texture.TexCoord0.Y:0.###})"
                + $"({texture.TexCoord1.X:0.###},{texture.TexCoord1.Y:0.###})({texture.TexCoord2.X:0.###},{texture.TexCoord2.Y:0.###})({texture.TexCoord3.X:0.###},{texture.TexCoord3.Y:0.###})";

    private static string DescribeObject(Editor editor, ObjectInstance instance)
    {
        Room? room = instance.Room;
        int slot = room is null ? -1 : Array.IndexOf(editor.Level.Rooms, room);
        int index = instance is PositionBasedObjectInstance position && room is not null ? room.Objects.ToList().IndexOf(position) : -1;

        return $"{instance.GetType().Name}(room {slot}{(index >= 0 ? ", obj " + index : string.Empty)})";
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

/// <summary>The result of running one command.</summary>
/// <param name="Text">The description that is compared with the golden.</param>
/// <param name="RefusedWindows">The windows that the command tried to open (the guard refused them).</param>
/// <param name="Exception">The exception that the command threw, or <see langword="null"/>.</param>
internal sealed record CommandRunResult(string Text, string[] RefusedWindows, Exception? Exception);
