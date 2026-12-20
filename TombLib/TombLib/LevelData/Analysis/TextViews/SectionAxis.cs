#nullable enable

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>The axis along which a side section of a room (<see cref="RoomTextSection"/>) cuts through it.</summary>
public enum SectionAxis
{
    /// <summary>The cut runs along X, through one row of sectors (one z), and is seen from the south: west on the left, east on the right.</summary>
    X,

    /// <summary>The cut runs along Z, through one column of sectors (one x), and is seen from the east: south on the left, north on the right.</summary>
    Z
}
