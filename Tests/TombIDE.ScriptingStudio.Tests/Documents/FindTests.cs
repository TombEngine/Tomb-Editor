using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.Toolkit.Commands;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Localization;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// The find and replace bar of the editor (plan phase 7, search in the file): its texts come from the string table, its keys (Ctrl+F, Ctrl+H, F3, Shift+F3) are
/// commands of the catalog that the user can rebind, and F3 steps through the matches.
/// </summary>
[TestClass]
public class FindTests
{
	[TestMethod]
	public void TheFindBar_TakesItsTextsFromTheStringTable_AndLeavesItsKeysToTheCatalog() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(configure: static services =>
			services.AddSingleton<ILocalizationService>(static _ => new Overriding(new LocalizationService(), new Dictionary<string, string>
			{
				[ControlStrings.KeyOf("FindBarLabels", "FindBoxName")] = "Suchen"
			})));

		ScriptEditorView? view = studio.Services.GetRequiredService<DocumentSession>().ActiveView;

		Assert.IsNotNull(view);

		Assert.AreEqual("Suchen", view.FindBar.Labels.FindBoxName, "A text of the table reaches the bar.");
		Assert.AreEqual("Close", view.FindBar.Labels.CloseName, "A text the table does not override keeps the text of the table (English).");
		Assert.IsFalse(view.FindBar.HandleEditorKeys, "The catalog owns Ctrl+F, Ctrl+H and F3, so the user can rebind them.");
	});

	[TestMethod]
	public void TheKeysOfTheBar_AreInTheCatalog_AsInVisualStudioCodeAndWinForms() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.EditFind), "F");
		StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.EditReplace), "H");
		Assert.AreEqual("F3", keys.GetDisplayText(StudioCommandIds.EditFindNext));
		StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.EditFindPrevious), "Shift");
		StringAssert.Contains(keys.GetDisplayText(StudioCommandIds.EditFindPrevious), "F3");
	});

	[TestMethod]
	public void F3_WithTheBarClosed_OpensIt_AndWithAQueryStepsThroughTheMatchesBothWays() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: static studio =>
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "one\r\ntwo needle\r\nthree\r\nneedle again\r\nfour needle\r\n"));

		var documents = studio.Services.GetRequiredService<DocumentSession>();
		var commands = studio.Provider.GetRequiredService<CommandHost>();
		ScriptEditorView? view = documents.ActiveView;

		Assert.IsNotNull(view);
		string text = view.Editor.Text;

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditFindNext))).Outcome);
		Assert.AreEqual(System.Windows.Visibility.Visible, view.FindBar.Visibility, "There is nothing to repeat yet, so F3 opens the bar.");

		view.FindBar.Query = view.FindBar.Query with { Text = "needle" };
		view.Editor.CaretOffset = 0;

		await WpfTestHost.WaitUntilAsync(() =>
		{
			// The matches of a new query are found in the background, so the step is repeated from the top until it finds them.
			view.Editor.CaretOffset = 0;
			_ = view.FindBar.FindNext();

			return view.Editor.SelectedText == "needle";
		}, "the first match is selected");

		// The three matches, in order; the step stays on them and wraps round.
		int[] matches = [text.IndexOf("needle", StringComparison.Ordinal), text.IndexOf("needle", text.IndexOf("needle", StringComparison.Ordinal) + 1, StringComparison.Ordinal), text.LastIndexOf("needle", StringComparison.Ordinal)];
		int at = Array.IndexOf(matches, view.Editor.SelectionStart);

		Assert.IsTrue(at >= 0, "The selection is on a match.");

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditFindNext));

		Assert.AreEqual(matches[(at + 1) % 3], view.Editor.SelectionStart, "F3 goes to the next match.");

		_ = await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditFindPrevious));

		Assert.AreEqual(matches[at], view.Editor.SelectionStart, "Shift+F3 goes back.");
	});

	[TestMethod]
	public void TheFindAndReplaceBar_DrawsInTheDarkTheme_WithTheSplitButtonAndTheMappedStyles() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		ScriptEditorView? view = studio.Services.GetRequiredService<DocumentSession>().ActiveView;

		Assert.IsNotNull(view);

		var commands = studio.Provider.GetRequiredService<CommandHost>();

		Assert.AreEqual(CommandRunOutcome.Completed, (await commands.RunAsync(new CommandRunRequest(StudioCommandIds.EditReplace))).Outcome);

		view.FindBar.Query = view.FindBar.Query with { Text = "needle" };

		await WpfTestHost.WaitUntilAsync(() => view.FindBar.IsLoaded && view.FindBar.ActualHeight > 0.0, "the bar to lay out");

		// The window as the user sees it, for a person to look at.
		_ = studio.Render("find-replace-window", DarkUI.WPF.Theme.Dark);

		// The bar is open with its buttons drawn: Find Next with the arrow of its split button, and Replace, Replace All and the arrow of the replace history, each with a size.
		var replaceButtons = new[] { "PART_Next", "PART_NextMenu", "PART_Replace", "PART_ReplaceAll", "PART_ReplaceHistory" }.Select(name => (Name: name, Button: Find<Button>(view.FindBar, name))).ToArray();

		foreach ((string name, Button? button) in replaceButtons)
		{
			Assert.IsNotNull(button, name + " is in the bar.");
			Assert.IsTrue(button.IsVisible && button.ActualWidth > 0.0 && button.ActualHeight > 0.0, name + " is visible and has a size.");
		}

		// The styles that the host maps to the DarkUI styles resolve for the bar, and the buttons draw with them: a style that was not mapped is the plain style of the package, based on nothing.
		var darkUiFlatIcon = Application.Current.TryFindResource("ButtonFlatIconOnly") as Style;

		Assert.IsNotNull(darkUiFlatIcon, "DarkUI has the flat icon button style.");

		foreach (object key in new object[] { EditorResourceKeys.FindBarButtonStyle, EditorResourceKeys.FindBarSplitButtonStyle })
		{
			var mapped = view.FindBar.TryFindResource(key) as Style;

			Assert.IsNotNull(mapped, "The bar resolves the mapped style " + key);
			Assert.AreSame(darkUiFlatIcon, mapped.BasedOn, "The mapped style " + key + " is based on the DarkUI style.");
		}

		foreach ((string name, Button? button) in replaceButtons)
			Assert.AreSame(darkUiFlatIcon, button?.Style?.BasedOn, name + " draws with a style based on the DarkUI style.");

		// The arrow of the split button of Find Next is the one that the split button key styles.
		Assert.AreSame(view.FindBar.TryFindResource(EditorResourceKeys.FindBarSplitButtonStyle), Find<Button>(view.FindBar, "PART_NextMenu")?.Style, "The arrow of Find Next draws with the mapped split button style.");

		Assert.IsTrue(view.FindBar.ActualHeight > 20.0, "The bar has a size.");
	});

	private static T? Find<T>(DependencyObject root, string name)
		where T : FrameworkElement
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match && match.Name == name)
				return match;

			if (Find<T>(child, name) is { } inner)
				return inner;
		}

		return null;
	}

	private sealed class Overriding(ILocalizationService inner, Dictionary<string, string> texts) : ILocalizationService
	{
		public string? NamespaceName => inner.NamespaceName;

		public string? ComponentName => inner.ComponentName;

		public ILocalizationService WithKeysFor(INotifyPropertyChanged viewModel)
			=> inner.WithKeysFor(viewModel);

		public string this[string key]
			=> texts.GetValueOrDefault(key) ?? inner[key];

		public bool TryGet(string key, [NotNullWhen(true)] out string? value)
			=> texts.TryGetValue(key, out value) || inner.TryGet(key, out value);

		public string Format(string key, params object[] args)
			=> string.Format(this[key], args);
	}
}
