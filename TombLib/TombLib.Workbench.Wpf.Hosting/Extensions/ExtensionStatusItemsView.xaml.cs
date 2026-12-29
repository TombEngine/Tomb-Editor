using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombLib.Extensions;
using TombLib.Icons;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// The items of the extensions in the status bar of a program. It takes no room while there are none, and <see cref="ExtensionStatusBar.Attach"/> fills it.
/// </summary>
public partial class ExtensionStatusItemsView : StatusBarItem
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionStatusItemsView"/> class.
    /// </summary>
    public ExtensionStatusItemsView()
    {
        InitializeComponent();

        Row.HiddenChanged += ShowMoreState;
    }

    /// <summary>Gets the items that have no room, from left to right.</summary>
    internal IEnumerable<ExtensionStatusItemViewModel> HiddenItems => Row.HiddenItems.Cast<ExtensionStatusItemView>().Select(static view => view.ViewModel);

    /// <summary>
    /// Says in the language of the user what the button is for.
    /// </summary>
    /// <param name="text">The language of the user.</param>
    internal void Translate(ILocalizationService text)
    {
        string name = text["~TombLib.Extensions.MoreStatusItems"];

        AutomationProperties.SetName(MoreButton, name);
        MoreButton.ToolTip = name;
    }

    /// <summary>
    /// Shows the items.
    /// </summary>
    /// <param name="items">The items, from left to right.</param>
    internal void Show(IReadOnlyList<ExtensionStatusItemViewModel> items)
    {
        ExtensionStatusItemView[] views = [.. Row.Children.OfType<ExtensionStatusItemView>()];

        // The usual change is another text of the same items, which touches no view: a button keeps the focus and the mouse.
        if (!views.Select(static view => view.ViewModel).SequenceEqual(items))
        {
            Row.Children.RemoveRange(1, views.Length);

            foreach (ExtensionStatusItemViewModel item in items)
                Row.Children.Add(views.FirstOrDefault(view => view.ViewModel == item) ?? new ExtensionStatusItemView(item));
        }

        Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowMoreState();
    }

    // The button warns for the items behind it.
    private void ShowMoreState()
    {
        StatusItemState worst = HiddenItems.Select(static item => item.State).DefaultIfEmpty().Max();

        MoreIcon.Visibility = worst is StatusItemState.Normal ? Visibility.Collapsed : Visibility.Visible;
        MoreIcon.Source = worst is StatusItemState.Normal ? null : IconSources.LoadLive(worst is StatusItemState.Error ? "General/severity-error" : "General/severity-warning");
    }

    private void HandleMoreClick(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = MoreButton, Placement = PlacementMode.Top };

        foreach (ExtensionStatusItemViewModel item in HiddenItems)
            menu.Items.Add(CreateMenuItem(item));

        menu.IsOpen = true;
    }

    private static MenuItem CreateMenuItem(ExtensionStatusItemViewModel item)
    {
        ToolTip toolTip = WrappingToolTip.Create();
        toolTip.Content = item.DescribeToolTip();

        var menuItem = new MenuItem { Header = ExtensionsMenu.EscapeAccessKeys(item.Text), IsEnabled = item.IsAvailable, ToolTip = toolTip };

        if (item.Icon is { } icon)
            menuItem.Icon = new Image { Source = icon, Width = 16.0, Height = 16.0 };

        AutomationProperties.SetName(menuItem, item.AccessibleName);
        ToolTipService.SetShowOnDisabled(menuItem, true);
        menuItem.Click += (_, _) => item.Run();

        return menuItem;
    }
}
