using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombIDE.ScriptingStudio.Features.ChangeReview;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Updates;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Features.About;

namespace TombIDE.ScriptingStudio.Tests.Input;

/// <summary>
/// The keyboard use of the dialogs of the studio that are WPF windows (Options, About, the review of a proposed change): Tab walks the controls and comes back to
/// where it started, every control that takes the focus has a name for a screen reader, and the window answers Enter and Escape through a default and a cancel button.
/// </summary>
[TestClass]
public class DialogKeyboardTests
{
	private static string NameOf(UIElement element)
		=> UIElementAutomationPeer.CreatePeerForElement(element)?.GetName() ?? string.Empty;

	// Tab through the window from its first control until the focus comes back to a control that was visited, and return the controls in order.
	private static List<UIElement> Walk(Window window, int limit = 150)
	{
		window.Show();
		window.UpdateLayout();
		WpfTestHost.Flush();

		_ = window.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));

		var visited = new List<UIElement>();

		while (visited.Count < limit && Keyboard.FocusedElement is UIElement current && !visited.Contains(current))
		{
			visited.Add(current);

			if (!current.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)))
				break;
		}

		return visited;
	}

	private static string Describe(UIElement element)
		=> $"{element.GetType().Name} '{NameOf(element)}' focusable={element.Focusable} parent={VisualTreeHelper.GetParent(element)?.GetType().Name}/{(element as FrameworkElement)?.TemplatedParent?.GetType().Name} name={(element as FrameworkElement)?.Name}";

	private static IEnumerable<T> Descendants<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T inner in Descendants<T>(child))
				yield return inner;
		}
	}

	[TestMethod]
	public void About_HasAnOkButtonThatTheKeyboardReaches_AndEscapeAnswers() => WpfTestHost.RunAsync(async () =>
	{
		var window = new AboutWindow(new WriteableBitmap(8, 8, 96.0, 96.0, PixelFormats.Bgr32, null), SuiteApp.TombIDE);

		try
		{
			List<UIElement> controls = Walk(window);

			Assert.IsTrue(controls.Count >= 1, "Something takes the focus: " + string.Join(", ", controls.Select(Describe)));
			Assert.IsTrue(controls.All(static control => NameOf(control).Length > 0), "Every stop has a name: " + string.Join(", ", controls.Select(Describe)));
			Assert.IsTrue(controls.Count(static control => control is DataGridCell or DataGridRow or DataGrid) == 1, "The table of the components is one stop: " + string.Join(", ", controls.Select(Describe)));
			CollectionAssert.IsSubsetOf(new[] { "Open website", "Read license", "OK" }, controls.Select(NameOf).ToArray(), "The buttons are reached by Tab.");
			Assert.IsTrue(Descendants<Button>(window).Any(static button => button.IsCancel || button.IsDefault), "A button answers Enter or Escape.");
		}
		finally
		{
			window.Close();
		}

		await Task.CompletedTask;
	});

	[TestMethod]
	public void Options_EveryStopOfTheWindowHasAName_AndTheButtonsAnswerEnterAndEscape() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		OptionsViewModel model = studio.Services.GetRequiredService<OptionsService>().CreateModel(keys);
		var window = new OptionsWindow(model, null, static _ => { });

		try
		{
			// The pages are walked one after the other: a page that the window has not shown has no controls.
			var problems = new List<string>();

			foreach (OptionsPageViewModel page in model.Pages.Where(static page => page.IsGenerated).Take(4))
			{
				model.SelectedPage = page;

				List<UIElement> controls = Walk(window);

				Assert.IsTrue(controls.Count >= 5, $"Page {page.Id}: the controls of the window take the focus ({controls.Count}).");

				// The preview editors are not stops (an editor takes Tab as a character), and neither are the plain containers of the rows of settings.
				Assert.IsFalse(controls.Any(static control => control is ICSharpCode.AvalonEdit.Editing.TextArea), $"Page {page.Id}: Tab stops in a preview editor.");

				problems.AddRange(controls.Where(static control => control.GetType() == typeof(ContentControl) || control.GetType() == typeof(ItemsControl)).Select(control => $"{page.Id}: a container takes the focus: {Describe(control)}"));
				problems.AddRange(controls.Where(static control => NameOf(control).Length == 0 && control is not (ScrollViewer or DataGridCell)).Select(control => $"{page.Id}: {Describe(control)}"));

				string[] names = [.. controls.Select(NameOf)];

				CollectionAssert.IsSubsetOf(new[] { "OK", "Cancel", "Apply" }, names, $"Page {page.Id}: the buttons of the window are reached by Tab.");
			}

			Assert.AreEqual(0, problems.Count, "Stops without a name: " + string.Join("; ", problems));

			Button[] buttons = [.. Descendants<Button>(window)];

			Assert.IsTrue(buttons.Any(static button => button.IsDefault), "Enter presses OK.");
			Assert.IsTrue(buttons.Any(static button => button.IsCancel), "Escape presses Cancel.");

			// The search box shows its hint as a watermark and names its clear button.
			SearchBox search = Descendants<SearchBox>(window).Single();

			Assert.AreEqual(model.Labels.SearchHint, search.Watermark);
			Assert.IsFalse(string.IsNullOrEmpty(search.ClearButtonToolTip), "The clear button of the search box has a name.");
			Assert.IsInstanceOfType(search.FilteredList, typeof(TabControl), "Enter in the search box filters the pages and does not press OK.");
		}
		finally
		{
			window.Close();
			model.Dispose();
		}
	});

	[TestMethod]
	public void TheChangeReview_IsWalkedByTab_EveryStopHasAName_AndApplyIsReachedAndEscapeRejects() => WpfTestHost.RunAsync(async () =>
	{
		await Task.Yield();

		string oldText = string.Join("\r\n", Enumerable.Range(1, 20).Select(static i => "line " + i)) + "\r\n";
		string newText = oldText.Replace("line 2\r\n", "TWO\r\n", StringComparison.Ordinal).Replace("line 15\r\n", "FIFTEEN\r\n", StringComparison.Ordinal);
		var model = new ChangeReviewModel(new ChangeReviewTexts("Review", "Intro", "Label"), "Fix two lines", [DocumentChange.Create(DocumentUri.FromLocalPath(Path.Combine(Path.GetTempPath(), "Script.txt")), "Script.txt", oldText, newText, static (line, removed, added) => $"Line {line}: -{removed} +{added}")]);
		var window = new ChangeReviewWindow(model);

		try
		{
			List<UIElement> controls = Walk(window);

			Assert.IsTrue(controls.Count >= 3, "The hunks and the buttons take the focus: " + string.Join(", ", controls.Select(Describe)));
			Assert.AreEqual(0, controls.Count(static control => NameOf(control).Length == 0 && control is not (ScrollViewer or ListBoxItem)), "Stops without a name: " + string.Join("; ", controls.Where(static control => NameOf(control).Length == 0).Select(Describe)));

			Button[] buttons = [.. Descendants<Button>(window)];

			// Applying what somebody else proposes is never the default of Enter: the button is reached by Tab and pressed on purpose, and Escape rejects.
			Assert.IsFalse(buttons.Any(static button => button.IsDefault));
			Assert.IsTrue(controls.OfType<Button>().Any(static button => button.Name == "ApplyButton"), "Tab reaches the button that applies the choice.");
			Assert.IsTrue(buttons.Any(static button => button.IsCancel), "Escape rejects.");
		}
		finally
		{
			window.Close();
		}
	});
}
