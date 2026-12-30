using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// Copies pieces of the open level. It does not touch the clipboard of the user and can be used on any thread.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <example>
/// Keeps the selected objects in a file, and places them again:
/// <code>
/// LevelPiece piece = await pieces.CopyObjectsAsync(selection.Current.Objects);
/// await File.WriteAllBytesAsync(file, piece.Data.ToArray());
///
/// piece = LevelPiece.Read(await File.ReadAllBytesAsync(file));
/// await edits.ApplyAsync(new LevelEdit("Place", [new AddPiece(piece, room, 3, 4)]));
/// </code>
/// </example>
public interface ILevelPieces
{
    /// <summary>
    /// Copies objects of one room with all their values and with their places to each other.
    /// </summary>
    /// <param name="objects">The objects. The first one is the one that stands on the sector when the piece is placed.</param>
    /// <param name="cancellationToken">Cancels a copy that waits for the UI thread.</param>
    /// <returns>The piece.</returns>
    /// <exception cref="ArgumentException">There is no object, the level does not have one, they are in several rooms, or one is a trigger, a portal or a ghost block.</exception>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    /// <exception cref="OperationCanceledException">The copy was canceled, or the editor has ended.</exception>
    Task<LevelPiece> CopyObjectsAsync(IReadOnlyCollection<ObjectId> objects, CancellationToken cancellationToken = default);

    /// <summary>
    /// Copies sectors with their heights, flags and textures, and with the faces that extensions added. Objects, triggers and portals on them are not in the piece, and neither is a texture whose file is missing.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="sectors">The sectors.</param>
    /// <param name="cancellationToken">Cancels a copy that waits for the UI thread.</param>
    /// <returns>The piece.</returns>
    /// <exception cref="ArgumentException">The level does not have the room, or some of the sectors are outside of it.</exception>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    /// <exception cref="OperationCanceledException">The copy was canceled, or the editor has ended.</exception>
    Task<LevelPiece> CopySectorsAsync(RoomId room, SectorArea sectors, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tells what a piece needs and the open level cannot give it: slots that no wad has, textures that the level does not use, and models whose file is gone.
    /// </summary>
    /// <param name="piece">The piece.</param>
    /// <param name="cancellationToken">Cancels a question that waits for the UI thread.</param>
    /// <returns>What is missing, or empty lists.</returns>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    /// <exception cref="OperationCanceledException">The question was canceled, or the editor has ended.</exception>
    Task<PieceNeeds> FindMissingAsync(LevelPiece piece, CancellationToken cancellationToken = default);
}

/// <summary>
/// Places a piece of a level, as a paste of the user does. It is the only change of its edit; <see cref="ILevelEdits.RunGroupAsync"/> makes one undo step of several edits.
/// </summary>
/// <param name="Piece">The piece.</param>
/// <param name="Room">The room.</param>
/// <param name="X">The sector along X: the one for the first object, or the first one that gets a copied sector.</param>
/// <param name="Z">The sector along Z.</param>
/// <remarks>
/// <para>
/// Objects come to stand on the floor of the sector and are selected then. <see cref="LevelEditOutcome.Added"/> has their ids. An object gives up a Lua name or a script id that the level has already, flyby cameras join
/// the sequence that the timeline shows, and volumes stay away in a level whose engine has none. What is missing in the level does not stop the piece (<see cref="ILevelPieces.FindMissingAsync"/>).
/// </para>
/// <para>
/// Sectors that would lie on the outer walls at the far ends of the room, or behind them, are left out, and so is a copied outer wall where the room has none. When no sector is left
/// the edit is refused, and so is a piece whose sectors have something that only a later version of the editor knows.
/// </para>
/// </remarks>
public sealed record AddPiece(LevelPiece Piece, RoomId Room, int X, int Z) : LevelChange;
