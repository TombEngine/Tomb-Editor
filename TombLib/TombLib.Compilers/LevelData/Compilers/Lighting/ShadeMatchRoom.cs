#nullable enable

using System.Collections.Frozen;
using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// A compiled room as <see cref="PortalShadeMatcher{TColor}"/> reads it: where it lies, whether it is water, its place in a flip pair, its portals and
/// the position and color of each of its vertices. The matcher marks in <see cref="OnPortal"/> the vertices that lie on a portal.
/// </summary>
/// <typeparam name="TColor">The vertex color of the compiler.</typeparam>
internal sealed class ShadeMatchRoom<TColor> where TColor : struct
{
    /// <summary>Gets the light interpolation mode the room has in the editor (it can be <see cref="RoomLightInterpolationMode.Default"/>).</summary>
    public required RoomLightInterpolationMode InterpolationMode { get; init; }

    /// <summary>Gets whether the compiled room is a water room.</summary>
    public required bool IsWater { get; init; }

    /// <summary>Gets the place of the room in a flip pair.</summary>
    public required AlternateKind AlternateKind { get; init; }

    /// <summary>Gets the flip map number the compiled room stores.</summary>
    public required int AlternateGroup { get; init; }

    /// <summary>Gets the index of the flipped room of a base room among the compiled rooms.</summary>
    public required int AlternateRoom { get; init; }

    /// <summary>Gets the X position of the room in the world, in world units.</summary>
    public required int X { get; init; }

    /// <summary>Gets the Z position of the room in the world, in world units.</summary>
    public required int Z { get; init; }

    /// <summary>Gets the portals of the compiled room.</summary>
    public required IReadOnlyList<ShadeMatchPortal> Portals { get; init; }

    /// <summary>Gets the position of each vertex in the room, in world units with Y down, as the compiled room stores it.</summary>
    public required Vector3[] Positions { get; init; }

    /// <summary>Gets the color of each vertex, as the compiler reads it to blend it with the color of another room.</summary>
    public required TColor[] Colors { get; init; }

    /// <summary>Gets the indices of the vertices that keep out of the matching, although they can lie on a portal: those of added faces (<see cref="AddedVertexLight{TVertex}"/>).</summary>
    public IReadOnlySet<int> UnmatchedVertices { get; init; } = FrozenSet<int>.Empty;

    /// <summary>Gets, for each vertex, whether it lies in the box of a portal whose colors are matched.</summary>
    public bool[] OnPortal => _onPortal ??= new bool[Positions.Length];

    private bool[]? _onPortal;
}
