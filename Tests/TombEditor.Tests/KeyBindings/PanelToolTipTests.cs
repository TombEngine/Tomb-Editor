using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TestSupport;
using TombEditor.Tests.Surfaces;
using TombLib.Workbench.Wpf.Commands;

namespace TombEditor.Tests.KeyBindings;

/// <summary>The buttons of the panels that run a command name its key, as the menu does.</summary>
[TestClass]
[DoNotParallelize]
public sealed class PanelToolTipTests
{
    [TestMethod]
    public void TheButtonsOfThePanelsNameTheKeyOfTheirCommand()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var shortcuts = rig.Provider.GetRequiredService<ShortcutTexts>();

            UiPump.WaitUntil(() => shortcuts["Undo"].Length > 0, "the shortcut texts");

            foreach ((string view, string command, string text) in new[]
            {
                ("texturePanelView", "SetTextureDoubleSided", "Toggle double-sided"),
                ("texturePanelView", "RotateTexture", "Rotate texture"),
                ("texturePanelView", "MirrorTexture", "Mirror texture"),
                ("importedGeometryBrowserView", "AddImportedGeometry", "Add imported geometry..."),
                ("triggerListView", "AddTrigger", "Add trigger...")
            })
            {
                Assert.AreNotEqual(string.Empty, shortcuts[command], command);

                var panel = (UserControl)rig.Window.FindName(view);
                string[] toolTips = [.. LogicalDescendants(panel).OfType<ButtonBase>().Select(static button => button.ToolTip as string).OfType<string>()];

                CollectionAssert.Contains(toolTips, $"{text} ({shortcuts[command]})", $"{view}: {string.Join(" | ", toolTips)}");
            }
        });

    private static IEnumerable<object> LogicalDescendants(DependencyObject root)
    {
        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            yield return child;

            if (child is DependencyObject element)
            {
                foreach (object inner in LogicalDescendants(element))
                    yield return inner;
            }
        }
    }
}
