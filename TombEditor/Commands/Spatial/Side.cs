#nullable enable

using TombLib.LevelData.SectorEnums;

namespace TombEditor.Commands.Spatial;

/// <summary>A side of a sector, or straight up or down.</summary>
public enum Side
{
    /// <summary>Toward positive Z.</summary>
    North,

    /// <summary>Toward positive X.</summary>
    East,

    /// <summary>Toward negative Z.</summary>
    South,

    /// <summary>Toward negative X.</summary>
    West,

    /// <summary>Straight up or down, through water.</summary>
    Vertical
}

/// <summary>Names the sides of a sector for the answers.</summary>
internal static class Sides
{
    /// <summary>Gets the side of a direction.</summary>
    /// <param name="direction">The direction.</param>
    /// <returns>The side.</returns>
    public static Side Of(Direction direction) => direction switch
    {
        Direction.PositiveZ => Side.North,
        Direction.PositiveX => Side.East,
        Direction.NegativeZ => Side.South,
        Direction.NegativeX => Side.West,
        _ => Side.Vertical
    };
}
