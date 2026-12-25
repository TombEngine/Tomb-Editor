using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.Texturing;

/// <summary>
/// The rows of a texture that the pieces of a wall take when the Grid paint tool counts wall pieces as rows, instead of stretching the texture over the whole wall.
/// </summary>
/// <remarks>
/// A piece of a wall is the middle, the floor or the ceiling part, or one of their extra splits, and it has the same row in every sector: the pieces of the clicked sector are counted from the
/// clicked one, which has the upper row, and the rows repeat downwards and upwards. A piece between two pieces of the clicked sector that this sector itself does not have takes the row of the
/// next piece towards the clicked one, so it moves no other piece. The rows depend on nothing but the clicked piece, so a drag over the next sectors goes on with them.
/// </remarks>
public sealed class WallPieceRows
{
    // The places of the pieces of the clicked sector, from the highest to the lowest one (see PlaceOf).
    private readonly int[] _places;
    private readonly int _clickedPlace;

    private WallPieceRows(int count, int clickedPlace, int[] places)
    {
        Count = count;
        _clickedPlace = clickedPlace;
        _places = places;
    }

    /// <summary>
    /// Gets the number of rows that the texture has.
    /// </summary>
    public int Count { get; }

    /// <summary>
    /// Counts the rows from a clicked piece.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="pos">The clicked sector in the room.</param>
    /// <param name="face">The clicked piece, a wall.</param>
    /// <param name="count">The number of rows that the texture has.</param>
    /// <returns>The rows.</returns>
    /// <exception cref="ArgumentException"><paramref name="face"/> is no wall.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is not positive.</exception>
    public static WallPieceRows From(Room room, VectorInt2 pos, SectorFace face, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        if (!face.IsWall())
            throw new ArgumentException("Only walls have pieces.", nameof(face));

        IEnumerable<SectorFace> pieces = FaceTexturing.GetFaces(room, pos, face.GetDirection(), face.GetFaceType())?.Keys ?? Enumerable.Empty<SectorFace>();

        return new WallPieceRows(count, PlaceOf(face), [.. pieces.Append(face).Select(PlaceOf).Distinct().Order()]);
    }

    /// <summary>
    /// Gets the row of a piece in any sector.
    /// </summary>
    /// <param name="face">The piece, a wall.</param>
    /// <returns>The row, from 0 for the upper one.</returns>
    public int RowOf(SectorFace face)
    {
        int place = PlaceOf(face);
        int step = Math.Sign(place - _clickedPlace);
        int row = 0;

        for (int next = _clickedPlace; next != place;)
        {
            next += step;

            if (next < _places[0] || next > _places[^1] || _places.Contains(next))
                row += step;
        }

        return (row % Count + Count) % Count;
    }

    // The place of a piece in a wall from top to bottom: the ceiling pieces are negative, the middle is 0 and the floor pieces are positive.
    private static int PlaceOf(SectorFace face) => face.GetVertical() switch
    {
        null => 0,
        SectorVerticalPart.QA => 1,
        SectorVerticalPart.WS => -1,
        { } split when split.IsExtraFloorSplit() => 2 + split.GetExtraSplitIndex(),
        { } split => -2 - split.GetExtraSplitIndex()
    };
}
