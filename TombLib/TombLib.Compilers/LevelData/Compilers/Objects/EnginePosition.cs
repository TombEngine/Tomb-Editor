#nullable enable

using System;
using System.Numerics;

namespace TombLib.LevelData.Compilers.Objects;

/// <summary>
/// The position of an object as the level files of both compilers store it: whole world units, rounded to the nearest (halves to even), with Y
/// pointing down.
/// </summary>
/// <param name="X">The position on X, in world units.</param>
/// <param name="Y">The height, in world units, negative above the origin.</param>
/// <param name="Z">The position on Z, in world units.</param>
internal readonly record struct EnginePosition(int X, int Y, int Z)
{
    /// <summary>Gets the position of an object in the world.</summary>
    /// <param name="instance">The object, placed in a room.</param>
    public static EnginePosition Of(PositionBasedObjectInstance instance)
    {
        Vector3 position = instance.Room.WorldPos + instance.Position;
        return new((int)Math.Round(position.X), (int)-Math.Round(position.Y), (int)Math.Round(position.Z));
    }
}
