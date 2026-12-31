using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using TombLib.Extensions.Hosting;
using TombLib.WPF;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// Keeps the places of the windows of the extensions (<see cref="IExtensionWindowSettings"/>), as five numbers: the position, the size, and 1 for a maximized window.
/// </summary>
/// <param name="settings">The settings of the program.</param>
public sealed class ExtensionWindowPlaces(IExtensionWindowSettings settings) : IWindowPlacementStore
{
    /// <inheritdoc />
    public StoredWindowPlacement Read(string key)
        => ReadNumbers(key) is [var x, var y, var width, var height, var maximized] && width > 0 && height > 0
            ? new StoredWindowPlacement(new Point(x, y), new Size(width, height), maximized == 1)
            : new StoredWindowPlacement(null, null, null);

    /// <inheritdoc />
    public void Write(string key, StoredWindowPlacement placement)
    {
        StoredWindowPlacement before = Read(key);

        if ((placement.Size ?? before.Size) is not { } size)
            return;

        Point position = placement.Position ?? before.Position ?? new Point(-1, -1);
        int maximized = (placement.IsMaximized ?? before.IsMaximized) == true ? 1 : 0;

        settings.SetWindow(key, string.Create(CultureInfo.InvariantCulture, $"{position.X} {position.Y} {size.Width} {size.Height} {maximized}"));
    }

    // The user can edit the file of the settings.
    private int[] ReadNumbers(string key)
    {
        string[] parts = settings.Windows.TryGetValue(key, out string? value) ? value.Split(' ') : [];

        return [.. parts.Select(static part => int.TryParse(part, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number) ? number : 0)];
    }
}
