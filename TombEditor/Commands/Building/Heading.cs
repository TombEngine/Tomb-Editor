#nullable enable

using Nickelony.Toolkit.Commands;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Commands.Building;

/// <summary>One of the four directions along the axes of the level.</summary>
public enum Heading
{
    /// <summary>Toward positive Z.</summary>
    North,

    /// <summary>Toward positive X.</summary>
    East,

    /// <summary>Toward negative Z.</summary>
    South,

    /// <summary>Toward negative X.</summary>
    West
}

/// <summary>Turns headings into the directions of the level and back.</summary>
internal static class Headings
{
    /// <summary>Gets the direction of a heading.</summary>
    /// <param name="heading">The heading.</param>
    /// <returns>The direction.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The heading is not known.</exception>
    public static Direction ToDirection(Heading heading) => heading switch
    {
        Heading.North => Direction.PositiveZ,
        Heading.East => Direction.PositiveX,
        Heading.South => Direction.NegativeZ,
        Heading.West => Direction.NegativeX,
        _ => throw new CommandInvalidArgumentsException($"The heading {heading} is not known: pass north, east, south or west.")
    };

    /// <summary>Gets the heading of a direction along an axis.</summary>
    /// <param name="direction">The direction, one of the four axis directions.</param>
    /// <returns>The heading.</returns>
    public static Heading Of(Direction direction) => direction switch
    {
        Direction.PositiveZ => Heading.North,
        Direction.PositiveX => Heading.East,
        Direction.NegativeZ => Heading.South,
        _ => Heading.West
    };
}
