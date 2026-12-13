using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The text of a completion row draws with the foreground of its list item, also for the rows that scroll into view after the first ones (F106).
/// </summary>
[TestClass]
public class CompletionListForegroundTests
{
	private static IEnumerable<T> Descendants<T>(DependencyObject root)
		where T : DependencyObject
	{
		int count = root is Visual ? VisualTreeHelper.GetChildrenCount(root) : 0;

		for (int i = 0; i < count; i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T inner in Descendants<T>(child))
				yield return inner;
		}
	}

	private static ListBox? FindCompletionList()
	{
		foreach (PresentationSource source in PresentationSource.CurrentSources)
		{
			if (source.RootVisual is DependencyObject root && Descendants<ListBox>(root).FirstOrDefault(static box => box.GetType().Name.Contains("Completion")) is { } box)
				return box;
		}

		return null;
	}

	private static ListBoxItem? ItemOf(DependencyObject element)
	{
		for (DependencyObject? parent = element; parent is not null; parent = VisualTreeHelper.GetParent(parent))
		{
			if (parent is ListBoxItem item)
				return item;
		}

		return null;
	}

	// The CompletionItemAdapter of the library binds each text block of a row to the foreground of its ListBoxItem with a FindAncestor binding. The binding fails
	// (PathError) for the rows that are realized after the first ones, and the text then draws with the default black. Reported to the library (Toolkit): the fix is
	// in CompletionItemAdapter.BindToRow, for example a text block with Style = null that inherits the foreground of its item, which a plain ListBox probe confirmed.
	[Ignore("Fails on the rows that scroll into view until the CodeKit completion item adapter stops binding the row text with FindAncestor (F106, Toolkit host request).")]
	[TestMethod]
	public void RowsThatScrollIntoView_DrawTheirTextWithTheForegroundOfTheirItem() => WpfTest.Run(async () =>
	{
		string root = Path.Combine(Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N"));
		string engine = Path.Combine(root, "Engine");
		string scripts = Path.Combine(engine, "script");

		Directory.CreateDirectory(scripts);
		File.WriteAllText(Path.Combine(engine, "Objects.h"), string.Empty);

		try
		{
			ScriptResourceLocator resources = new(AppContext.BaseDirectory);
			LanguageBinding binding = new(IrisScriptIds.Language, ".", ["*.txt"], []);
			ScriptEngineProfile profile = new(new("trng"), [binding], [], [], [], null);
			ScriptWorkspace workspace = new(root, scripts, engine, profile, resources);
			LanguageBindingContext context = LanguageBindingContext.Create(workspace, binding, new IrisScriptOptions(), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);
			IrisScriptLanguage language = new();

			await using ILanguageFeatureSet set = language.CreateFeatures(context);

			// An empty line below a section lists every command of the language, far more than one page of rows.
			const string Text = "[Level]\r\n";

			using ScriptEditorFixture fixture = new();
			using ScriptEditorView view = new("script.txt #1", language, resources);

			fixture.Show(view);
			view.Editor.Text = Text;
			view.Attach(DocumentUri.FromLocalPath(Path.Combine(scripts, "script.txt")), set.Features);
			view.Editor.TextArea.Focus();
			view.Editor.CaretOffset = Text.Length;

			Assert.IsTrue(await view.RequestCompletionAsync(), "the list of the commands to open");

			await WpfTest.WaitUntilAsync(() => FindCompletionList() is not null, because: "the completion list");
			await WpfTest.IdleAsync(5);

			ListBox list = FindCompletionList().Required();
			ScrollViewer scroll = Descendants<ScrollViewer>(list).First();
			List<string> failures = [];

			Assert.IsTrue(list.Items.Count > 80, $"the list holds more than a few pages: {list.Items.Count}");

			// Scroll down page by page (a page is about twelve rows) and compare every realized row with its item.
			for (int offset = 0; offset < list.Items.Count - 12; offset += 12)
			{
				scroll.ScrollToVerticalOffset(offset);
				list.UpdateLayout();

				await WpfTest.IdleAsync(5);

				foreach (TextBlock text in Descendants<TextBlock>(list))
				{
					Brush? row = ItemOf(text)?.Foreground;

					if (row is not null && !Equals((text.Foreground as SolidColorBrush)?.Color, (row as SolidColorBrush)?.Color))
						failures.Add($"offset {offset}: '{text.Text}' draws {text.Foreground}, its item {row}");
				}
			}

			Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures.Take(5)));
		}
		finally
		{
			try
			{
				Directory.Delete(root, true);
			}
			catch (IOException) { }
		}
	});
}
