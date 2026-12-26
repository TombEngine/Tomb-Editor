#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.Spatial;

/// <summary>A sector of a room in an answer, by the slot of the room and the coordinates of the sector in it.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
public sealed record SectorRef(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sector on X, in sectors from the corner of the room with the lowest X and Z (the border wall is 0).")] int X,
    [property: Description("The sector on Z, in sectors from the corner of the room with the lowest X and Z (the border wall is 0).")] int Z);
