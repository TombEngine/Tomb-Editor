#nullable enable

using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.Commands.Lights;

/// <summary>The open half of a sector with a diagonal wall: the triangle that has a floor, at the corner across from the wall.</summary>
/// <param name="room">The room.</param>
/// <param name="position">The sector, which has a diagonal wall.</param>
internal readonly struct DiagonalWallOpening(Room room, VectorInt2 position)
{
    private DiagonalSplit Split
        => room.GetSector(position).Floor.DiagonalSplit;

    /// <summary>Gets the corner of the open half at its right angle.</summary>
    public SectorEdge Corner
        => Split.GetApex();

    /// <summary>Gets the middle of the floor of the open half, in the coordinates of the room.</summary>
    public Vector3 Middle
    {
        get
        {
            Sector sector = room.GetSector(position);
            (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = Split.GetDiagonalCorners();
            SectorEdge[] corners = [Corner, atLowXEnd, atHighXEnd];
            Vector2 middle = corners.Aggregate(Vector2.Zero, static (sum, corner) => sum + PlaceOf(corner)) / corners.Length;
            int height = corners.Sum(corner => sector.Floor.GetHeight(corner, SurfaceHalf.Step)) / corners.Length;

            return new Vector3((position.X + middle.X) * Level.SectorSizeUnit, height, (position.Y + middle.Y) * Level.SectorSizeUnit);
        }
    }

    /// <summary>Gets whether a point of the sector is in front of the wall.</summary>
    /// <param name="point">The point, in the coordinates of the room.</param>
    /// <returns><see langword="true"/> in the open half; <see langword="false"/> on the wall and behind it.</returns>
    public bool Contains(Vector3 point)
    {
        Vector2 inSector = new Vector2(point.X, point.Z) / Level.SectorSizeUnit - new Vector2(position.X, position.Y);
        Vector2 fromCorner = Vector2.Abs(inSector - PlaceOf(Corner));

        return fromCorner.X + fromCorner.Y < 1.0f;
    }

    private static Vector2 PlaceOf(SectorEdge corner)
        => new(corner is SectorEdge.XpZp or SectorEdge.XpZn ? 1.0f : 0.0f, corner is SectorEdge.XnZp or SectorEdge.XpZp ? 1.0f : 0.0f);
}
