#nullable enable

using System;

namespace WadTool.ExtensionHosting;

/// <summary>
/// A value that an extension gives does not fit into a wad.
/// </summary>
/// <param name="name">The name of the value in the library of the extensions.</param>
/// <param name="value">The value.</param>
internal sealed class UnfitValueException(string name, object? value) : Exception($"{name} {value}")
{
    /// <summary>Gets the name of the value.</summary>
    public string Name => name;

    /// <summary>Gets the value.</summary>
    public object? Value => value;
}
