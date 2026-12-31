using System.Windows;
using System.Windows.Controls;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using DarkUI.WPF.AvalonDock;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// A shown window with a docked tool window and one that floats, outside of the screen, with the dock theme of the suite.
/// </summary>
internal sealed class FloatingToolWindow : IDisposable
{
    private readonly Window _window;

    public FloatingToolWindow()
    {
        var docked = new LayoutAnchorable { Title = "Docked", ContentId = "docked", Content = new TextBlock { Text = "Docked" } };

        Floated = new LayoutAnchorable
        {
            Title = "Floating",
            ContentId = "floating",
            Content = new TextBlock { Text = "Floating" },
            FloatingLeft = -10000,
            FloatingTop = -10000,
            FloatingWidth = 200,
            FloatingHeight = 200
        };

        Manager = new DockingManager
        {
            Theme = new DarkUIDockTheme(),
            Layout = new LayoutRoot { RootPanel = new LayoutPanel { Children = { new LayoutAnchorablePane(docked), new LayoutAnchorablePane(Floated) } } }
        };

        _window = new Window
        {
            Content = Manager,
            Width = 500,
            Height = 300,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false
        };

        _window.Show();
        Update(_window);
        Floated.Float();
        Update(_window);
        Update(Window);
    }

    public DockingManager Manager { get; }

    /// <summary>The tool window that floats.</summary>
    public LayoutAnchorable Floated { get; }

    /// <summary>The floating window that the manager has now: a layout that is loaded brings a new one.</summary>
    public LayoutAnchorableFloatingWindowControl Window => Manager.FloatingWindows.OfType<LayoutAnchorableFloatingWindowControl>().Single();

    public static void Update(Window window)
    {
        window.UpdateLayout();
        ElementKit.Settle();
        window.UpdateLayout();
    }

    public void Dispose()
        => _window.Close();
}
