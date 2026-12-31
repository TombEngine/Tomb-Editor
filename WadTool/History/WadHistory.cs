#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.Services.Abstract;
using WadTool.Documents;
using WadTool.Sessions;

namespace WadTool.History;

/// <summary>
/// The undo history of an open wad: the steps of the commands that change the wad and the saved point that the unsaved mark follows. It belongs to the session of the wad, so it
/// ends with the session when another wad replaces this one.
/// </summary>
/// <remarks>
/// <para>
/// The history is a service of the wad session (<see cref="Of"/>): it is made when a command of the wad first needs it, becomes the active history of the tracker, which the undo
/// commands follow, and leaves the tracker when its session ends. Every change targets the destination, and the unsaved mark that it follows is the destination's, so only the
/// session of the destination has one.
/// </para>
/// <para>
/// A command that changes the wad takes the state of what it will touch with <see cref="Begin"/> and records one step with <see cref="WadChange.Commit"/> when something changed. The
/// command host opens a group for every run of a command of WadTool, so all the steps of one run are one step of the history with the title of the command.
/// </para>
/// <para>
/// The history and the unsaved mark of the document state of the wad follow each other: a change that the history records makes it dirty, an undo back to the saved point makes it
/// clean, the save and the load of a wad mark the saved point, and a change that the history cannot take back (an editor that commits into the wad) ends the history with a barrier,
/// which also keeps the mark set.
/// </para>
/// <para>
/// The undo of the editors themselves (the animation editor and the mesh editor) is not part of this history: it is a stack of their own, which lives inside the dialog.
/// </para>
/// </remarks>
public sealed class WadHistory : IDisposable
{
    private readonly WadSession _session;
    private readonly WadDocumentState _document;
    private readonly IWadWorkspace _workspace;
    private readonly IMessenger _messenger;
    private readonly UndoTracker _tracker;
    private readonly ILocalizationService _text;
    private int _recording;
    private int _suppressed;
    private int _unsavedMarks;

    /// <summary>
    /// Initializes a new instance of the <see cref="WadHistory"/> class, makes it the active history of the tracker and starts following the unsaved mark of the wad. The history starts
    /// at the unsaved state that the wad has.
    /// </summary>
    /// <param name="session">The session of the wad that the history belongs to.</param>
    /// <param name="document">The document state of the wad, whose unsaved mark the history keeps in step and whose marks tell it of the changes that no step records.</param>
    /// <param name="workspace">The open wads, whose main selection an undo or a redo repairs.</param>
    /// <param name="messenger">The messenger of WadTool, on which the marks of the wad are announced.</param>
    /// <param name="tracker">The tracker that holds the history and the groups of the runs.</param>
    /// <param name="options">The limits of the history.</param>
    /// <param name="text">The texts of the steps, the barriers and the refusals.</param>
    public WadHistory(
        WadSession session,
        WadDocumentState document,
        IWadWorkspace workspace,
        IMessenger messenger,
        UndoTracker tracker,
        WadHistoryOptions options,
        ILocalizationService text)
    {
        _session = session;
        _document = document;
        _workspace = workspace;
        _messenger = messenger;
        _tracker = tracker;
        _text = text;

        var limits = UndoHistoryOptions.Default with { MaxDepth = options.MaxDepth, MaxEstimatedBytes = options.MaxEstimatedBytes };

        History = tracker.CreateHistory(session, limits);

        if (_document.HasUnsavedChanges)
            History.MarkUnsaved();
        else
            History.MarkSaved();

        tracker.ActiveHistory = History;
        History.Changed += HandleHistoryChanged;
        _messenger.Register<WadHistory, UnsavedChangesMarkedMessage>(this, static (history, message) => history.HandleUnsavedMark(message));
    }

    /// <summary>Gets the history of a wad session, which is made at the first call for the session.</summary>
    /// <param name="session">The session of the destination wad.</param>
    /// <returns>The history of the session.</returns>
    /// <exception cref="ObjectDisposedException">The session ended.</exception>
    /// <exception cref="InvalidOperationException">The history is not made yet and the session is not the destination's: the source wad has no history.</exception>
    public static WadHistory Of(WadSession session)
        => session.Services.GetRequiredService<WadHistory>();

    /// <summary>Gets the history, which the undo and redo commands act on.</summary>
    public UndoHistory History { get; }

    /// <summary>Undoes the newest step. A refusal marks the wad unsaved: the change of the step stays in the wad, so the saved point can no longer be reached by undoing.</summary>
    /// <param name="history">The history that the command acts on, which is the one of the wad.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>What the history did.</returns>
    public static async ValueTask<UndoResult> UndoAsync(UndoHistory history, CancellationToken cancellationToken)
        => MarkWhenRefused(history, await history.UndoAsync(cancellationToken));

    /// <summary>Undoes the newest step for the extension that made it, and no other step. A refusal marks the wad unsaved, as <see cref="UndoAsync"/> does.</summary>
    /// <param name="author">The id of the extension.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>What the history did.</returns>
    internal async ValueTask<UndoResult> UndoOwnAsync(string author, CancellationToken cancellationToken = default)
        => MarkWhenRefused(History, await History.UndoIfAuthorAsync(author, cancellationToken));

    /// <summary>Does the newest undone step again. A refusal marks the wad unsaved, as <see cref="UndoAsync"/> does.</summary>
    /// <param name="history">The history that the command acts on, which is the one of the wad.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>What the history did.</returns>
    public static async ValueTask<UndoResult> RedoAsync(UndoHistory history, CancellationToken cancellationToken)
        => MarkWhenRefused(history, await history.RedoAsync(cancellationToken));

    /// <summary>Takes the state of what a change is about to touch.</summary>
    /// <param name="step">The key of the text of the step in the localization file of the commands, when the change is not part of a run that names it.</param>
    /// <param name="meshes">The meshes that the change changes in place (a conversion); the objects that are added, removed or replaced need no mention.</param>
    /// <param name="parts">What the change touches of those meshes; the polygons are copied only when it includes them.</param>
    /// <returns>The change; <see cref="WadChange.Commit"/> records it when something differs, and disposing it without that records nothing.</returns>
    public WadChange Begin(string step, IEnumerable<WadMesh>? meshes = null, WadMeshParts parts = WadMeshParts.Lighting | WadMeshParts.Polygons)
        => new(this, _session.Wad, Text(step), meshes, parts);

    /// <summary>Runs a change and records its step, also when the change fails halfway: what it did stays in the wad, so the user can take it back.</summary>
    /// <typeparam name="T">The result of the change.</typeparam>
    /// <param name="step">The key of the text of the step.</param>
    /// <param name="operation">The change.</param>
    /// <param name="meshes">The meshes that the change changes in place.</param>
    /// <param name="parts">What the change touches of those meshes.</param>
    /// <returns>What the change returned.</returns>
    public T RunRecorded<T>(
        string step,
        Func<T> operation,
        IEnumerable<WadMesh>? meshes = null,
        WadMeshParts parts = WadMeshParts.Lighting | WadMeshParts.Polygons)
    {
        using var change = Begin(step, meshes, parts);

        return Finish(change, operation);
    }

    /// <summary>Runs a change that is made whole or not at all: when it throws, what it did is put back and no step is recorded.</summary>
    /// <param name="description">The text of the step, when the change is not part of a run that names it.</param>
    /// <param name="operation">The change. It tells nobody of what it does.</param>
    /// <param name="announce">Tells the program of the change (<see cref="WadDocumentState.NotifyChanged"/>), when there is one.</param>
    /// <param name="meshes">The meshes that the change can change in place.</param>
    /// <param name="parts">What the change can touch of those meshes.</param>
    /// <param name="owner">
    /// What the change is a part of, such as one run of a command that goes on while the user works, or <see langword="null"/>. The change joins the newest step when that has the same owner and
    /// nothing else came after it: no other step, no undo or redo, and no save.
    /// </param>
    /// <param name="author">The id of the extension that makes the change, or <see langword="null"/> for the user. Changes of two authors do not become one step.</param>
    /// <returns><see langword="true"/> when a step was recorded or joined; <see langword="false"/> when the wad is as it was before.</returns>
    public bool RunWhole(
        string description, Action operation, Action announce, IEnumerable<WadMesh>? meshes = null, WadMeshParts parts = WadMeshParts.None, object? owner = null, string? author = null)
    {
        using var change = new WadChange(this, _session.Wad, description, meshes, parts);

        try
        {
            operation();
        }
        catch
        {
            change.TakeBack();

            throw;
        }

        return change.Commit(announce, owner, author);
    }

    /// <summary>Records the step of an editor that changed the animated texture sets in place. The history is free for other changes while the editor runs.</summary>
    /// <param name="step">The key of the text of the step.</param>
    /// <param name="before">Copies of the sets that the wad had before the editor ran.</param>
    /// <returns><see langword="true"/> when a step was recorded; <see langword="false"/> when the sets are the same.</returns>
    public bool RecordAnimatedTextures(string step, IReadOnlyList<AnimatedTextureSet> before)
    {
        using var change = new WadChange(this, _session.Wad, Text(step), meshes: null, WadMeshParts.None, before);

        return change.Commit();
    }

    /// <summary>
    /// Runs an operation that may change the wad in a way that the history does not record (an editor), and ends the history when it did: when the wad was marked unsaved while it ran,
    /// which every change of the wad does (<see cref="WadDocumentState.NotifyChanged"/>). A step that was recorded while it ran does not end the history.
    /// </summary>
    /// <param name="barrier">The key of the text of the barrier in the localization file of the commands: what the operation is.</param>
    /// <param name="operation">The operation.</param>
    public void RunUnrecorded(string barrier, Action operation)
        => RunUnrecorded(barrier, () =>
        {
            operation();

            return true;
        });

    /// <inheritdoc cref="RunUnrecorded(string, Action)"/>
    /// <typeparam name="T">What the operation returns.</typeparam>
    /// <returns>What the operation returned.</returns>
    public T RunUnrecorded<T>(string barrier, Func<T> operation)
    {
        int marks = _unsavedMarks;

        try
        {
            return operation();
        }
        finally
        {
            if (_unsavedMarks != marks)
                History.RecordBarrier(Text(barrier));
        }
    }

    /// <summary>Stops following the unsaved mark and takes the history out of the tracker, with its steps; the session of the wad ended.</summary>
    public void Dispose()
    {
        History.Changed -= HandleHistoryChanged;
        _messenger.UnregisterAll(this);
        _tracker.RemoveHistory(_session);
    }

    // A commit that failed leaves its change in the wad, as a refused step does (MarkWhenRefused), so the saved point ends here too.
    internal void MarkUnsaved()
        => History.MarkUnsaved();

    internal string Text(string key, params object[] arguments)
        => arguments.Length == 0 ? _text["~WadToolCommands." + key] : _text.Format("~WadToolCommands." + key, arguments);

    /// <summary>Gets a value indicating whether a change is being recorded: a command is between the state it took and its commit.</summary>
    public bool IsRecording => _recording > 0;

    // A second change that begins while one records would be compared against the whole wad and recorded twice, and one undo would run the two in the wrong order. It is a bug of the
    // caller, so it fails at once and changes nothing.
    internal void BeginRecording()
    {
        if (_recording > 0)
            throw new InvalidOperationException("A change of the destination wad is already being recorded.");

        _recording++;
    }

    internal void EndRecording()
        => _recording--;

    // The history lets the newest step take the entry over (WadChangeEntry.TryMerge), but not across an undo, a redo, a barrier or a save.
    internal void Record(WadChangeEntry entry, object? owner = null, string? author = null)
    {
        entry.Owner = owner;
        entry.Author = author;
        History.Record(entry);
    }

    // The step has put the objects back; the trees and the previews learn of it as of every change, and the selected object follows.
    internal void AfterApply()
    {
        _suppressed++;

        try
        {
            if (_workspace.MainSelection is { WadArea: WadArea.Destination } selection && _session.Wad.TryGet(selection.Id) is null)
                _workspace.MainSelection = null;

            _document.NotifyChanged();
        }
        finally
        {
            _suppressed--;
        }

        // A batch that is taken back never put its step on the history, so the history announces nothing that would clear the mark again.
        FollowHistory();
    }

    // Commits what changed when the operation ends, and also when it throws: the original exception is the one that the caller sees, whatever the record does.
    private static T Finish<T>(WadChange change, Func<T> operation)
    {
        T result;

        try
        {
            result = operation();
        }
        catch
        {
            change.CommitAfterFailure();

            throw;
        }

        change.Commit();

        return result;
    }

    // The history keeps its saved point when it drops a refused step, and the change of that step is still in the wad: an undo of an older step could go back to the saved point and clear
    // the mark over it, so the saved point ends.
    private static UndoResult MarkWhenRefused(UndoHistory history, UndoResult result)
    {
        if (result.Outcome is UndoOutcome.Refused)
            history.MarkUnsaved();

        return result;
    }

    private void HandleUnsavedMark(UnsavedChangesMarkedMessage message)
    {
        if (message.Session != _session)
            return;

        // The history gave the mark itself, for a step that it holds.
        if (_suppressed > 0)
            return;

        if (message.HasUnsavedChanges)
            _unsavedMarks++;

        if (!message.HasUnsavedChanges)
        {
            History.MarkSaved();
        }
        else if (_recording == 0)
        {
            // Something changed the wad that no step records (the notes, the game version): the mark stays set whatever the history does, so an undo back
            // to the saved point cannot clear it over those changes.
            History.MarkUnsaved();
        }
    }

    private void HandleHistoryChanged(object? sender, EventArgs e)
        => FollowHistory();

    // Gives the wad the unsaved mark that the history tells.
    private void FollowHistory()
    {
        if (_document.HasUnsavedChanges == History.IsDirty)
            return;

        _suppressed++;

        try
        {
            if (History.IsDirty)
                _document.MarkUnsaved();
            else
                _document.MarkSaved();
        }
        finally
        {
            _suppressed--;
        }
    }
}
