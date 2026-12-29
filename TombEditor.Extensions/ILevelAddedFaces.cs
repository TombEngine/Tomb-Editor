using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// Reads the faces without collision that extensions added to the sectors of the open level. <see cref="ChangeAddedFaces"/> changes them. It can be used on any thread.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
[Experimental(ExperimentalTypes.AddedFaces)]
public interface ILevelAddedFaces
{
    /// <summary>
    /// Reads the added faces of one room, those of other extensions among them.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>A copy of what the sectors hold then, or <see langword="null"/> when the open level does not have the room any more.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<RoomAddedFaces?> ReadAsync(RoomId room, CancellationToken cancellationToken = default);
}

/// <summary>
/// The added faces of a room. A copy, which does not follow later changes.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="Revision">The revision that was read, to compare with <see cref="IOpenLevel.Revision"/>.</param>
/// <param name="Sectors">The sets, sector by sector. A sector can have several.</param>
[Experimental(ExperimentalTypes.AddedFaces)]
public sealed record RoomAddedFaces(RoomId Room, long Revision, IReadOnlyList<SectorAddedFaces> Sectors);

/// <summary>
/// A set of faces that an extension added to a face of a sector.
/// </summary>
/// <param name="X">The place of the sector along X, from 0.</param>
/// <param name="Z">The place of the sector along Z, from 0.</param>
/// <param name="Face">The face that they belong to. Those of a half are named as those of the whole floor or ceiling while the sector has no diagonal step there.</param>
/// <param name="Faces">The added faces.</param>
[Experimental(ExperimentalTypes.AddedFaces)]
public sealed record SectorAddedFaces(int X, int Z, LevelFace Face, AddedFaces Faces)
{
    /// <summary>Gets the name of the extension that added them.</summary>
    public required string Extension { get; init; }

    /// <summary>Gets the name that the extension gave the set (<see cref="ChangeAddedFaces.Set"/>).</summary>
    public string Set { get; init; } = string.Empty;

    /// <summary>Gets whether the extension that reads them added them. Only those can be changed.</summary>
    public bool IsOwn { get; init; }

    /// <summary>Gets whether they are drawn. Otherwise they rest, because the sector does not have the face at the moment or not all of the places of the corners.</summary>
    public bool IsShown { get; init; }
}
