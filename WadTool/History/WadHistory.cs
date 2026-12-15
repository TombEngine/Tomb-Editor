#nullable enable

using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Wad;
using TombLib.WPF.Services.Abstract;

namespace WadTool.History;

/// <summary>
/// The undo history of the destination wad: the steps of the commands that change the wad, the saved point that the unsaved mark follows, and the end of the history when the
/// wad is replaced.
/// </summary>
/// <remarks>
/// <para>
/// A command that changes the wad takes the state of what it will touch with <see cref="Begin"/> and records one step with <see cref="WadChange.Commit"/> when something changed. The
/// command host opens a group for every run, so all the steps of one run are one step of the history with the title of the command.
/// </para>
/// <para>
/// The history and the unsaved mark of the tool object follow each other: a change that the history records makes it dirty, an undo back to the saved point makes it clean, the
/// save and the load of a wad mark the saved point, and a change that the history cannot take back (an editor that commits into the wad) ends the history with a barrier, which
/// also keeps the mark set.
/// </para>
/// <para>
/// The undo of the editors themselves (the animation editor and the mesh editor) is not part of this history: it is a stack of their own, which lives inside the dialog.
/// </para>
/// </remarks>
public sealed class WadHistory : IDisposable
{
    private readonly WadToolClass _tool;
    private readonly ILocalizationService _text;
    private int _recording;
    private int _suppressed;

    /// <summary>Initializes a new instance of the <see cref="WadHistory"/> class and starts following the tool object.</summary>
    /// <param name="tool">The tool object whose destination wad the history belongs to.</param>
    /// <param name="tracker">The tracker that holds the history and the groups of the runs.</param>
    /// <param name="options">The limits of the history.</param>
    /// <param name="text">The texts of the steps, the barriers and the refusals.</param>
    public WadHistory(WadToolClass tool, UndoTracker tracker, WadHistoryOptions options, ILocalizationService text)
    {
        _tool = tool;
        _text = text;

        var limits = UndoHistoryOptions.Default with { MaxDepth = options.MaxDepth, MaxEstimatedBytes = options.MaxEstimatedBytes };

        History = tracker.CreateHistory("destination wad", limits);
        tracker.ActiveHistory = History;
        History.MarkSaved();
        History.Changed += HandleHistoryChanged;
        _tool.EditorEventRaised += HandleEditorEvent;
    }

    /// <summary>Gets the history, which the undo and redo commands act on.</summary>
    public UndoHistory History { get; }

    /// <summary>Undoes the newest step. A refusal marks the wad unsaved: the change of the step stays in the wad, so the saved point can no longer be reached by undoing.</summary>
    /// <param name="history">The history that the command acts on, which is the one of the wad.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>What the history did.</returns>
    public async ValueTask<UndoResult> UndoAsync(UndoHistory history, CancellationToken cancellationToken)
        => MarkWhenRefused(await history.UndoAsync(cancellationToken));

    /// <summary>Does the newest undone step again. A refusal marks the wad unsaved, as <see cref="UndoAsync"/> does.</summary>
    /// <param name="history">The history that the command acts on, which is the one of the wad.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>What the history did.</returns>
    public async ValueTask<UndoResult> RedoAsync(UndoHistory history, CancellationToken cancellationToken)
        => MarkWhenRefused(await history.RedoAsync(cancellationToken));

    /// <summary>Takes the state of what a change is about to touch.</summary>
    /// <param name="step">The key of the text of the step in the localization file of the commands, when the change is not part of a run that names it.</param>
    /// <param name="meshes">The meshes that the change changes in place (a conversion); the objects that are added, removed or replaced need no mention.</param>
    /// <param name="parts">What the change touches of those meshes; the polygons are copied only when it includes them.</param>
    /// <returns>The change; <see cref="WadChange.Commit"/> records it when something differs, and disposing it without that records nothing.</returns>
    public WadChange Begin(string step, IEnumerable<WadMesh>? meshes = null, WadMeshParts parts = WadMeshParts.Lighting | WadMeshParts.Polygons)
        => new(this, _tool.DestinationWad, Text(step), meshes, parts);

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

    /// <summary>
    /// Runs a change that asks the user first: the state is taken when the operation calls the action that it gets, which it does once the user has answered and before it changes the wad, so
    /// a canceled dialog records nothing and a change that never began has no step.
    /// </summary>
    /// <typeparam name="T">The result of the change.</typeparam>
    /// <param name="step">The key of the text of the step.</param>
    /// <param name="operation">The change; it calls the action it gets before the first change of the wad.</param>
    /// <returns>What the change returned.</returns>
    public T RunRecordedAfterAsking<T>(string step, Func<Action, T> operation)
    {
        WadChange? change = null;

        try
        {
            return Finish(null, () => operation(() => change ??= Begin(step)), () => change);
        }
        finally
        {
            change?.Dispose();
        }
    }

    /// <summary>Runs an operation that may change the wad in a way that the history does not record (an editor), and ends the history when it did.</summary>
    /// <param name="barrier">The key of the text of the barrier in the localization file of the commands: what the operation is.</param>
    /// <param name="operation">The operation.</param>
    public void RunUnrecorded(string barrier, Action operation)
    {
        bool changed = false;

        void Watch(IEditorEvent editorEvent)
        {
            if (editorEvent is WadToolClass.DestinationWadChangedEvent or WadToolClass.UnsavedChangesEvent { UnsavedChanges: true })
                changed = true;
        }

        _tool.EditorEventRaised += Watch;

        try
        {
            operation();
        }
        finally
        {
            _tool.EditorEventRaised -= Watch;

            if (changed)
                History.RecordBarrier(Text(barrier));
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        History.Changed -= HandleHistoryChanged;
        _tool.EditorEventRaised -= HandleEditorEvent;
    }

    // The history keeps its saved point when it drops a refused step, and the change of that step is still in the wad: an undo of an older step could go back to the saved point and clear
    // the mark over it. The same holds for a commit that failed, so both end here.
    internal void MarkUnsaved()
        => History.MarkUnsaved();

    internal string Text(string key, params object[] arguments)
        => arguments.Length == 0 ? _text["~WadToolCommands." + key] : _text.Format("~WadToolCommands." + key, arguments);

    /// <summary>Gets a value indicating whether a change is being recorded: a command is between the state it took and its commit. The agent bridge does not read it: its gate reads <see cref="Agent.WadToolRunActivity"/>, because the questions of a command are asked outside the record.</summary>
    public bool IsRecording => _recording > 0;

    // A second change that begins while one records would be compared against the whole wad and recorded twice, and one undo would run the two in the wrong order. It is a bug of the
    // caller, so it fails at once and changes nothing (DECISIONS-SUITE G.24).
    internal void BeginRecording()
    {
        if (_recording > 0)
            throw new InvalidOperationException("A change of the destination wad is already being recorded.");

        _recording++;
    }

    internal void EndRecording()
        => _recording--;

    internal void Record(WadChangeEntry entry)
        => History.Record(entry);

    // The step has put the objects back; the trees and the previews learn of it as of every change, and the selected object follows.
    internal void AfterApply()
    {
        _suppressed++;

        try
        {
            if (_tool.MainSelection is { WadArea: WadArea.Destination } selection && _tool.DestinationWad?.TryGet(selection.Id) is null)
                _tool.MainSelection = null;

            _tool.WadChanged(WadArea.Destination);
        }
        finally
        {
            _suppressed--;
        }
    }

    // Commits what changed when the operation ends, and also when it throws: the original exception is the one that the caller sees, whatever the record does.
    private static T Finish<T>(WadChange? change, Func<T> operation, Func<WadChange?>? lateChange = null)
    {
        T result;

        try
        {
            result = operation();
        }
        catch
        {
            (change ?? lateChange?.Invoke())?.CommitAfterFailure();

            throw;
        }

        (change ?? lateChange?.Invoke())?.Commit();

        return result;
    }

    private UndoResult MarkWhenRefused(UndoResult result)
    {
        if (result.Outcome is UndoOutcome.Refused)
            MarkUnsaved();

        return result;
    }

    private void HandleEditorEvent(IEditorEvent editorEvent)
    {
        switch (editorEvent)
        {
            case WadToolClass.DestinationWadReplacedEvent:
                // Another wad has no use for the steps of this one. A new or loaded wad is at its saved point; the load marks it after this.
                History.Clear();
                History.MarkSaved();
                break;

            case WadToolClass.UnsavedChangesEvent { UnsavedChanges: false } when _suppressed == 0:
                History.MarkSaved();
                break;

            case WadToolClass.UnsavedChangesEvent { UnsavedChanges: true } when _suppressed == 0 && _recording == 0:
                // Something changed the wad that no step records (the notes, the game version, the animated textures): the mark stays set whatever the history does, so an undo back
                // to the saved point cannot clear it over those changes.
                History.MarkUnsaved();
                break;
        }
    }

    private void HandleHistoryChanged(object? sender, EventArgs e)
    {
        if (_tool.HasUnsavedChanges == History.IsDirty || _tool.DestinationWad is null)
            return;

        _suppressed++;

        try
        {
            _tool.ToggleUnsavedChanges(History.IsDirty);
        }
        finally
        {
            _suppressed--;
        }
    }
}
