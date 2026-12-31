#nullable enable

using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.History;

/// <summary>An object of the wad that a change replaced, added or removed: the instance before and the instance after, either of which is <see langword="null"/> when the slot was empty.</summary>
/// <param name="Id">The slot.</param>
/// <param name="Before">The object that was in the slot before the change.</param>
/// <param name="After">The object that is in the slot after the change.</param>
internal sealed record ObjectChange(IWadObjectId Id, IWadObject? Before, IWadObject? After);

/// <summary>The animated texture sets of the wad before and after a change that edited them, as copies that nothing else changes.</summary>
/// <param name="Before">The sets before the change.</param>
/// <param name="After">The sets after the change.</param>
internal sealed record AnimatedSetsChange(IReadOnlyList<AnimatedTextureSet> Before, IReadOnlyList<AnimatedTextureSet> After);

/// <summary>What the extensions keep in the file of the wad before and after a change of it. Neither can change.</summary>
/// <param name="Before">What they kept before the change.</param>
/// <param name="After">What they keep after the change.</param>
internal sealed record ExtensionPartsChange(ExtensionParts Before, ExtensionParts After);

/// <summary>The state of a mesh that the conversions change in place: its lighting type and, when the conversion changes them, its polygons.</summary>
/// <param name="Mesh">The mesh; the state is put back into this instance.</param>
/// <param name="Lighting">The lighting type.</param>
/// <param name="Polys">The polygons, with their textures and mapping, or <see langword="null"/> when the change leaves the polygons alone (the state then copies none).</param>
internal sealed record MeshState(WadMesh Mesh, WadMeshLightingType Lighting, WadPolygon[]? Polys)
{
    /// <summary>Reads the state of a mesh now.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="parts">What the change touches; the polygons are copied only when it includes them.</param>
    /// <returns>The state, which owns a copy of the polygons when it holds them.</returns>
    public static MeshState Take(WadMesh mesh, WadMeshParts parts)
        => new(mesh, mesh.LightingType, parts.HasFlag(WadMeshParts.Polygons) ? [.. mesh.Polys] : null);

    /// <summary>Reads the state of the mesh after a change, of the same parts as the state before it, and shares the array of the polygons when they did not change.</summary>
    /// <param name="before">The state before the change.</param>
    /// <param name="polygonsMatch">The answer of <see cref="PolygonsMatch"/> for the mesh now, which the caller has already asked.</param>
    /// <returns>The state after.</returns>
    public static MeshState TakeAfter(MeshState before, bool polygonsMatch)
    {
        var mesh = before.Mesh;

        if (before.Polys is null)
            return new MeshState(mesh, mesh.LightingType, null);

        return new MeshState(mesh, mesh.LightingType, polygonsMatch ? before.Polys : [.. mesh.Polys]);
    }

    /// <summary>Tells whether the polygons of a mesh are the ones of this state; a state without polygons has nothing to differ in.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <returns><see langword="true"/> when the polygons are the same.</returns>
    public bool PolygonsMatch(WadMesh mesh)
        => Polys is null || CollectionsMarshal.AsSpan(mesh.Polys).SequenceEqual(Polys);

    /// <summary>Tells whether a mesh holds this state now.</summary>
    /// <param name="mesh">The mesh, which may be the one of the state or another that stands in for it.</param>
    /// <returns><see langword="true"/> when the lighting and, if the state has them, the polygons are the same.</returns>
    public bool Matches(WadMesh mesh)
        => Lighting == mesh.LightingType && PolygonsMatch(mesh);

    /// <summary>Adds the polygons that another state of the same mesh has, when this one has none.</summary>
    /// <param name="other">The other state. Between the two, no change can have touched the polygons.</param>
    /// <returns>The state with all that is known of it.</returns>
    public MeshState WithPolygonsOf(MeshState other)
        => Polys is null ? this with { Polys = other.Polys } : this;

    /// <summary>Puts the state back into the mesh, keeping the list of polygons that the mesh has.</summary>
    public void Apply()
    {
        Mesh.LightingType = Lighting;

        if (Polys is null)
            return;

        Mesh.Polys.Clear();
        Mesh.Polys.AddRange(Polys);
    }
}

/// <summary>A change of the destination wad that a command made, which the history undoes and redoes as one step.</summary>
/// <remarks>
/// <para>
/// The entry holds only what the change touched: the objects of the slots that changed (the instances themselves, so an undo puts back the object that was there and a redo the one
/// that came, with no copy and no loss of what a copy does not carry), the meshes that a conversion changed in place (their lighting, and their polygons when the conversion changes them),
/// the animated texture sets when the change edited them, and what the extensions keep in the file when one of them changed that.
/// </para>
/// <para>
/// Before an undo or a redo the entry checks that the wad still holds what the step left: every slot holds the instance that the step put there, and every captured mesh and
/// the animated texture sets equal their state.
/// A change that no step and no barrier recorded (an editor that missed its barrier) makes the entry refuse instead of putting back an object over it.
/// </para>
/// </remarks>
internal sealed class WadChangeEntry : IUndoEntry
{
    private readonly WadHistory _history;
    private readonly Wad2 _wad;
    private IReadOnlyList<ObjectChange> _objects;
    private IReadOnlyList<(MeshState Before, MeshState After)> _meshes;
    private AnimatedSetsChange? _animatedSets;
    private ExtensionPartsChange? _extensionParts;

    public WadChangeEntry(
        WadHistory history,
        string description,
        Wad2 wad,
        IReadOnlyList<ObjectChange> objects,
        IReadOnlyList<(MeshState Before, MeshState After)> meshes,
        AnimatedSetsChange? animatedSets,
        ExtensionPartsChange? extensionParts,
        long estimatedBytes)
    {
        _history = history;
        Description = description;
        _wad = wad;
        _objects = objects;
        _meshes = meshes;
        _animatedSets = animatedSets;
        _extensionParts = extensionParts;
        EstimatedBytes = estimatedBytes;
    }

    /// <inheritdoc />
    public string Description { get; }

    /// <inheritdoc />
    public long EstimatedBytes { get; private set; }

    /// <inheritdoc />
    public string? Author { get; set; }

    /// <summary>Gets or sets what the step is a part of, whose next change may still join it (<see cref="WadHistory.RunWhole"/>), or <see langword="null"/>.</summary>
    public object? Owner { get; set; }

    /// <summary>
    /// Takes over the change that was made after the one of the entry, when both are a part of the same thing: the entry then goes from the state before the first to the state after the second.
    /// </summary>
    /// <param name="newer">The change, which began with the state that the entry left.</param>
    /// <returns><see langword="true"/> when the entry stands for both.</returns>
    public bool TryMerge(IUndoEntry newer)
    {
        if (Owner is null || newer is not WadChangeEntry next || next.Owner != Owner)
            return false;

        _objects =
        [
            .. _objects.Select(change => next._objects.FirstOrDefault(other => other.Id.Equals(change.Id)) is { } later ? change with { After = later.After } : change),
            .. next._objects.Where(later => !_objects.Any(change => change.Id.Equals(later.Id)))
        ];
        _meshes =
        [
            .. _meshes.Select(state => Merge(state, next._meshes.FirstOrDefault(other => ReferenceEquals(other.Before.Mesh, state.Before.Mesh)))),
            .. next._meshes.Where(later => !_meshes.Any(state => ReferenceEquals(state.Before.Mesh, later.Before.Mesh)))
        ];

        if (next._animatedSets is { } sets)
            _animatedSets = _animatedSets is { } own ? own with { After = sets.After } : sets;

        if (next._extensionParts is { } parts)
            _extensionParts = _extensionParts is { } own ? own with { After = parts.After } : parts;

        EstimatedBytes = WadChangeSize.Estimate(_wad, _objects, _meshes, _animatedSets, _extensionParts);

        return true;

        // A change of the lighting alone holds no polygons, which then were the same before and after it, so the other change knows them.
        static (MeshState, MeshState) Merge((MeshState Before, MeshState After) first, (MeshState? Before, MeshState? After) second)
            => second is ({ } before, { } after) ? (first.Before.WithPolygonsOf(before), after.WithPolygonsOf(first.After)) : first;
    }

    /// <inheritdoc />
    public ValueTask<UndoReadiness> CheckUndoAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(Check(undo: true));

    /// <inheritdoc />
    public ValueTask<UndoReadiness> CheckRedoAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(Check(undo: false));

    /// <inheritdoc />
    public ValueTask UndoAsync(CancellationToken cancellationToken)
    {
        Apply(undo: true);

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask RedoAsync(CancellationToken cancellationToken)
    {
        Apply(undo: false);

        return ValueTask.CompletedTask;
    }

    // The state that the step left (for an undo) or took away (for a redo) must be there by reference, or the step would put an object over a change that nothing recorded.
    // The refusal is final: the state cannot come back by itself, so the history drops the step.
    private UndoReadiness Check(bool undo)
    {
        foreach (var change in _objects)
        {
            var expected = undo ? change.After : change.Before;

            if (!ReferenceEquals(_wad.TryGet(change.Id), expected))
                return UndoReadiness.Obsolete(_history.Text(undo ? "UndoRefusedSlot" : "RedoRefusedSlot", change.Id.ToString(_wad.GameVersion)));
        }

        foreach (var (before, after) in _meshes)
        {
            if (!(undo ? after : before).Matches(before.Mesh))
                return UndoReadiness.Obsolete(_history.Text(undo ? "UndoRefusedMesh" : "RedoRefusedMesh", before.Mesh.Name ?? string.Empty));
        }

        if (_animatedSets is { } sets && !AnimatedTextureSet.AreSame(undo ? sets.After : sets.Before, _wad.AnimatedTextureSets))
            return UndoReadiness.Obsolete(_history.Text(undo ? "UndoRefusedAnimatedTextures" : "RedoRefusedAnimatedTextures"));

        return UndoReadiness.Ready;
    }

    /// <summary>Puts the state before or after the step into the wad and tells nobody.</summary>
    /// <param name="undo"><see langword="true"/> for the state before the step.</param>
    public void PutBack(bool undo)
    {
        foreach (var change in _objects)
            SetObject(change.Id, undo ? change.Before : change.After);

        foreach (var (before, after) in _meshes)
            (undo ? before : after).Apply();

        if (_animatedSets is { } sets)
        {
            _wad.AnimatedTextureSets.Clear();
            _wad.AnimatedTextureSets.AddRange((undo ? sets.Before : sets.After).Select(static set => set.Clone()));
        }

        if (_extensionParts is { } parts)
            _wad.ExtensionParts = undo ? parts.Before : parts.After;

        TouchOwners(_wad, _meshes.Select(static pair => pair.Before.Mesh));
    }

    private void Apply(bool undo)
    {
        PutBack(undo);
        _history.AfterApply();
    }

    /// <summary>Gives a new data version to the objects that hold meshes which a conversion changed in place, so what caches a model by the version of its object rebuilds it.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="meshes">The meshes that changed.</param>
    public static void TouchOwners(Wad2 wad, IEnumerable<WadMesh> meshes)
    {
        var changed = new HashSet<WadMesh>(meshes, ReferenceEqualityComparer.Instance);

        if (changed.Count == 0)
            return;

        foreach (var moveable in wad.Moveables.Values)
        {
            if (moveable.Meshes.Any(changed.Contains) || (moveable.Skin is not null && changed.Contains(moveable.Skin)))
                moveable.Version = DataVersion.GetNext();
        }

        foreach (var wadStatic in wad.Statics.Values)
        {
            if (wadStatic.Mesh is not null && changed.Contains(wadStatic.Mesh))
                wadStatic.Version = DataVersion.GetNext();
        }
    }

    private void SetObject(IWadObjectId id, IWadObject? wadObject)
    {
        // The instances go back into the slots as they are: Wad2.Add would store a copy.
        switch (id)
        {
            case WadMoveableId moveableId:
                if (wadObject is WadMoveable moveable)
                {
                    _wad.Moveables[moveableId] = moveable;
                    moveable.Version = DataVersion.GetNext();
                }
                else
                {
                    _wad.Moveables.Remove(moveableId);
                }

                break;

            case WadStaticId staticId:
                if (wadObject is WadStatic wadStatic)
                {
                    _wad.Statics[staticId] = wadStatic;
                    wadStatic.Version = DataVersion.GetNext();
                }
                else
                {
                    _wad.Statics.Remove(staticId);
                }

                break;

            case WadSpriteSequenceId sequenceId:
                if (wadObject is WadSpriteSequence sequence)
                {
                    _wad.SpriteSequences[sequenceId] = sequence;
                    sequence.Version = DataVersion.GetNext();
                }
                else
                {
                    _wad.SpriteSequences.Remove(sequenceId);
                }

                break;
        }
    }
}
