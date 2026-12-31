#nullable enable

using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TombLib.Icons;

namespace TombEditor.Features.Toolbar;

/// <summary>
/// A button of the toolbar with the menu that it opens. The menu stays open while its entries are ticked, and closes with Escape, with a click outside and with a click on the button.
/// </summary>
/// <remarks>
/// A <see cref="Menu"/> in a <see cref="ToolBar"/> gets the style of the system (<c>ToolBar.MenuStyleKey</c>: a white popup that knows no theme), so this is a button that opens a
/// <see cref="ContextMenu"/>, which has the style of the theme everywhere.
/// </remarks>
internal sealed class ToolbarDropDown
{
    // The press that closed the menu, by its time. Its click must not open the menu again.
    private int? _closingPress;
    private bool _skipsClick;

    /// <summary>Initializes a new instance of the <see cref="ToolbarDropDown"/> class.</summary>
    /// <param name="spec">The button and its entries.</param>
    public ToolbarDropDown(ToolbarMenuSpec spec)
    {
        Button = CreateButton(spec);
        Menu = new ContextMenu { PlacementTarget = Button, Placement = PlacementMode.Bottom };

        foreach (var group in spec.Groups)
        {
            if (Menu.Items.Count > 0)
                Menu.Items.Add(new Separator());

            foreach ((string command, _) in group)
            {
                var item = new MenuItem { StaysOpenOnClick = true };
                EditorMenu.SetCommand(item, command);
                Menu.Items.Add(item);
            }
        }

        Menu.AddHandler(Mouse.PreviewMouseDownOutsideCapturedElementEvent, new MouseButtonEventHandler((_, e) => _closingPress = e.Timestamp), true);
        Button.AddHandler(UIElement.MouseLeftButtonDownEvent, new MouseButtonEventHandler((_, e) => _skipsClick = e.Timestamp == _closingPress), true);
        Button.Click += (_, _) => OnClick();
    }

    /// <summary>Gets the button.</summary>
    public Button Button { get; }

    /// <summary>Gets the menu.</summary>
    public ContextMenu Menu { get; }

    // The icon and a small arrow, the one of the combo boxes, so that the button looks as if it opens something.
    private static Button CreateButton(ToolbarMenuSpec spec)
    {
        var arrow = new Path
        {
            Width = 7,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(3, 0, 0, 0)
        };

        arrow.SetResourceReference(Path.DataProperty, "WideArrowDown");
        arrow.SetResourceReference(Shape.FillProperty, "Brush_Text");

        return new Button
        {
            ToolTip = spec.Title,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { new Image { Source = IconSources.LoadLive(spec.Icon) }, arrow }
            }
        };
    }

    private void OnClick()
    {
        if (!_skipsClick)
            Menu.IsOpen = true;

        _skipsClick = false;
    }
}
