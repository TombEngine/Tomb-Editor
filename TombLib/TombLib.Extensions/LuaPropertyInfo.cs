using System.Collections.Generic;

namespace TombLib.Extensions;

/// <summary>
/// A Lua property that the objects of a slot can have.
/// </summary>
/// <param name="Name">The name that the scripts use.</param>
/// <param name="Title">The name for people.</param>
/// <param name="Type">The type: <c>Bool</c>, <c>Int</c>, <c>Float</c>, <c>String</c>, <c>Vec2</c>, <c>Vec3</c>, <c>Rotation</c>, <c>Color</c>, <c>Time</c> or <c>Enum</c>, whose values are the places in <see cref="Choices"/>.</param>
/// <param name="Default">The value of an object that has none of its own, as Lua writes it.</param>
public sealed record LuaPropertyInfo(string Name, string Title, string Type, string Default)
{
    /// <summary>Gets the names of the values of an <c>Enum</c>.</summary>
    public IReadOnlyList<string> Choices { get; init; } = [];

    /// <summary>Gets what the property does, in the words of the window that shows it, or an empty text.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Gets the heading under which the window shows it, or an empty text for the ones at the top.</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>Gets the smallest value of an <c>Int</c> or a <c>Float</c>, and of each number of a <c>Vec2</c> or a <c>Vec3</c>, or <see langword="null"/> when there is no limit.</summary>
    public double? Minimum { get; init; }

    /// <summary>Gets the largest value, as <see cref="Minimum"/>.</summary>
    public double? Maximum { get; init; }

    /// <summary>Gets whether a <c>Color</c> has an alpha value for the user to set.</summary>
    public bool HasAlpha { get; init; }

    /// <summary>
    /// Gets whether the property does what the OCB of the object did before. Such a property counts only for an object whose OCB is 0: with another one, the window locks the property and asks for the OCB to be set to 0.
    /// </summary>
    public bool ReplacesOcb { get; init; }
}
