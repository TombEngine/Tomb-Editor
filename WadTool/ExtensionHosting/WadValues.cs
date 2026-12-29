#nullable enable

using System.Numerics;
using TombLib;
using WadTool.Extensions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Checks the values of extensions against the limits of the fields in the editors.
/// </summary>
internal static class WadValues
{
    /// <summary>Requires a whole number that the editor takes.</summary>
    /// <param name="value">The number.</param>
    /// <param name="minimum">The smallest one.</param>
    /// <param name="maximum">The largest one.</param>
    /// <param name="name">The name of the value.</param>
    /// <param name="old">The number that the wad has there, which can always stay.</param>
    /// <returns>The number.</returns>
    /// <exception cref="UnfitValueException">It does not fit.</exception>
    public static int Require(int value, int minimum, int maximum, string name, int? old = null)
        => value == old || (value >= minimum && value <= maximum) ? value : throw new UnfitValueException(name, value);

    /// <summary>Requires a number.</summary>
    /// <param name="value">The number.</param>
    /// <param name="name">The name of the value.</param>
    /// <returns>The number.</returns>
    /// <exception cref="UnfitValueException">It is infinite or none at all.</exception>
    public static float RequireFinite(float value, string name)
        => float.IsFinite(value) ? value : throw new UnfitValueException(name, value);

    /// <summary>Requires a vector of numbers.</summary>
    /// <param name="value">The vector.</param>
    /// <param name="name">The name of the value.</param>
    /// <returns>The vector.</returns>
    /// <exception cref="UnfitValueException">One of them is infinite or none at all.</exception>
    public static Vector3 RequireFinite(Vector3 value, string name)
        => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) ? value : throw new UnfitValueException(name, value);

    /// <summary>Requires a vector of numbers.</summary>
    /// <param name="value">The vector.</param>
    /// <param name="name">The name of the value.</param>
    /// <returns>The vector.</returns>
    /// <exception cref="UnfitValueException">One of them is infinite or none at all.</exception>
    public static Vector2 RequireFinite(Vector2 value, string name)
        => float.IsFinite(value.X) && float.IsFinite(value.Y) ? value : throw new UnfitValueException(name, value);

    /// <summary>Makes a box with the same corners.</summary>
    /// <param name="box">The box.</param>
    /// <param name="name">The name of the value.</param>
    /// <returns>The box.</returns>
    /// <exception cref="UnfitValueException">A corner is no place.</exception>
    public static BoundingBox CreateBox(WadBox box, string name)
        => new(RequireFinite(box.Lowest, name), RequireFinite(box.Highest, name));
}
