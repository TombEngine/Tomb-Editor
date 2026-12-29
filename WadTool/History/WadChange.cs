#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.Wad;

namespace WadTool.History;

/// <summary>The parts of a mesh that a change touches in place, which the change captures before it runs.</summary>
[Flags]
public enum WadMeshParts
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>The lighting type.</summary>
    Lighting = 1,

    /// <summary>The polygons, with their textures and mapping; capturing them copies the list.</summary>
    Polygons = 2
}

/// <summary>The state of what a change touches, taken before the change; it records the step when the change is done.</summary>
public sealed class WadChange : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly WadHistory _history;
    private readonly Wad2? _wad;
    private readonly string _description;
    private readonly Dictionary<IWadObjectId, IWadObject> _before;
    private readonly List<MeshState> _meshesBefore;
    private readonly IReadOnlyList<AnimatedTextureSet> _animatedSetsBefore;
    private readonly ExtensionParts _extensionPartsBefore;
    private bool _finished;

    internal WadChange(WadHistory history, Wad2? wad, string description, IEnumerable<WadMesh>? meshes, WadMeshParts parts, IReadOnlyList<AnimatedTextureSet>? animatedSetsBefore = null)
    {
        _history = history;
        _wad = wad;
        _description = description;
        _before = wad is null ? [] : Snapshot(wad);
        _meshesBefore = [.. (meshes ?? []).Distinct().Select(mesh => MeshState.Take(mesh, parts))];
        _animatedSetsBefore = animatedSetsBefore ?? (wad is null ? [] : CopySets(wad));
        _extensionPartsBefore = wad?.ExtensionParts ?? ExtensionParts.None;

        _history.BeginRecording();
    }

    /// <summary>Records the step when the wad differs from what it was at <see cref="WadHistory.Begin"/>.</summary>
    /// <param name="announce">Tells the program of the change, before the step is recorded, or <see langword="null"/> when the caller has done it. It is called when there is a step.</param>
    /// <param name="owner">What the change is a part of (<see cref="WadHistory.RunWhole"/>), or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when a step was recorded; <see langword="false"/> when nothing changed.</returns>
    public bool Commit(Action? announce = null, object? owner = null, string? author = null)
    {
        if (_finished)
            return false;

        _finished = true;

        try
        {
            var entry = CreateEntry();

            if (entry is null)
                return false;

            announce?.Invoke();
            _history.Record(entry, owner, author);

            return true;
        }
        catch
        {
            // The wad holds a change that no step holds: no undo may go back to a saved point over it.
            _history.MarkUnsaved();

            throw;
        }
        finally
        {
            _history.EndRecording();
        }
    }

    /// <summary>
    /// Records the step of a change that failed halfway: what changed stays in the wad, so the user must be able to take it back. A failure of the record itself is logged and does not hide
    /// the failure of the change, which the caller rethrows.
    /// </summary>
    public void CommitAfterFailure()
    {
        try
        {
            Commit();
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "The undo step of '{0}' could not be recorded after the command failed.", _description);
        }
    }

    /// <summary>Puts back what the change did until now, and records no step. Nobody was told of the change, so nobody is told of this.</summary>
    public void TakeBack()
    {
        if (_finished)
            return;

        _finished = true;

        try
        {
            CreateEntry()?.PutBack(undo: true);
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

    // The step that the wad now differs by, or null when nothing differs. The commit records it; a test reads its size.
    internal WadChangeEntry? CreateEntry()
    {
        if (_wad is null)
            return null;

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
            bool polygonsMatch = before.PolygonsMatch(before.Mesh);

            if (polygonsMatch && before.Lighting == before.Mesh.LightingType)
                continue;

            meshes.Add((before, MeshState.TakeAfter(before, polygonsMatch)));
        }

        var animatedSets = AnimatedTextureSet.AreSame(_animatedSetsBefore, _wad.AnimatedTextureSets) ? null : new AnimatedSetsChange(_animatedSetsBefore, CopySets(_wad));

        var extensionParts = _wad.ExtensionParts == _extensionPartsBefore ? null : new ExtensionPartsChange(_extensionPartsBefore, _wad.ExtensionParts);

        if (objects.Count == 0 && meshes.Count == 0 && animatedSets is null && extensionParts is null)
            return null;

        long bytes = WadChangeSize.Estimate(_wad, objects, meshes, animatedSets, extensionParts);

        // The conversions changed the meshes in place, and what caches a model by the version of its object has to rebuild it.
        WadChangeEntry.TouchOwners(_wad, meshes.Select(static pair => pair.Item1.Mesh));

        return new WadChangeEntry(_history, _description, _wad, objects, meshes, animatedSets, extensionParts, bytes);
    }

    // The sets are few and small, and the window changes them in place, so a step keeps copies; the images of their frames are shared.
    private static IReadOnlyList<AnimatedTextureSet> CopySets(Wad2 wad)
        => wad.AnimatedTextureSets.ConvertAll(static set => set.Clone());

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
