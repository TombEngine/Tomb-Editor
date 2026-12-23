#nullable enable

using System.Drawing;
using TombLib.WPF;

namespace SoundTool.Settings;

/// <summary>
/// Keeps the place of the main window, the only window of SoundTool that keeps one, in <see cref="SoundToolSettings.Window"/>.
/// </summary>
/// <param name="settings">The settings of SoundTool.</param>
internal sealed class SettingsWindowPlacementStore(ISoundToolSettingsStore settings) : IWindowPlacementStore
{
    // The position that a window has that was never moved.
    private static readonly Point s_neverMoved = new(-1, -1);

    /// <inheritdoc/>
    public StoredWindowPlacement Read(string key)
    {
        SoundToolWindowPlacement window = settings.Current.Window;
        Point position = window is { Left: { } left, Top: { } top } ? new Point(left, top) : s_neverMoved;

        return new StoredWindowPlacement(position, new Size(window.Width, window.Height), window.IsMaximized);
    }

    /// <inheritdoc/>
    public void Write(string key, StoredWindowPlacement placement)
        => settings.Update(current => current with { Window = Merge(current.Window, placement) });

    private static SoundToolWindowPlacement Merge(SoundToolWindowPlacement window, StoredWindowPlacement placement)
    {
        if (placement.Position is { } position)
        {
            window = position == s_neverMoved
                ? window with { Left = null, Top = null }
                : window with { Left = position.X, Top = position.Y };
        }

        if (placement.Size is { } size)
            window = window with { Width = size.Width, Height = size.Height };

        return window with { IsMaximized = placement.IsMaximized ?? window.IsMaximized };
    }
}
