#nullable enable

using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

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
    private int _recording;
    private int _suppressed;

    /// <summary>Initializes a new instance of the <see cref="WadHistory"/> class and starts following the tool object.</summary>
    /// <param name="tool">The tool object whose destination wad the history belongs to.</param>
    /// <param name="tracker">The tracker that holds the history and the groups of the runs.</param>
    /// <param name="options">The limits of the history.</param>
    public WadHistory(WadToolClass tool, UndoTracker tracker, WadHistoryOptions options)
    {
        _tool = tool;

        History = tracker.CreateHistory("destination wad", UndoHistoryOptions.Default with { MaxDepth = options.MaxDepth, MaxEstimatedBytes = options.MaxEstimatedBytes });
        tracker.ActiveHistory = History;
        History.MarkSaved();
        History.Changed += HandleHistoryChanged;
        _tool.EditorEventRaised += HandleEditorEvent;
    }

    /// <summary>Gets the history, which the undo and redo commands act on.</summary>
    public UndoHistory History { get; }

    /// <summary>Takes the state of what a change is about to touch.</summary>
    /// <param name="description">The text of the step, when the change is not part of a run that names it.</param>
    /// <param name="meshes">The meshes that the change changes in place (a conversion); the objects that are added, removed or replaced need no mention.</param>
    /// <returns>The change; <see cref="WadChange.Commit"/> records it when something differs, and disposing it without that records nothing.</returns>
    public WadChange Begin(string description, IEnumerable<WadMesh>? meshes = null)
        => new(this, _tool.DestinationWad, description, meshes);

    /// <summary>Ends the history at a change that cannot be taken back, such as the commit of an editor into the wad.</summary>
    /// <param name="description">What happened.</param>
    public void RecordBarrier(string description)
        => History.RecordBarrier(description);

    /// <summary>Runs an operation that may change the wad in a way that the history does not record (an editor), and ends the history when it did.</summary>
    /// <param name="description">What the operation is, for the barrier.</param>
    /// <param name="operation">The operation.</param>
    public void RunUnrecorded(string description, Action operation)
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
                RecordBarrier(description);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        History.Changed -= HandleHistoryChanged;
        _tool.EditorEventRaised -= HandleEditorEvent;
    }

    internal void BeginRecording()
        => _recording++;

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

            case WadToolClass.UnsavedChangesEvent { UnsavedChanges: true } when _suppressed == 0 && _recording == 0 && !History.IsDirty:
                // Something changed the wad that no step records (the notes, the game version): the mark stays set, and there is no saved point to undo back to.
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

/// <summary>The state of what a change touches, taken before the change; it records the step when the change is done.</summary>
public sealed class WadChange : IDisposable
{
    private readonly WadHistory _history;
    private readonly Wad2? _wad;
    private readonly string _description;
    private readonly Dictionary<IWadObjectId, IWadObject> _before;
    private readonly List<MeshState> _meshesBefore;
    private bool _finished;

    internal WadChange(WadHistory history, Wad2? wad, string description, IEnumerable<WadMesh>? meshes)
    {
        _history = history;
        _wad = wad;
        _description = description;
        _before = wad is null ? [] : Snapshot(wad);
        _meshesBefore = [.. (meshes ?? []).Distinct().Select(MeshState.Take)];

        _history.BeginRecording();
    }

    /// <summary>Records the step when the wad differs from what it was at <see cref="WadHistory.Begin"/>.</summary>
    /// <returns><see langword="true"/> when a step was recorded; <see langword="false"/> when nothing changed.</returns>
    public bool Commit()
    {
        if (_finished)
            return false;

        _finished = true;

        try
        {
            if (_wad is null)
                return false;

            var after = Snapshot(_wad);
            var objects = new List<ObjectChange>();

            foreach (var id in _before.Keys.Union(after.Keys))
            {
                _before.TryGetValue(id, out var before);
                after.TryGetValue(id, out var current);

                if (!ReferenceEquals(before, current))
                    objects.Add(new ObjectChange(id, before, current));
            }

            var meshes = new List<(MeshState, MeshState)>();

            foreach (var before in _meshesBefore)
            {
                var current = MeshState.Take(before.Mesh);

                if (!before.HoldsTheSameAs(current))
                    meshes.Add((before, current));
            }

            if (objects.Count == 0 && meshes.Count == 0)
                return false;

            _history.Record(new WadChangeEntry(_description, _wad, objects, meshes, _history.AfterApply));

            return true;
        }
        finally
        {
            _history.EndRecording();
        }
    }

    /// <summary>Ends the change without recording a step when <see cref="Commit"/> did not run.</summary>
    public void Dispose()
    {
        if (_finished)
            return;

        _finished = true;
        _history.EndRecording();
    }

    private static Dictionary<IWadObjectId, IWadObject> Snapshot(Wad2 wad)
    {
        // The references of the three slot lists, with no copy of any object: the steps hold only the slots that differ afterwards.
        var snapshot = new Dictionary<IWadObjectId, IWadObject>();

        foreach (var (id, moveable) in wad.Moveables)
            snapshot[id] = moveable;

        foreach (var (id, wadStatic) in wad.Statics)
            snapshot[id] = wadStatic;

        foreach (var (id, sequence) in wad.SpriteSequences)
            snapshot[id] = sequence;

        return snapshot;
    }
}
