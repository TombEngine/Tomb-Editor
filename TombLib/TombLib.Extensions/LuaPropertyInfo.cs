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
    /// <summary>Gets what it is for, as the property list of the program explains it, or an empty text when that says nothing.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Gets the names of the values of an <c>Enum</c>.</summary>
    public IReadOnlyList<string> Choices { get; init; } = [];
}
