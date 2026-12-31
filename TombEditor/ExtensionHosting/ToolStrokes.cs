#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Threading;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Runs the strokes of the tools that extensions have added. The members are called on the UI thread, and the tools work on others.
/// </summary>
/// <remarks>
/// The strokes run one after the other, because each one is an undo step and the next one may build on what it did. A cancelled stroke is not waited for: its changes are taken back at once, and what its
/// tool still wants to change is refused.
/// </remarks>
internal sealed class ToolStrokes : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    // The strokes that are not over, the oldest first. Only the oldest one works; the others wait for it.
    private readonly List<RunningStroke> _strokes = [];

    private readonly ICurrent<EditorUndoManager> _history;
    private readonly ExtensionRuns _runs;
    private readonly IUserActivity _user;
    private readonly IExtensionMessages _messages;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;
    private readonly ILocalizationService _text;

    private RunningStroke? _held;
    private Task _lastWork = Task.CompletedTask;

    /// <summary>Initializes a new instance of the <see cref="ToolStrokes"/> class.</summary>
    /// <param name="history">The undo history of the open level.</param>
    /// <param name="runs">Marks the work of a stroke, so the edits know which one they belong to.</param>
    /// <param name="user">Tells what the user is in the middle of.</param>
    /// <param name="messages">Shows the user what a tool failed with.</param>
    /// <param name="messenger">Tells when another level was opened.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to end a stroke on the thread of its tool.</param>
    /// <param name="text">The texts of the program, or <see langword="null"/> for the ones of the current language.</param>
    public ToolStrokes(
        ICurrent<EditorUndoManager> history,
        ExtensionRuns runs,
        IUserActivity user,
        IExtensionMessages messages,
        IMessenger messenger,
        IUiDispatcher? dispatcher = null,
        ILocalizationService? text = null)
    {
        _history = history;
        _runs = runs;
        _user = user;
        _messages = messages;
        _messenger = messenger;
        _dispatcher = dispatcher;
        _text = text ?? new LocalizationService();

        // What the strokes changed went away with the history of the level before.
        messenger.Register<ToolStrokes, LevelOpenedMessage>(this, static (strokes, _) => strokes.CancelAll());
    }

    /// <summary>Gets a value indicating whether the user holds the button of a tool of an extension.</summary>
    public bool IsHeld => _held is not null;

    /// <summary>Gets a value indicating whether a stroke is not over.</summary>
    public bool IsWorking => _strokes.Count > 0;

    /// <summary>Begins a stroke. Its work starts at once, or when the one of the stroke before has ended.</summary>
    /// <param name="tool">The tool.</param>
    /// <param name="shape">The shape of the tool, which the stroke keeps.</param>
    /// <param name="press">What was pressed.</param>
    /// <returns>The stroke, which takes the moves until it is released.</returns>
    public RunningStroke Begin(ExtensionTool tool, ToolShape? shape, ToolPoint press)
    {
        var stroke = new RunningStroke(tool, shape, press, _history.Value);

        _held = stroke;
        _strokes.Add(stroke);

        // The user can press while a command of an extension waits, and the stroke is no part of that command.
        _runs.CallOutside(() => _lastWork = RunAsync(stroke, _lastWork));

        return stroke;
    }

    /// <summary>The button was released: no more points come, and the tool ends its work.</summary>
    /// <param name="stroke">The stroke.</param>
    public void Release(RunningStroke stroke)
    {
        stroke.EndPoints();
        LetGo(stroke);
    }

    /// <summary>Cancels a stroke and takes back what it changed. A stroke that is over stays as it is.</summary>
    /// <param name="stroke">The stroke.</param>
    public void Cancel(RunningStroke stroke)
    {
        LetGo(stroke);

        if (stroke.IsEnded)
            return;

        LegacyUndoBridge bridge = stroke.History.Bridge;

        stroke.Cancel();
        _strokes.Remove(stroke);
        bridge.TakeBack(stroke.Step);
    }

    /// <summary>Cancels the strokes that are not over.</summary>
    /// <returns><see langword="false"/> when there was none and the user holds no tool of an extension.</returns>
    public bool CancelAll()
    {
        bool isAny = IsHeld || IsWorking;

        foreach (RunningStroke stroke in _strokes.ToArray())
            Cancel(stroke);

        return isAny;
    }

    /// <summary>Stops listening; the service ends with the program.</summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    private void LetGo(RunningStroke stroke)
    {
        if (_held == stroke)
            _held = null;
    }

    private async Task RunAsync(RunningStroke stroke, Task before)
    {
        Exception? failure = null;

        try
        {
            await before.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await Task.Run(() => WorkAsync(stroke), stroke.CancellationToken).WaitAsync(stroke.CancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        try
        {
            _dispatcher.RunOnUiThread(() => Finish(stroke, failure));
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "The end of a stroke of the tool '{0}' failed.", stroke.Tool.Tool.Title);
        }
    }

    // The mark lasts as long as the work, which can go on after the stroke was cancelled.
    private async Task WorkAsync(RunningStroke stroke)
    {
        using ExtensionRun run = _runs.BeginCommand(stroke.Tool.Tool.Title, owner: stroke);

        await stroke.Tool.Tool.WorkAsync(stroke);
    }

    private void Finish(RunningStroke stroke, Exception? failure)
    {
        if (stroke.IsEnded)
            return;

        LegacyUndoBridge bridge = stroke.History.Bridge;

        stroke.End();
        _strokes.Remove(stroke);

        if (failure is null)
        {
            bridge.Release(stroke.Step);
            return;
        }

        // A window over the main one, such as the one of a build, may read the level right now, and a drag may hold on to an object that the stroke made.
        bool canTakeBack = !_user.IsWindowOpen && (IsHeld || !_user.IsDraggingWithLeftButton) && !bridge.IsRunOpen && !bridge.IsPlaying;
        bool isTakenBack = canTakeBack && bridge.TakeBack(stroke.Step);

        bridge.Release(stroke.Step);

        if (failure is OperationCanceledException)
            return;

        s_logger.Error(failure, "The tool '{0}' of the extension '{1}' failed.", stroke.Tool.Tool.Title, stroke.Tool.Extension);

        string key = isTakenBack || !stroke.Step.HasChanges ? "Failed" : "FailedAndKept";

        _messages.Show($"{stroke.Tool.Extension}: {_text.Format("~TombEditor.ExtensionTools." + key, stroke.Tool.Tool.Title, failure.Message)}", MessageKind.Error);
    }
}
