#nullable enable

using System;

namespace TombLib.LevelData.AddedFaces;

/// <summary>
/// The corners of a triangle or a quad of added faces, by their places in the list of corners. They run clockwise as seen from the side that is drawn.
/// </summary>
public readonly record struct AddedFacePolygon
{
    private const ushort None = ushort.MaxValue;

    private readonly ushort _first;
    private readonly ushort _second;
    private readonly ushort _third;
    private readonly ushort _fourth;

    /// <summary>Initializes a new instance of the <see cref="AddedFacePolygon"/> struct as a triangle.</summary>
    /// <param name="first">The first corner.</param>
    /// <param name="second">The second corner.</param>
    /// <param name="third">The third corner.</param>
    public AddedFacePolygon(ushort first, ushort second, ushort third)
        : this(first, second, third, None)
    { }

    /// <summary>Initializes a new instance of the <see cref="AddedFacePolygon"/> struct as a quad. A quad that is bent is drawn as two triangles, cut from the first to the third corner.</summary>
    /// <param name="first">The first corner.</param>
    /// <param name="second">The second corner.</param>
    /// <param name="third">The third corner.</param>
    /// <param name="fourth">The fourth corner.</param>
    public AddedFacePolygon(ushort first, ushort second, ushort third, ushort fourth)
        => (_first, _second, _third, _fourth) = (first, second, third, fourth);

    /// <summary>Gets the number of corners, three or four.</summary>
    public int CornerCount => _fourth == None ? 3 : 4;

    /// <summary>Gets a corner.</summary>
    /// <param name="number">The number of the corner, from 0.</param>
    /// <returns>The place in the list of corners.</returns>
    public ushort this[int number] => number switch
    {
        0 => _first,
        1 => _second,
        2 => _third,
        3 when _fourth != None => _fourth,
        _ => throw new ArgumentOutOfRangeException(nameof(number), number, "The face has no such corner.")
    };

    /// <summary>Gets the same face with its corners the other way around. The first corner stays the first, so a bent quad keeps its cut.</summary>
    /// <returns>The face as a mirror needs it.</returns>
    internal AddedFacePolygon Reverse()
        => _fourth == None ? new(_first, _third, _second) : new(_first, _fourth, _third, _second);
}
