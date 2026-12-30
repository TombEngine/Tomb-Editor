using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// A Lua property of an object of a wad for TombEngine. The objects of a level that have no value of their own follow the wad. <see cref="SetLuaProperties"/> changes it.
/// </summary>
/// <param name="Property">What the property is.</param>
/// <param name="Value">The value that the wad has, as Lua writes it, or <see langword="null"/> when it has none and the default counts.</param>
public sealed record WadLuaProperty(LuaPropertyInfo Property, string? Value);
