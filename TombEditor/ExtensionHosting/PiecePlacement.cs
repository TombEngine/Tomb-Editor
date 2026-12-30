#nullable enable

using System;
using System.Collections.Generic;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Objects;
using TombEditor.Extensions;
using TombEditor.Objects;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks and places the piece of an edit (<see cref="AddPiece"/>) with what pastes for the user.
/// </summary>
/// <param name="clipboard">Makes the objects of a copy.</param>
/// <param name="objects">Places objects.</param>
/// <param name="sectors">Places sectors.</param>
/// <param name="refusals">Makes the refusals.</param>
internal sealed class PiecePlacement(LevelClipboard clipboard, ObjectPlacement objects, SectorClipboard sectors, LevelEditRefusals refusals)
{
    /// <summary>Checks an edit for a piece.</summary>
    /// <param name="edit">The edit.</param>
    /// <param name="targets">Finds the room.</param>
    /// <returns>What to place, or <see langword="null"/> when the edit has no piece.</returns>
    /// <exception cref="LevelEditRefusedException">The piece cannot be placed there.</exception>
    public PiecePlan? Check(LevelEdit edit, EditTargets targets)
    {
        PiecePlan? plan = null;

        edit.ForEach<AddPiece>(change => plan = edit.Changes.Count == 1 ? Check(change, targets) : throw refusals.Create("PieceAlone"));

        return plan;
    }

    /// <summary>Places a piece.</summary>
    /// <param name="plan">The piece.</param>
    public void Run(PiecePlan plan)
    {
        if (plan.Sectors is { } copied)
            sectors.Paste(plan.Room, plan.Sector, within: null, copied);
        else
            plan.Added.AddRange(objects.Place(plan.Objects!, plan.Room, plan.Sector));
    }

    private PiecePlan Check(AddPiece change, EditTargets targets)
    {
        ArgumentNullException.ThrowIfNull(change.Piece);

        Room room = targets.FindRoom(change.Room);
        VectorInt2 sector = refusals.CheckArea(new SectorArea(change.X, change.Z, 1, 1), room).Start;

        if (change.Piece.HasSectors)
        {
            SectorsClipboardData copied = ClipboardHelper.FromBytes<SectorsClipboardData>(change.Piece.Content) ?? throw refusals.Create("PieceDamaged");

            Sector[,] made = copied.GetSectors(room.Level.Settings.Textures, out bool hasUnknownData);

            if (hasUnknownData)
                throw refusals.Create("PieceNewer");

            return SectorClipboard.GetArea(room, sector, within: null, made) is null
                ? throw refusals.Create("PieceOutside")
                : new PiecePlan(room, sector) { Sectors = copied };
        }

        ObjectClipboardData data = ClipboardHelper.FromBytes<ObjectClipboardData>(change.Piece.Content) ?? throw refusals.Create("PieceDamaged");

        return clipboard.MakeObject(data, mergeSettings: false) switch
        {
            null => throw refusals.Create("PieceOfOtherEngine", change.Piece.Engine),
            var instance when !FlipRoomObjects.Takes(room.IsAlternate, instance) => throw refusals.Create("FlipRoom"),
            _ => new PiecePlan(room, sector) { Objects = data }
        };
    }
}

/// <summary>A piece to place.</summary>
/// <param name="Room">The room.</param>
/// <param name="Sector">The sector of the room.</param>
internal sealed record PiecePlan(Room Room, VectorInt2 Sector)
{
    /// <summary>Gets the sectors, or <see langword="null"/> for objects.</summary>
    public SectorsClipboardData? Sectors { get; init; }

    /// <summary>Gets the objects, or <see langword="null"/> for sectors.</summary>
    public ObjectClipboardData? Objects { get; init; }

    /// <summary>Gets the objects that came into the level, once the piece was placed.</summary>
    public List<ObjectInstance> Added { get; } = [];
}
