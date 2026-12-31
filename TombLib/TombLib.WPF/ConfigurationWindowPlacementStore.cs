#nullable enable

using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace TombLib.WPF;

/// <summary>
/// Keeps the places of the windows in the properties of a <see cref="ConfigurationBase"/> named <c>Window_&lt;key&gt;_Position</c>, <c>_Size</c> and
/// <c>_Maximized</c>; a window whose property is missing keeps that part nowhere.
/// </summary>
/// <param name="configuration">The configuration.</param>
public sealed class ConfigurationWindowPlacementStore(ConfigurationBase configuration) : IWindowPlacementStore
{
    /// <inheritdoc/>
    public StoredWindowPlacement Read(string key)
    {
        string prefix = "Window_" + key;

        return new StoredWindowPlacement(
            Get(prefix + "_Position") as Point?,
            Get(prefix + "_Size") as Size?,
            Get(prefix + "_Maximized") as bool?);
    }

    /// <inheritdoc/>
    public void Write(string key, StoredWindowPlacement placement)
    {
        string prefix = "Window_" + key;

        if (placement.IsMaximized is { } isMaximized)
            Set(prefix + "_Maximized", isMaximized);

        if (placement.Size is { } size)
            Set(prefix + "_Size", size);

        if (placement.Position is { } position)
            Set(prefix + "_Position", position);
    }

    private object? Get(string property)
        => configuration.GetType().GetProperty(property)?.GetValue(configuration);

    private void Set(string property, object value)
        => configuration.GetType().GetProperty(property)?.SetValue(configuration, value);
}
