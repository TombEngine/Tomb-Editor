#nullable enable

using System.Numerics;

namespace TombLib.Graphics;

/// <summary>The three directions that the handles of a gizmo point along: those of the world, or those of the target when the handles follow its rotation.</summary>
public readonly struct GizmoAxes
{
    private GizmoAxes(Vector3 x, Vector3 y, Vector3 z, bool isWorld)
    {
        X = x;
        Y = y;
        Z = z;
        IsWorld = isWorld;
    }

    /// <summary>Gets the axes of the world.</summary>
    public static GizmoAxes World { get; } = new(Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, true);

    /// <summary>Gets the X axis, of length one.</summary>
    public Vector3 X { get; }

    /// <summary>Gets the Y axis, of length one.</summary>
    public Vector3 Y { get; }

    /// <summary>Gets the Z axis, of length one.</summary>
    public Vector3 Z { get; }

    /// <summary>Gets a value indicating whether these are the axes of the world, whose numbers are used as they are.</summary>
    public bool IsWorld { get; }

    /// <summary>Gets an axis.</summary>
    /// <param name="index">0 for X, 1 for Y and 2 for Z.</param>
    public Vector3 this[int index] => index switch
    {
        0 => X,
        1 => Y,
        _ => Z
    };

    /// <summary>Gets the axes of a rotated target.</summary>
    /// <param name="rotation">The rotation of the target, of length one.</param>
    /// <returns>The axes.</returns>
    public static GizmoAxes Of(Quaternion rotation)
    {
        if (rotation.IsIdentity)
            return World;

        return new(
            Vector3.Normalize(Vector3.Transform(Vector3.UnitX, rotation)),
            Vector3.Normalize(Vector3.Transform(Vector3.UnitY, rotation)),
            Vector3.Normalize(Vector3.Transform(Vector3.UnitZ, rotation)),
            false);
    }

    /// <summary>Gets the coordinates of a vector along these axes.</summary>
    /// <param name="vector">The vector in the world.</param>
    /// <returns>The coordinates.</returns>
    public Vector3 ToLocal(Vector3 vector)
        => IsWorld ? vector : new Vector3(Vector3.Dot(vector, X), Vector3.Dot(vector, Y), Vector3.Dot(vector, Z));

    /// <summary>Gets the vector of coordinates along these axes.</summary>
    /// <param name="coordinates">The coordinates.</param>
    /// <returns>The vector in the world.</returns>
    public Vector3 ToWorld(Vector3 coordinates)
        => IsWorld ? coordinates : (X * coordinates.X) + (Y * coordinates.Y) + (Z * coordinates.Z);
}
