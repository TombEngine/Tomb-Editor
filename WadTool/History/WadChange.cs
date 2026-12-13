#nullable enable

using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Wad;

namespace WadTool.History;

/// <summary>An object of the wad that a change replaced, added or removed: the instance before and the instance after, either of which is <see langword="null"/> when the slot was empty.</summary>
/// <param name="Id">The slot.</param>
/// <param name="Before">The object that was in the slot before the change.</param>
/// <param name="After">The object that is in the slot after the change.</param>
internal sealed record ObjectChange(IWadObjectId Id, IWadObject? Before, IWadObject? After);

/// <summary>The state of a mesh that the conversions change in place: its lighting type and its polygons.</summary>
/// <param name="Mesh">The mesh; the state is put back into this instance.</param>
/// <param name="Lighting">The lighting type.</param>
/// <param name="Polys">The polygons, with their textures and mapping.</param>
internal sealed record MeshState(WadMesh Mesh, WadMeshLightingType Lighting, WadPolygon[] Polys)
{
    /// <summary>Reads the state of a mesh now.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <returns>The state, which owns a copy of the polygons.</returns>
    public static MeshState Take(WadMesh mesh)
        => new(mesh, mesh.LightingType, [.. mesh.Polys]);

    /// <summary>Tells whether two states hold the same lighting and the same polygons.</summary>
    /// <param name="other">The other state.</param>
    /// <returns><see langword="true"/> when nothing differs.</returns>
    public bool HoldsTheSameAs(MeshState other)
        => Lighting == other.Lighting && Polys.AsSpan().SequenceEqual(other.Polys);

    /// <summary>Puts the state back into the mesh, keeping the list of polygons that the mesh has.</summary>
    public void Apply()
    {
        Mesh.LightingType = Lighting;
        Mesh.Polys.Clear();
        Mesh.Polys.AddRange(Polys);
    }
}

/// <summary>A change of the destination wad that a command made, which the history undoes and redoes as one step.</summary>
/// <remarks>
/// The entry holds only what the change touched: the objects of the slots that changed (the instances themselves, so an undo puts back the object that was there and a redo the one
/// that came, with no copy and no loss of what a copy does not carry), and the meshes that a conversion changed in place (their polygons and lighting).
/// </remarks>
internal sealed class WadChangeEntry : IUndoEntry
{
    private readonly Wad2 _wad;
    private readonly IReadOnlyList<ObjectChange> _objects;
    private readonly IReadOnlyList<(MeshState Before, MeshState After)> _meshes;
    private readonly Action _applied;

    public WadChangeEntry(
        string description,
        Wad2 wad,
        IReadOnlyList<ObjectChange> objects,
        IReadOnlyList<(MeshState Before, MeshState After)> meshes,
        Action applied)
    {
        Description = description;
        _wad = wad;
        _objects = objects;
        _meshes = meshes;
        _applied = applied;

        EstimatedBytes = objects.Sum(static change => WadObjectSize.Estimate(change.Before) + WadObjectSize.Estimate(change.After))
            + meshes.Sum(static pair => (pair.Before.Polys.Length + pair.After.Polys.Length) * 100L)
            + 128;
    }

    /// <inheritdoc />
    public string Description { get; }

    /// <inheritdoc />
    public long EstimatedBytes { get; }

    /// <summary>Gets the objects that the change touched.</summary>
    public IReadOnlyList<ObjectChange> Objects => _objects;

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

    private void Apply(bool undo)
    {
        foreach (var change in _objects)
            SetObject(change.Id, undo ? change.Before : change.After);

        foreach (var (before, after) in _meshes)
            (undo ? before : after).Apply();

        _applied();
    }

    private void SetObject(IWadObjectId id, IWadObject? wadObject)
    {
        // The instances go back into the slots as they are: Wad2.Add would store a copy.
        switch (id)
        {
            case WadMoveableId moveableId:
                if (wadObject is WadMoveable moveable)
                    _wad.Moveables[moveableId] = moveable;
                else
                    _wad.Moveables.Remove(moveableId);

                break;

            case WadStaticId staticId:
                if (wadObject is WadStatic wadStatic)
                    _wad.Statics[staticId] = wadStatic;
                else
                    _wad.Statics.Remove(staticId);

                break;

            case WadSpriteSequenceId sequenceId:
                if (wadObject is WadSpriteSequence sequence)
                    _wad.SpriteSequences[sequenceId] = sequence;
                else
                    _wad.SpriteSequences.Remove(sequenceId);

                break;
        }
    }
}
