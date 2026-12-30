#nullable enable

using AvalonDock;
using AvalonDock.Core;
using AvalonDock.Layout;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.Extensions.Panels;

namespace TombEditor.Features.Extensions;

/// <summary>
/// Docks the panels of the extensions in the main window, beside those of the editor.
/// </summary>
/// <remarks>
/// <para>
/// A panel is in the layout only once it was shown, so a layout without extensions is as it always was. The layouts of the user store it like every other panel.
/// </para>
/// <para>
/// A layout can name a panel whose extension does not run, because it is turned off or has failed. The panel is hidden then and keeps its place, with a mark at its id (<see cref="WaitingMark"/>) when it was shown. Once the extension runs
/// again, a panel with the mark is shown where it was. The panel of an extension that is not installed any more goes.
/// </para>
/// </remarks>
/// <param name="panels">The panels of the extensions that run.</param>
/// <param name="icons">The icons of the panels.</param>
/// <param name="settings">Remembers which panels the editor has had.</param>
public sealed class ExtensionDock(ExtensionPanels panels, ExtensionIcons icons, IExtensionWindowSettings settings) : IPanelSurface
{
    /// <summary>What the id of a panel ends with that is hidden only because its extension does not run.</summary>
    public const string WaitingMark = "#waiting";

    private readonly List<LayoutAnchorable> _followed = [];

    private DockingManager? _dock;
    private Action? _rescue;

    /// <summary>
    /// Docks the panels in a docking manager from now on.
    /// </summary>
    /// <param name="dock">The docking manager with the panels of the editor.</param>
    /// <param name="rescue">Brings floating windows back that are on no monitor.</param>
    public void Attach(DockingManager dock, Action rescue)
    {
        _dock = dock;
        _rescue = rescue;
        panels.Attach(this);
    }

    /// <summary>
    /// Shows the panels that want it when the editor has them for the first time, once its layout is loaded.
    /// </summary>
    public void ShowNew()
    {
        foreach (ExtensionPanelEntry panel in panels.All.Where(panel => PanelMemory.Read(settings, panel) is null))
        {
            if (panel.Panel.IsShownAtFirst)
                Show(panel);

            PanelMemory.Write(settings, panel, isShown: true);
        }
    }

    /// <summary>
    /// Leaves the panels of the old layout alone, before another one is loaded, and takes their contents out: a content that throws while it is hidden would end the load in the middle.
    /// </summary>
    public void BeginLoad()
    {
        foreach (LayoutAnchorable anchorable in _followed)
            anchorable.PropertyChanged -= HandleChanged;

        _followed.Clear();

        foreach (ExtensionPanelEntry panel in panels.All)
            panel.Content.Suspend();
    }

    /// <summary>
    /// Gets the content for a panel of a layout that is being loaded.
    /// </summary>
    /// <param name="contentId">The id of the panel in the layout.</param>
    /// <returns>The content, something empty for a panel whose extension does not run, or <see langword="null"/> for a panel that is to go.</returns>
    public object? GetContent(string? contentId)
    {
        if (contentId is null || !contentId.StartsWith(ExtensionPanelEntry.IdPrefix, StringComparison.OrdinalIgnoreCase))
            return null;

        string id = RemoveMark(contentId);

        return panels.Find(id)?.Content ?? (panels.IsInstalled(id) ? new Border() : (object?)null);
    }

    /// <summary>
    /// Brings the panels of a layout that was loaded in line with the extensions that run, and gives them their contents back. It follows each <see cref="BeginLoad"/>, also when the layout could not be loaded.
    /// </summary>
    public void EndLoad()
    {
        if (_dock is null)
            return;

        foreach (LayoutAnchorable anchorable in GetAnchorables().ToArray())
        {
            if (panels.Find(RemoveMark(anchorable.ContentId)) is { } panel)
                Restore(_dock, anchorable, panel);
            else
                Wait(anchorable);
        }

        foreach (ExtensionPanelEntry panel in panels.All)
        {
            panel.IsShown = Find(panel) is { IsHidden: false };
            panel.Content.Resume();
        }
    }

    /// <inheritdoc />
    public void Show(ExtensionPanelEntry panel)
    {
        if (_dock is null)
            return;

        if (Find(panel) is { } anchorable)
            Show(_dock, anchorable, panel.Panel);
        else
            Add(_dock, panel);

        _rescue?.Invoke();
        panel.IsShown = true;
    }

    /// <inheritdoc />
    public void Hide(ExtensionPanelEntry panel)
        => Find(panel)?.Hide();

    private static string RemoveMark(string contentId)
        => contentId.EndsWith(WaitingMark, StringComparison.Ordinal) ? contentId[..^WaitingMark.Length] : contentId;

    private static AnchorableShowStrategy GetStrategy(PanelSide side) => side switch
    {
        PanelSide.Left => AnchorableShowStrategy.Left,
        PanelSide.Bottom => AnchorableShowStrategy.Bottom,
        _ => AnchorableShowStrategy.Right
    };

    // The panel of the editor beside which a new one is a tab.
    private static string GetNeighbor(PanelSide side) => side switch
    {
        PanelSide.Left => "objectList",
        PanelSide.Bottom => "contentBrowser",
        _ => "texturePanel"
    };

    // The dock makes a panel that was hidden the active one, and its floating window would become the active window. The user may be working in the 3D view.
    private static void ShowWithoutFocus(DockingManager dock, LayoutAnchorable anchorable)
    {
        object? active = dock.ActiveContent;
        IInputElement? focused = Keyboard.FocusedElement;
        Window[] windows = [.. dock.FloatingWindows.Where(static window => window is { IsVisible: false, ShowActivated: true })];

        foreach (Window window in windows)
            window.ShowActivated = false;

        anchorable.Show();

        // WPF shows the window in a turn of its own.
        dock.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            foreach (Window window in windows)
                window.ShowActivated = true;
        });

        dock.ActiveContent = active;

        if (focused is not null && focused != Keyboard.FocusedElement)
            _ = Keyboard.Focus(focused);
    }

    private IEnumerable<LayoutAnchorable> GetAnchorables()
        => (_dock?.Layout.Descendents().OfType<LayoutAnchorable>() ?? []).Where(static anchorable => anchorable.ContentId?.StartsWith(ExtensionPanelEntry.IdPrefix, StringComparison.OrdinalIgnoreCase) == true);

    private LayoutAnchorable? Find(ExtensionPanelEntry panel)
        => GetAnchorables().FirstOrDefault(anchorable => string.Equals(anchorable.ContentId, panel.Id, StringComparison.OrdinalIgnoreCase));

    private void Restore(DockingManager dock, LayoutAnchorable anchorable, ExtensionPanelEntry panel)
    {
        bool isWaiting = anchorable.ContentId != RemoveMark(anchorable.ContentId);

        Describe(anchorable, panel);

        if (isWaiting)
            Show(dock, anchorable, panel.Panel);

        Follow(anchorable);
    }

    private static void Wait(LayoutAnchorable anchorable)
    {
        if (anchorable.IsHidden)
            return;

        anchorable.ContentId = RemoveMark(anchorable.ContentId) + WaitingMark;
        anchorable.Hide();
    }

    private void Describe(LayoutAnchorable anchorable, ExtensionPanelEntry panel)
    {
        anchorable.ContentId = panel.Id;
        anchorable.CanClose = false;
        anchorable.Title = panel.Panel.Title;
        anchorable.IconSource = icons.Find(panel.CommandId) ?? ExtensionIcons.Default;
    }

    private void Add(DockingManager dock, ExtensionPanelEntry panel)
    {
        var anchorable = new LayoutAnchorable { Content = panel.Content };

        Describe(anchorable, panel);
        Place(dock, anchorable, panel.Panel);
        anchorable.IsSelected = true;
        Follow(anchorable);
    }

    private static void Place(DockingManager dock, LayoutAnchorable anchorable, ExtensionPanel panel)
    {
        string neighbor = GetNeighbor(panel.Side);

        if (dock.Layout.Descendents().OfType<LayoutAnchorable>().FirstOrDefault(other => other.ContentId == neighbor) is { IsFloating: false, Parent: LayoutAnchorablePane beside })
        {
            beside.Children.Add(anchorable);
            return;
        }

        anchorable.AddToLayout(dock, GetStrategy(panel.Side) | AnchorableShowStrategy.Most);

        if (anchorable.Parent is LayoutAnchorablePane own)
        {
            own.DockWidth = new GridLength(panel.Size.Width);
            own.DockHeight = new GridLength(panel.Size.Height);
        }
    }

    private static void Show(DockingManager dock, LayoutAnchorable anchorable, ExtensionPanel panel)
    {
        if (anchorable.IsHidden)
            ShowWithoutFocus(dock, anchorable);

        // The dock leaves a panel hidden when the group is gone that it was in.
        if (anchorable.IsHidden)
        {
            _ = dock.Layout.Hidden.Remove(anchorable);
            Place(dock, anchorable, panel);
        }

        anchorable.IsSelected = true;
    }

    private void Follow(LayoutAnchorable anchorable)
    {
        anchorable.PropertyChanged += HandleChanged;
        _followed.Add(anchorable);
    }

    // The user can hide a panel with its own button.
    private void HandleChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LayoutAnchorable.IsHidden) && sender is LayoutAnchorable anchorable && panels.Find(anchorable.ContentId) is { } panel)
            panel.IsShown = !anchorable.IsHidden;
    }
}
