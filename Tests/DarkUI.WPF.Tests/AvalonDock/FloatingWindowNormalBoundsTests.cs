using System.IO;
using System.Windows;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using DarkUI.WPF.AvalonDock;
using DarkUI.WPF.Tests.Infrastructure;
using TestSupport;
using SystemCommands = Microsoft.Windows.Shell.SystemCommands;

namespace DarkUI.WPF.Tests.AvalonDock;

/// <summary>
/// The layout keeps the normal position and size of a floating window that is maximized.
/// </summary>
[TestClass]
public class FloatingWindowNormalBoundsTests
{
    // The window system places a window in whole pixels.
    private const double Tolerance = 1.0;

    [TestMethod]
    public void Store_WritesTheBoundsIntoEveryElementThatRemembersThem()
    {
        var bounds = new Rect(-1200, 40, 420, 310);
        var tool = new LayoutAnchorable();
        var toolPane = new LayoutAnchorablePane(tool);
        var toolGroup = new LayoutAnchorablePaneGroup(toolPane);
        var document = new LayoutDocument();
        var documentPane = new LayoutDocumentPane(document);
        var documentGroup = new LayoutDocumentPaneGroup(documentPane);

        FloatingWindowNormalBounds.Store(new LayoutAnchorableFloatingWindow { RootPanel = toolGroup }, bounds);
        FloatingWindowNormalBounds.Store(new LayoutDocumentFloatingWindow { RootPanel = documentGroup }, bounds);

        Assert.AreEqual(bounds, new Rect(tool.FloatingLeft, tool.FloatingTop, tool.FloatingWidth, tool.FloatingHeight));
        Assert.AreEqual(bounds, new Rect(toolPane.FloatingLeft, toolPane.FloatingTop, toolPane.FloatingWidth, toolPane.FloatingHeight));
        Assert.AreEqual(bounds, new Rect(toolGroup.FloatingLeft, toolGroup.FloatingTop, toolGroup.FloatingWidth, toolGroup.FloatingHeight));
        Assert.AreEqual(bounds, new Rect(document.FloatingLeft, document.FloatingTop, document.FloatingWidth, document.FloatingHeight));
        Assert.AreEqual(bounds, new Rect(documentPane.FloatingLeft, documentPane.FloatingTop, documentPane.FloatingWidth, documentPane.FloatingHeight));
        Assert.AreEqual(bounds, new Rect(documentGroup.FloatingLeft, documentGroup.FloatingTop, documentGroup.FloatingWidth, documentGroup.FloatingHeight));
    }

    [TestMethod]
    public void AWindowThatWasMaximizedInASavedLayout_HasItsNormalSizeWhenItIsRestored()
        => DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            using var host = new FloatingToolWindow();
            LayoutAnchorableFloatingWindowControl floating = host.Window;
            var normal = new Rect(floating.Left, floating.Top, floating.ActualWidth, floating.ActualHeight);

            floating.WindowState = WindowState.Maximized;
            WindowPlacementKit.Settle();

            Assert.IsTrue(floating.ActualWidth > normal.Width + Tolerance, "The window is maximized.");
            Assert.IsTrue(host.Floated.IsMaximized);
            Assert.AreEqual(normal.Left, host.Floated.FloatingLeft, Tolerance);
            Assert.AreEqual(normal.Top, host.Floated.FloatingTop, Tolerance);
            Assert.AreEqual(normal.Width, host.Floated.FloatingWidth, Tolerance);
            Assert.AreEqual(normal.Height, host.Floated.FloatingHeight, Tolerance);

            Reload(host);

            floating = host.Window;

            Assert.AreEqual(WindowState.Maximized, floating.WindowState, "The window of the loaded layout is maximized.");

            SystemCommands.RestoreWindow(floating);
            WindowPlacementKit.Settle();

            Assert.AreEqual(WindowState.Normal, floating.WindowState);
            Assert.AreEqual(normal.Width, floating.ActualWidth, Tolerance);
            Assert.AreEqual(normal.Height, floating.ActualHeight, Tolerance);
        });

    private static void Reload(FloatingToolWindow host)
    {
        using var stream = new MemoryStream();

        new XmlLayoutSerializer(host.Manager).Serialize(stream);
        stream.Position = 0;
        new XmlLayoutSerializer(host.Manager).Deserialize(stream);

        WindowPlacementKit.Settle();
    }
}
