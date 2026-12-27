#nullable enable

using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombEditor.Composition;
using TombEditor.Events;
using TombEditor.Features.Dialogs.ToolBarLayout;
using TombEditor.Features.Extensions;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.Icons;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Toolbar;

/// <summary>
/// The editor's main button toolbar. Buttons are generated at runtime from
/// <see cref="Settings.UiStateSettings.ToolbarButtons"/> via <see cref="ToolbarButtonRegistry"/> and rebuilt when the
/// Customize dialog changes that list, so customization actually affects the layout (the previous
/// equivalent is <c>MainView.UpdateToolStripLayout</c>).
/// </summary>
public partial class EditorToolbarView : UserControl
{
    private ISettings? _settings;
    private ViewMessages? _messages;
    private ICurrent<LevelWindows>? _windows;
    private ExtensionToolbarButtons? _extensionButtons;

    public EditorToolbarView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>Gives the toolbar its services. It builds its buttons and hears the messages each time that it is loaded, until it is unloaded.</summary>
    /// <param name="settings">The settings, which hold the buttons.</param>
    /// <param name="messages">Hands the messages to the toolbar.</param>
    /// <param name="windows">Opens the window that chooses the buttons.</param>
    /// <param name="extensionButtons">Makes the buttons of the commands of the extensions.</param>
    internal void Attach(ISettings settings, ViewMessages messages, ICurrent<LevelWindows> windows, ExtensionToolbarButtons extensionButtons)
    {
        _settings = settings;
        _messages = messages;
        _windows = windows;
        _extensionButtons = extensionButtons;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // A move to another place of the layout loads the toolbar again.
        _messages?.Stop(this);
        _messages?.For(this).On<SettingsAppliedMessage>(static (toolbar, message) =>
        {
            if (message.UpdateToolbarLayout)
                toolbar.BuildToolbar();
        });

        BuildToolbar();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
        => _messages?.Stop(this);

    /// <summary>Gets the dropdown that draws objects, once the toolbar was built with its button, or <see langword="null"/>.</summary>
    internal ContextMenu? DrawObjectsMenu { get; private set; }

    internal void BuildToolbar()
    {
        if (_settings is null)
            return;

        ToolBarTray.ToolBars.Clear();
        DrawObjectsMenu = null;

        // A single tool bar with real separators (one tool bar per group would give every group its own gripper).
        var toolBar = new ToolBar();
        ToolBarTray.ToolBars.Add(toolBar);

        foreach (var token in _settings.Get(UiStateSettings.ToolbarButtons))
        {
            if (token == ToolbarButtonRegistry.SeparatorToken)
            {
                toolBar.Items.Add(new Separator());
                continue;
            }

            if (CreateElement(token) is { } element)
                toolBar.Items.Add(element);
        }
    }

    private FrameworkElement? CreateElement(string token)
    {
        // A button that the editor does not know is the one of an extension. It is left out while the extension does not run.
        if (!ToolbarButtonRegistry.TryGet(token, out var spec))
            return _extensionButtons?.Create(token);

        return spec.Kind == ToolbarButtonKind.DrawObjectsMenu ? CreateDrawObjectsMenu() : ToolbarButtonRegistry.CreateButton(spec);
    }

    private FrameworkElement CreateDrawObjectsMenu()
    {
        // A Menu hosted in a ToolBar gets restyled with the system ToolBar.MenuStyleKey style
        // (white popup, immune to the DarkUI theme). Use a regular toolbar Button that opens a
        // ContextMenu instead - ContextMenus pick up the DarkUI implicit style everywhere.
        // Icon + small down-arrow (same glyph the DarkUI ComboBox uses), so the button reads as
        // a dropdown.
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
        // Edits the setting of the toolbar buttons; the message of the applied settings rebuilds this toolbar. It offers the buttons of the editor and those of the extensions.
        if (_windows?.Value is not { } windows)
            return;

        ToolBarLayoutEntry[] buttons = [.. ToolbarButtonRegistry.AllTokens.Select(static token => new ToolBarLayoutEntry(token)), .. _extensionButtons?.GetEntries() ?? []];

        windows.Show(windows.Create<ToolBarLayoutWindowViewModel>([buttons]), Window.GetWindow(this));
    }
}
