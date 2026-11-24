using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.Theming;

/// <summary>
/// The keyboard model of the DarkUI styles (phase 10 part C): a toolbar is one tab stop and the arrow keys move inside it, as the default style of WPF has it; a style that replaces
/// the template must keep that, or Tab walks every button and never leaves (the Explorer toolbar held the focus in the real exe, so its tree could not be reached by Tab).
/// </summary>
[TestClass]
public class KeyboardNavigationTests
{
    private static T Show<T>(Func<Panel, T> build, out Window window, out TextBox after)
        where T : UIElement
    {
        var panel = new StackPanel();
        T element = build(panel);

        after = new TextBox { Text = "after" };
        panel.Children.Add(after);

        window = new Window { Content = panel, Width = 400, Height = 300, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        window.UpdateLayout();

        return element;
    }

    [TestMethod]
    public void ATabInAToolbar_GoesOnToTheNextControl_NotToTheNextButton()
    {
        WpfTestHost.Run(() =>
        {
            Button[] buttons = [new() { Content = "one" }, new() { Content = "two" }, new() { Content = "three" }];
            ToolBar toolbar = Show(
                panel =>
                {
                    var bar = new ToolBar();

                    foreach (Button button in buttons)
                        _ = bar.Items.Add(button);

                    panel.Children.Add(bar);

                    return bar;
                },
                out Window window,
                out TextBox after);

            try
            {
                Assert.IsTrue(buttons[0].Focus());
                Assert.IsTrue(buttons[0].MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)));
                Assert.AreSame(after, Keyboard.FocusedElement, "The toolbar is one tab stop.");

                // The arrow keys move inside it.
                Assert.IsTrue(buttons[0].Focus());
                Assert.IsTrue(buttons[0].MoveFocus(new TraversalRequest(FocusNavigationDirection.Right)));
                Assert.AreSame(buttons[1], Keyboard.FocusedElement);
                Assert.IsNotNull(toolbar);
            }
            finally
            {
                window.Close();
            }
        });
    }
}
