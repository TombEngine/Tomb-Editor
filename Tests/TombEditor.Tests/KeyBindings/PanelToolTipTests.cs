using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.KeyBindings;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TestSupport;
using TombEditor.Tests.Surfaces;
using TombLib.Workbench.Keys;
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

            // The keys are named as the keyboard layout names them, so a layout of the test takes the place of the one of the computer.
            WorkbenchKeyBindings keys = rig.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync().Result;
            using IDisposable layout = keys.ObserveLayout(new FixedLayout(new KeyLayout(new Dictionary<KeyCode, KeyCode>(), new Dictionary<KeyCode, string> { [KeyCode.Minus] = "#" })));

            StringAssert.Contains(shortcuts["RotateTexture"], "#");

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
                string expected = $"{text} ({shortcuts[command]})";

                // The buttons learn of the layout in a later step of the dispatcher.
                UiPump.WaitUntil(() => ToolTipsOf(panel).Contains(expected), $"the tool tip \"{expected}\" in {view}: {string.Join(" | ", ToolTipsOf(panel))}");
            }
        });

    private static IEnumerable<string> ToolTipsOf(DependencyObject panel)
        => LogicalDescendants(panel).OfType<ButtonBase>().Select(static button => button.ToolTip as string).OfType<string>();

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

    private sealed class FixedLayout(KeyLayout layout) : IKeyLayoutSource
    {
        public KeyLayout Current => layout;

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }
    }
}
