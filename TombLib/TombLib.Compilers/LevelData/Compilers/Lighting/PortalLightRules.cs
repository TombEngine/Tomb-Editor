#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.Compilers.Geometry;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>What <see cref="CompilerPortalLight{TVertex, TColor}"/> needs from a compiler: how it makes the vertices and portals of a room, and how it blends the colors.</summary>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
/// <typeparam name="TColor">The vertex color of the compiler.</typeparam>
internal abstract class PortalLightRules<TVertex, TColor> where TVertex : notnull where TColor : struct
{
    private protected PortalLightRules() { }

    /// <summary>Gets how the compiler turns the geometry of a room into vertices.</summary>
    public abstract RoomGeometryRules<TVertex> Geometry { get; }

    /// <summary>Gets how the compiler blends vertex colors.</summary>
    public abstract ShadeColorRules<TColor> Colors { get; }

    /// <summary>Gets the rooms of a level in the order of the level file, which can hold empty places.</summary>
    public abstract IEnumerable<Room?> RoomsInFileOrder(Level level);

    /// <summary>Gets the position of a compiled vertex in its room, in world units with Y down.</summary>
    public abstract Vector3 PositionOf(TVertex vertex);

    /// <summary>Gets the color of a compiled vertex.</summary>
    public abstract TColor ColorOf(TVertex vertex);

    /// <summary>Gets the flip map number that the compiled room stores.</summary>
    public abstract int AlternateGroupOf(Room room);

    /// <summary>Gets the compiled portals of a room, in the order of the level file.</summary>
    public abstract IEnumerable<(PortalInstance Instance, IReadOnlyList<VectorInt3> Corners)> PortalsOf(Room room);
}
