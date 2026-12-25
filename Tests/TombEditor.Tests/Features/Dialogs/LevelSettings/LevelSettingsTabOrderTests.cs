using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombEditor.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Controls;

namespace TombEditor.Tests.Features.Dialogs.LevelSettings;

/// <summary>The Tab key goes from the page of the level settings to the buttons and around, and stays on the page that is open.</summary>
[TestClass]
[DoNotParallelize]
public class LevelSettingsTabOrderTests
{
    [TestMethod]
    [DataRow(FocusNavigationDirection.Next)]
    [DataRow(FocusNavigationDirection.Previous)]
    public void TabGoesFromEveryPageToTheButtonsAndAround(FocusNavigationDirection direction)
        => ShownLevelSettings.Run((view, _, _) =>
        {
            TabControl tabs = ShownView.Find<TabControl>(view).First();
            Button cancel = ShownView.Find<Button>(view).Single(static button => button.IsCancel);

            for (int page = 0; page < tabs.Items.Count; page++)
            {
                // A page that the engine of the level does not have.
                if (tabs.Items[page] is TabItem { IsVisible: false })
                    continue;

                tabs.SelectedIndex = page;
                ShownView.Focus(cancel);

                // The box of the notes has keys of its own.
                if (ShownView.Find<AgentNotesBox>(view).Any())
                    continue;

                List<object> stops = [];

                do
                {
                    Assert.IsTrue(((UIElement)Keyboard.FocusedElement).MoveFocus(new TraversalRequest(direction)));
                    stops.Add(Keyboard.FocusedElement);
                }
                while (Keyboard.FocusedElement != cancel && stops.Count < 200);

                Assert.AreSame(cancel, stops[^1], $"Page {page}: the focus comes around to Cancel.");
                Assert.AreEqual(page, tabs.SelectedIndex, "The page stays.");
                CollectionAssert.AreEqual(new[] { tabs.Items[page] }, stops.OfType<TabItem>().ToArray(), "The list of the pages is one stop.");
                Assert.AreEqual(2, stops.TakeWhile(stop => stop != cancel).OfType<Button>().Count(button => button.Parent == cancel.Parent), "Apply and OK are on the way.");
            }
        });
}
