using System.Collections.Generic;
using System.Numerics;

namespace WadTool.Extensions;

/// <summary>
/// What a static has beside its mesh, as the static editor shows it. <see cref="SetStatic"/> has the same values.
/// </summary>
public sealed record StaticValues
{
    /// <summary>Gets the box that things collide with.</summary>
    public WadBox CollisionBox { get; init; }

    /// <summary>Gets the box that must be in view for the game to draw the static.</summary>
    public WadBox VisibilityBox { get; init; }

    /// <summary>Gets whether the static breaks when it is hit. TombEngine reads this from the wad; the older games have it in their scripts.</summary>
    public bool Shatters { get; init; }

    /// <summary>Gets the number of the sound of that, or -1 for the one of the game.</summary>
    public int ShatterSound { get; init; } = -1;

    /// <summary>Gets the flags that the wads of the older games have. WadTool only keeps them.</summary>
    public int Flags { get; init; }

    /// <summary>Gets the light that reaches all sides, from 0 to 255, while the lights of the editor color a static that is lit by the colors of its corners.</summary>
    public int AmbientLight { get; init; }

    /// <summary>Gets the lights of the editor.</summary>
    public IReadOnlyList<StaticLight> Lights { get; init; } = [];
}

/// <summary>
/// A light of the static editor, which colors the corners of the mesh.
/// </summary>
/// <param name="Position">The place, around the origin of the static.</param>
/// <param name="Radius">How far it reaches, in sectors, from 0 to 256.</param>
/// <param name="Strength">How bright it is, from -128 to 128. A negative one makes the mesh darker.</param>
public readonly record struct StaticLight(Vector3 Position, float Radius, float Strength);

/// <summary>
/// How a mesh is scaled, turned and moved, in this order.
/// </summary>
public sealed record MeshPlacement
{
    /// <summary>Gets the factors along the axes of the mesh, each greater than 0.</summary>
    public Vector3 Scale { get; init; } = Vector3.One;

    /// <summary>Gets the turns about the axes, in degrees. The one about Z comes first, then X, then Y.</summary>
    public Vector3 Rotation { get; init; }

    /// <summary>Gets the distance that the mesh moves.</summary>
    public Vector3 Position { get; init; }
}
