#nullable enable

using System.ComponentModel;
using TombLib.Wad;

namespace WadTool.Commands;

/// <summary>The scale that a moveable or a static remembers since its original size.</summary>
/// <param name="X">The factor of the width.</param>
/// <param name="Y">The factor of the height.</param>
/// <param name="Z">The factor of the depth.</param>
/// <param name="MovementX">The factor of the movement along X.</param>
/// <param name="MovementY">The factor of the movement along Y.</param>
/// <param name="MovementZ">The factor of the movement along Z.</param>
public sealed record ScaleValue(
    [property: Description("How many times as wide (X) as the original the object is.")] float X,
    [property: Description("How many times as high (Y).")] float Y,
    [property: Description("How many times as deep (Z).")] float Z,
    [property: Description("The factor that the speeds and position changes of the animations have along X; 1 when they did not follow the size, and for a static.")] float MovementX,
    [property: Description("The factor of the movement along Y.")] float MovementY,
    [property: Description("The factor of the movement along Z.")] float MovementZ)
{
    /// <summary>Gets the value of a scale note.</summary>
    /// <param name="note">The note, or <see langword="null"/>.</param>
    /// <returns>The value, or <see langword="null"/> without a note.</returns>
    public static ScaleValue? From(WadScaleNote? note)
        => note is null ? null : new ScaleValue(note.Factors.X, note.Factors.Y, note.Factors.Z, note.MovementFactors.X, note.MovementFactors.Y, note.MovementFactors.Z);
}
