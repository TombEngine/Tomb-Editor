#nullable enable

using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombEditor.Features.Dialogs.ToolBarLayout;
using TombLib.Icons;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Toolbar;

/// <summary>
/// The editor's main button toolbar. Buttons are generated at runtime from
/// <c>Configuration.UI_ToolbarButtons</c> via <see cref="ToolbarButtonRegistry"/> and rebuilt when the
/// Customize dialog changes that list, so customization actually affects the layout (the previous
/// equivalent is <c>MainView.UpdateToolStripLayout</c>).
/// </summary>
public partial class EditorToolbarView : UserControl
{
    public EditorToolbarView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Editor.Instance.EditorEventRaised -= OnEditorEventRaised;
        Editor.Instance.EditorEventRaised += OnEditorEventRaised;
        BuildToolbar();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
        => Editor.Instance.EditorEventRaised -= OnEditorEventRaised;

    private void OnEditorEventRaised(IEditorEvent obj)
    {
        if (obj is Editor.ConfigurationChangedEvent { UpdateToolbarLayout: true })
            BuildToolbar();
    }

    /// <summary>Gets the dropdown that draws objects, once the toolbar was built with its button, or <see langword="null"/>.</summary>
    internal ContextMenu? DrawObjectsMenu { get; private set; }

    internal void BuildToolbar()
    {
        ToolBarTray.ToolBars.Clear();
        DrawObjectsMenu = null;

        // A single tool bar with real separators, like the legacy tool strip (one tool bar per group would give every group its own gripper).
        var toolBar = new ToolBar();
        ToolBarTray.ToolBars.Add(toolBar);

        foreach (var token in Editor.Instance.Configuration.UI_ToolbarButtons)
        {
            if (token == ToolbarButtonRegistry.SeparatorToken)
            {
                toolBar.Items.Add(new Separator());
                continue;
            }

            if (!ToolbarButtonRegistry.TryGet(token, out var spec))
                continue;

            FrameworkElement? element = spec.Kind == ToolbarButtonKind.DrawObjectsMenu
                ? CreateDrawObjectsMenu()
                : ToolbarButtonRegistry.CreateButton(spec);

            if (element is not null)
                toolBar.Items.Add(element);
        }
    }
    private FrameworkElement CreateDrawObjectsMenu()
    {
        // A Menu hosted in a ToolBar gets restyled with the system ToolBar.MenuStyleKey style
        // (white popup, immune to the DarkUI theme). Use a regular toolbar Button that opens a
        // ContextMenu instead - ContextMenus pick up the DarkUI implicit style everywhere.
        // Icon + small down-arrow (same glyph the DarkUI ComboBox uses), so the button reads as
        // a dropdown like the legacy ToolStripDropDownButton did.
        var arrow = new System.Windows.Shapes.Path
        {
            Width = 7,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(3, 0, 0, 0),
        };
        arrow.SetResourceReference(System.Windows.Shapes.Path.DataProperty, "WideArrowDown");
        arrow.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Brush_Text");

        var button = new Button
        {
            ToolTip = "Draw objects",
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new Image { Source = IconSources.LoadLive("Actions/DrawObjects") },
                    arrow,
                },
            },
        };

        var menu = new ContextMenu
        {
            PlacementTarget = button,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
        };

        foreach (var (command, _) in ToolbarButtonRegistry.DrawObjectsItems)
        {
            var item = new MenuItem();
            EditorMenu.SetCommand(item, command);
            menu.Items.Add(item);
        }

        DrawObjectsMenu = menu;
        button.Click += (_, _) => menu.IsOpen = true;
        return button;
    }

    private void CustomizeToolbar_Click(object sender, RoutedEventArgs e)
    {
        // Edit the live UI_ToolbarButtons. Applying raises ConfigurationChangedEvent(UpdateToolbarLayout:
        // true), which rebuilds this toolbar. The dialog universe is the set of known toolbar tokens.
        var vm = new ToolBarLayoutWindowViewModel(Editor.Instance, ToolbarButtonRegistry.AllTokens.ToList());
        DialogHost.Show(vm, Window.GetWindow(this));
    }
}
