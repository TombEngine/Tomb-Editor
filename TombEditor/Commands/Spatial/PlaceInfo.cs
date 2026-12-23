#nullable enable

using System.ComponentModel;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Commands.Spatial;

/// <summary>A place where Lara can be: a sector with a floor she stands on, or a sector of water.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
/// <param name="Floor">The world height of the floor in the middle of the sector.</param>
/// <param name="Water">Whether the place is in water.</param>
public sealed record PlaceInfo(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sector on X, in the room.")] int X,
    [property: Description("The sector on Z, in the room.")] int Z,
    [property: Description("The world height of the floor in the middle of the sector, in world units (Y up, 256 per click); in water, the floor under the water.")] int Floor,
    [property: Description("Whether the place is in a water room.")] bool Water)
{
    /// <summary>Describes a sector of a room.</summary>
    /// <param name="cell">The sector.</param>
    /// <param name="slots">The slots of the rooms.</param>
    /// <returns>The place.</returns>
    internal static PlaceInfo Of(RoomCell cell, RoomSlots slots)
        => new(slots[cell.Room], cell.X, cell.Z, Units.Round(cell.FloorAt(0.5f, 0.5f)), cell.IsWater);
}
