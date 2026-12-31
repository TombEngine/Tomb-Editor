using CommunityToolkit.Mvvm.Messaging;
using DarkUI.WPF.CustomControls;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using TestSupport;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.WPF;
using TombLib.WPF.CustomControls;
using WadTool.Controls;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.DockableViews.AnimationEditor;

namespace WadTool.Tests.Infrastructure;

/// <summary>
/// Writes down what the animation editor shows, as far as it changed, after each action of a test: the lists, the timeline, the fields, the pose, the popups, and the messages among its parts with what the editor
/// showed when they came.
/// </summary>
internal sealed class AnimationEditorTrace : IDisposable
{
    private readonly AnimationEditorWindowViewModel _editor;
    private readonly AnimationEditorWindow _view;
    private readonly AnimationTrackBar _timeline;
    private readonly StringBuilder _text = new();
    private readonly Dictionary<string, string> _shown = new(StringComparer.Ordinal);
    private string _lastAnimations = string.Empty;

    /// <summary>Starts to listen to an editor.</summary>
    /// <param name="editor">The view model.</param>
    /// <param name="view">The view.</param>
    public AnimationEditorTrace(AnimationEditorWindowViewModel editor, AnimationEditorWindow view)
    {
        _editor = editor;
        _view = view;
        _timeline = InputWindow.Find<AnimationTrackBar>(view).First();
        Panel = (PanelRenderingAnimationEditor)Field(view, "_panel")!;

        IMessenger messenger = editor.Editor.Messenger;

        messenger.Register<AnimationEditorTrace, AnimationChangedMessage>(this, static (trace, message) => trace.Heard($"AnimationChanged {message.Animation.Index} focus {message.Focus}"));
        messenger.Register<AnimationEditorTrace, AnimationListChangedMessage>(this, static (trace, message) =>
            trace.Heard($"AnimationListChanged {message.Current?.Index} selected {string.Join(" ", message.Selected.Select(static node => node.Index))}"));
        messenger.Register<AnimationEditorTrace, CurrentAnimationChangedMessage>(this, static (trace, message) => trace.Heard($"CurrentAnimationChanged {message.Previous?.Index} to {message.Current.Index}"));
        messenger.Register<AnimationEditorTrace, AnimCommandsPreviewedMessage>(this, static (trace, _) => trace.Heard("AnimCommandsPreviewed"));
        messenger.Register<AnimationEditorTrace, UndoStackChangedMessage>(this, static (trace, message) => trace.Heard($"UndoStackChanged {message.UndoPossible} {message.RedoPossible}"));
        messenger.Register<AnimationEditorTrace, PlaybackToggledMessage>(this, static (trace, message) => trace.Heard($"PlaybackToggled {message.Playing} {message.Chained}"));
    }

    /// <summary>Opens the window of the editor, runs a test and compares what the trace has with the golden of the test.</summary>
    /// <param name="body">The test, with the view model, the timeline and the trace.</param>
    /// <param name="gameVersion">The engine of the wad.</param>
    /// <param name="caseName">The name of the golden.</param>
    public static void Run(Action<AnimationEditorWindowViewModel, AnimationTrackBar, AnimationEditorTrace> body, TRVersion.Game gameVersion, string caseName)
        => AnimationEditorInWindow.Run((editor, view, _) =>
        {
            using var trace = new AnimationEditorTrace(editor, view);

            trace.Do("open", static () => { });
            body(editor, trace._timeline, trace);

            // A playback that goes on would tick while the next lines are written.
            Assert.IsFalse(editor.Playback.IsPlaying);
            Golden.Verify(Path.Combine(Golden.RepositoryRoot, "Tests", "WadTool.Tests", "Features", "Dialogs", "AnimationEditor", "Goldens"), caseName, trace._text.ToString());
        }, gameVersion);

    /// <summary>Gets the 3D view.</summary>
    public PanelRenderingAnimationEditor Panel { get; }

    /// <summary>Runs an action and writes down all that the editor shows then.</summary>
    /// <param name="name">What the action does.</param>
    /// <param name="action">The action.</param>
    public void Do(string name, Action action)
    {
        Run(name, action);
        WriteChange("list", string.Join(", ", _editor.AnimationList.Animations.Select(static item => item.Label)) +
            $" | shown {_editor.AnimationList.SelectedAnim?.Node.Index} current {_editor.Editor.CurrentAnim?.Index} selected {string.Join(" ", _editor.AnimationList.Selection.Shown.Select(static node => node.Index))} | filter '{_editor.AnimationList.FilterText}'");
        WriteChange("title", $"'{_editor.Title}' | save {_editor.SaveCommand.CanExecute(null)} undo {_editor.UndoCommand.CanExecute(null)} redo {_editor.RedoCommand.CanExecute(null)}");
        WriteChange("timeline", DescribeTimeline());
        WriteChange("parameters", $"'{_editor.Parameters.AnimName}' state '{_editor.Parameters.StateIdText}' '{_editor.Parameters.StateIdToolTip}' rate {N(_editor.Parameters.FrameRate)} end {N(_editor.Parameters.EndFrame)} next {N(_editor.Parameters.NextAnimation)}:{N(_editor.Parameters.NextFrame)}" +
            $" velocity {N(_editor.Parameters.StartVertVel)} {N(_editor.Parameters.EndVertVel)} {N(_editor.Parameters.StartHorVel)} {N(_editor.Parameters.EndHorVel)} blend {N(_editor.Parameters.BlendFrameCount)} preset {_editor.Parameters.BlendPresetIndex}" +
            $" root {B(_editor.Parameters.RootPosX, _editor.Parameters.RootPosY, _editor.Parameters.RootPosZ, _editor.Parameters.RootRotX, _editor.Parameters.RootRotY, _editor.Parameters.RootRotZ)}");
        WriteChange("key frame", $"'{_editor.KeyFrame.TransformHeader}' bone {_editor.Skeleton.SelectedBoneItem?.Name} mesh {(Panel.SelectedMesh is null ? -1 : Panel.Model.Meshes.IndexOf(Panel.SelectedMesh))} mode {_editor.KeyFrame.TransformModeIndex}" +
            $" rotation {N(_editor.KeyFrame.RotationX)} {N(_editor.KeyFrame.RotationY)} {N(_editor.KeyFrame.RotationZ)} position {N(_editor.KeyFrame.TranslationX)} {N(_editor.KeyFrame.TranslationY)} {N(_editor.KeyFrame.TranslationZ)}" +
            $" box {N(_editor.KeyFrame.BBoxMinX)} {N(_editor.KeyFrame.BBoxMinY)} {N(_editor.KeyFrame.BBoxMinZ)} {N(_editor.KeyFrame.BBoxMaxX)} {N(_editor.KeyFrame.BBoxMaxY)} {N(_editor.KeyFrame.BBoxMaxZ)}");
        WriteChange("panels", DescribeFields());
        WriteChange("view", DescribeView());

        string animations = _editor.Editor.Describe();

        if (animations == _lastAnimations)
            return;

        foreach (string line in animations.Split('\n').Except(_lastAnimations.Split('\n')))
            Write("data " + line.Trim());

        _lastAnimations = animations;
    }

    /// <summary>Advances the playback without its clock and writes a line for each game frame.</summary>
    /// <param name="count">The number of game frames.</param>
    public void Play(int count)
    {
        for (int i = 1; i <= count; i++)
        {
            Run("game frame " + i, () => AnimationPlaybackSteps.Advance(_editor));
            Write($"animation {_editor.Editor.CurrentAnim?.Index} shown {_editor.AnimationList.SelectedAnim?.Node.Index} timeline {_timeline.Value} of {_timeline.Maximum} | {_editor.Timeline.StatusText} | view {DescribeView()}");
        }
    }

    /// <inheritdoc/>
    public void Dispose()
        => _editor.Editor.Messenger.UnregisterAll(this);

    private void Run(string name, Action action)
    {
        Popup?.Hide();
        SetField(_timeline, "_highlightCounter", 0.0f);
        _ = _text.Append("== ").AppendLine(name);
        action();

        if (PopupText is { } popup)
            Write("popup " + popup.Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", " / ", StringComparison.Ordinal));
    }

    private void Heard(string message)
        => Write($"> {message} | shown {_editor.AnimationList.SelectedAnim?.Node.Index} current {_editor.Editor.CurrentAnim?.Index} of {_editor.Editor.Animations.Count} name '{_editor.Parameters.AnimName}' end {N(_editor.Parameters.EndFrame)}" +
            $" timeline {_timeline.Value} box {N(_editor.KeyFrame.BBoxMinX)} undo {_editor.UndoCommand.CanExecute(null)} save {_editor.SaveCommand.CanExecute(null)} playing {_editor.Playback.IsPlaying}");

    private string DescribeTimeline()
    {
        string highlight = (float)Field(_timeline, "_highlightCounter")! > 0.0f ? $" highlight {Field(_timeline, "_highlightStart")}-{Field(_timeline, "_highlightEnd")}" : string.Empty;

        return $"{_timeline.Value} of {_timeline.Minimum}-{_timeline.Maximum} animation {_timeline.Animation?.Index} selection {_timeline.Selection.X}-{_timeline.Selection.Y}" +
            $" editor {_editor.Editor.CurrentFrameIndex} selection {_editor.Editor.Selection.X}-{_editor.Editor.Selection.Y}{highlight} | {_editor.Timeline.StatusText}";
    }

    private string DescribeView()
    {
        Matrix4x4 first = Panel.Model.AnimationTransforms[0];
        Matrix4x4 last = Panel.Model.AnimationTransforms[^1];

        return $"grid {N(Panel.GridPosition)} picking {!Panel.DisablePicking} pose {N(first.Translation)} {N(last.Translation)} {N(first.M11)} {N(last.M23)}";
    }

    // What the panels show, so a binding to a member that is not there leaves its field empty.
    private string DescribeFields()
        => string.Join(" | ", InputWindow.Find<UserControl>(_view).Where(static panel => panel.GetType().Namespace == typeof(TimelinePanel).Namespace).OrderBy(static panel => panel.GetType().Name, StringComparer.Ordinal)
            .Select(static panel => panel.GetType().Name + " " + string.Join(" ", InputWindow.Find<Control>(panel).Select(DescribeField).OfType<string>())));

    private static string? DescribeField(Control field)
        => field switch
        {
            NumericUpDown number => N(number.Value),
            AutoCompleteBox state => $"'{state.Text}' '{state.ToolTip}'",
            TextBox { Name: "animationNameBox" } name => $"'{name.Text}'",
            ToggleButton { IsVisible: true, IsEnabled: var enabled, IsChecked: var pressed } => (pressed == true ? "on" : "off") + (enabled ? string.Empty : "!"),
            ComboBox list => "#" + list.SelectedIndex,
            ListBox list => $"{list.Items.Count} rows, selected {string.Join(" ", list.Items.Cast<object>().Select((row, index) => list.SelectedItems.Contains(row) ? index : -1).Where(static index => index >= 0))}",
            DataGrid grid => $"{grid.Items.Count} rows, selected {grid.SelectedIndex}",
            _ => null
        };

    private void Write(string line)
        => _ = _text.Append("  ").AppendLine(line.TrimEnd());

    // An action shows what it changed, not the rest again.
    private void WriteChange(string part, string text)
    {
        if (_shown.TryGetValue(part, out string? before) && before == text)
            return;

        _shown[part] = text;
        Write(part + " " + text);
    }

    private PopUpInfo? Popup => Field(Field(_editor, "_context")!, "_popup") as PopUpInfo;

    // The popup is a window of its own, with the title over the message. It opens after the action.
    private string? PopupText
    {
        get
        {
            if (Popup is not { } popup)
                return null;

            (Field(popup, "_showing") as DispatcherOperation)?.Wait();

            return Field(popup, "_window") is Window { IsVisible: true } window
                ? string.Join(": ", LogicalTree.Descendants(window).OfType<TextBlock>().Select(static block => block.Text))
                : null;
        }
    }

    private static string B(params bool[] values)
        => string.Concat(values.Select(static value => value ? '1' : '0'));

    private static string N(Vector3 value)
        => $"({N(value.X)} {N(value.Y)} {N(value.Z)})";

    // Two digits, without a sign for a zero.
    private static string N(double value)
        => (Math.Round(value, 2) + 0.0).ToString("0.##", CultureInfo.InvariantCulture);

    private static object? Field(object owner, string name)
        => FindField(owner, name).GetValue(owner);

    private static void SetField(object owner, string name, object value)
        => FindField(owner, name).SetValue(owner, value);

    private static FieldInfo FindField(object owner, string name)
        => owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new InvalidOperationException("The field has another name: " + name);
}
