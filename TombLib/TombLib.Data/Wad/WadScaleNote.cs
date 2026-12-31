#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.Wad;

/// <summary>Numbers of one part of a resized object that a calculation cannot give back exactly, because they were rounded or calculated again.</summary>
/// <param name="Original">The numbers at the original size.</param>
/// <param name="Current">What the resize made of them. An original counts only while the object still has the number beside it here.</param>
public sealed record WadScaledNumbers(float[] Original, float[] Current);

/// <summary>
/// What a moveable or a static remembers of its resizes: how large it is compared to its original size. The object itself has its present size, so only a resize has to know the note.
/// </summary>
/// <remarks>A note never changes, so copies of an object share it.</remarks>
public sealed class WadScaleNote
{
    /// <summary>Gets the factors from the original size to the present one, along the axes of the object.</summary>
    public required Vector3 Factors { get; init; }

    /// <summary>Gets the factors from the original movement of the animations to the present one; 1 for a static.</summary>
    public Vector3 MovementFactors { get; init; } = Vector3.One;

    /// <summary>Gets a value indicating whether the last resize took the movement of the animations along.</summary>
    public bool ResizedMovement { get; init; }

    /// <summary>Gets a value indicating whether parts of the object had been changed otherwise before its last resize.</summary>
    public bool HasChangedParts { get; init; }

    /// <summary>Gets the fingerprint of what a resize scales, as the last resize left it (<see cref="ModelEditing.ScaleFingerprint"/>).</summary>
    public Hash Shape { get; init; }

    /// <summary>Gets the numbers of the meshes: those of the bones in their order, then the skin.</summary>
    public IReadOnlyList<WadScaledNumbers> Meshes { get; init; } = [];

    /// <summary>Gets the numbers of the movement of each animation.</summary>
    public IReadOnlyList<WadScaledNumbers> Movements { get; init; } = [];

    /// <summary>Gets the numbers of the collision boxes of each animation. A static has one entry for its boxes and lights.</summary>
    public IReadOnlyList<WadScaledNumbers> Boxes { get; init; } = [];
}
