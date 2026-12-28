#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData;

namespace TombEditor.Features.Panel3D.ObjectBrush;

/// <summary>What the object brush does its work with at one point of a stroke, or for a fill.</summary>
/// <param name="Room">The room of the stroke.</param>
/// <param name="Place">The place under the brush, X and Z in the room.</param>
/// <param name="Sectors">The selected sectors of the room, which hold the brush, or <see langword="null"/> when it is free.</param>
/// <param name="Brush">The values of the brush.</param>
/// <param name="Direction">The direction that the pointer moves in, in degrees, or <see langword="null"/> before it moved.</param>
internal sealed record BrushStep(Room Room, Vector2 Place, SectorRegion? Sectors, ObjectBrushSettings Brush, float? Direction)
{
    /// <summary>Gets the rooms that the brush reaches, the room of the stroke first.</summary>
    /// <returns>The rooms.</returns>
    public List<Room> GetRooms()
        => BrushFloor.GetRooms(Room, Brush.PlaceInAdjacentRooms);

    /// <summary>Gets the area under the brush as another room sees it.</summary>
    /// <param name="room">A room that the brush reaches.</param>
    /// <returns>The area, in the coordinates of that room.</returns>
    public BrushArea GetArea(Room room)
        => new(BrushFloor.Move(Place, Room, room), Brush.Radius, Brush.Shape);

    /// <summary>Gets the sectors that hold the brush as another room sees them.</summary>
    /// <param name="room">A room that the brush reaches.</param>
    /// <returns>The sectors, in the coordinates of that room, or <see langword="null"/> when the brush is free.</returns>
    public SectorRegion? GetSectors(Room room)
        => Sectors?.Translate(Room.SectorPos - room.SectorPos);
}
