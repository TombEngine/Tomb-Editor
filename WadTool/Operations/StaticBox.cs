#nullable enable

using System.Numerics;
using TombLib;

namespace WadTool.Operations;

/// <summary>
/// The order of the corners of a visibility box or a collision box of a static. The game needs the smallest X and Z, but the largest Y (the top), in the minimum: Lara walks through a static
/// whose collision box has its heights the other way round. People and commands name the lowest and the highest value of every axis instead.
/// </summary>
public static class StaticBox
{
    /// <summary>Tells whether a stored box has its bottom where the game needs the top. An empty or flat box is not upside down.</summary>
    /// <param name="stored">The box of a static.</param>
    /// <returns><see langword="true"/> when the box is upside down.</returns>
    public static bool IsUpsideDown(BoundingBox stored)
        => stored.Minimum.Y < stored.Maximum.Y;

    /// <summary>Puts the values of a box in the order that the game needs, whatever order they have.</summary>
    /// <param name="box">The box.</param>
    /// <returns>The box in the order that the game needs.</returns>
    public static BoundingBox InGameOrder(BoundingBox box)
        => SwapHeights(new BoundingBox(Vector3.Min(box.Minimum, box.Maximum), Vector3.Max(box.Minimum, box.Maximum)));

    /// <summary>Exchanges the heights of the two corners, which turns a box in the order of the game into one with the lowest height in the minimum, and back.</summary>
    /// <param name="box">The box.</param>
    /// <returns>The box with its heights exchanged.</returns>
    public static BoundingBox SwapHeights(BoundingBox box)
        => new(new Vector3(box.Minimum.X, box.Maximum.Y, box.Minimum.Z), new Vector3(box.Maximum.X, box.Minimum.Y, box.Maximum.Z));
}
