#nullable enable

using Point = System.Drawing.Point;
using Size = System.Drawing.Size;
using System;
using System.Collections.Generic;
using System.Windows;
using TombLib.Workbench.Settings;
using TombLib.WPF;

namespace TombEditor.Settings;

/// <summary>
/// Keeps the places of the windows of the editor in the setting <see cref="UiStateSettings.WindowPlacements"/>, by the name of each window (<c>Main</c> for the main
/// window, the name of the dialog for the others).
/// </summary>
/// <param name="settings">The settings of the editor.</param>
internal sealed class SettingsWindowPlacementStore(ISettings settings) : IWindowPlacementStore
{
    // The place of a window that the setting names nowhere: no position, no size and not maximized.
    private static readonly WindowPlacement s_none = new(null, null, 0, 0, false);

    /// <summary>
    /// Restores where a window of the editor was and keeps its place when it closes.
    /// </summary>
    /// <param name="window">The window.</param>
    /// <param name="settings">The settings of the editor.</param>
    /// <param name="name">The name of the window in <see cref="UiStateSettings.WindowPlacements"/>.</param>
    public static void Remember(Window window, ISettings settings, string name)
        => WindowConfiguration.ConfigureWindow(window, new SettingsWindowPlacementStore(settings), name);

    /// <summary>
    /// Restores where the window of a dialog of the editor was and keeps its place when it closes; call it once the view is loaded.
    /// </summary>
    /// <param name="view">The view of the dialog.</param>
    /// <param name="settings">The settings of the editor.</param>
    /// <param name="name">The name of the window in <see cref="UiStateSettings.WindowPlacements"/>.</param>
    public static void Remember(FrameworkElement view, ISettings settings, string name)
        => WindowConfiguration.ConfigureWindow(view, new SettingsWindowPlacementStore(settings), name);

    /// <inheritdoc/>
    public StoredWindowPlacement Read(string key)
    {
        if (Find(key) is not { } placement)
            return new StoredWindowPlacement(null, null, null);

        return new StoredWindowPlacement(PositionOf(placement), new Size(placement.Width, placement.Height), placement.IsMaximized);
    }

    /// <inheritdoc/>
    public void Write(string key, StoredWindowPlacement placement)
    {
        WindowPlacement current = Find(key) ?? s_none;
        (int? x, int? y) = placement.Position is { } position ? FromPosition(position) : (current.X, current.Y);

        var next = new WindowPlacement(
            x,
            y,
            placement.Size?.Width ?? current.Width,
            placement.Size?.Height ?? current.Height,
            placement.IsMaximized ?? current.IsMaximized);

        if (next == current)
            return;

        var placements = new Dictionary<string, WindowPlacement>(settings.Get(UiStateSettings.WindowPlacements), StringComparer.Ordinal) { [key] = next };
        _ = settings.SetAsync(UiStateSettings.WindowPlacements, placements);
    }

    // A window that the setting does not name opens as it did before it was ever moved: with the place that the default of the setting gives it, if any.
    private WindowPlacement? Find(string key)
        => settings.Get(UiStateSettings.WindowPlacements).GetValueOrDefault(key) ?? UiStateSettings.WindowPlacements.Default.GetValueOrDefault(key);

    // A window that was never moved has no position in the setting and (-1,-1) for the window.
    private static Point PositionOf(WindowPlacement placement)
        => placement is { X: { } x, Y: { } y } ? new Point(x, y) : new Point(-1, -1);

    private static (int? X, int? Y) FromPosition(Point position)
        => position is { X: -1, Y: -1 } ? (null, null) : (position.X, position.Y);
}
