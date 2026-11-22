using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.Text;
using System.Windows;
using System.Windows.Controls;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The breadcrumbs of the editor host, over a fake symbol provider and a long script: the path follows the caret and the
/// settings switch the bar off and on.
/// </summary>
[TestClass]
public class ScriptEditorSymbolTests
{
	private const int SectionLength = 30;
	private const int SectionCount = 12;

	/// <summary>
	/// A script of twelve sections of thirty lines: each opens with <c>[Section n]</c> and holds a function from its tenth line to
	/// its twentieth, which opens with <c>fn Fn n</c> and closes with <c>end</c>.
	/// </summary>
	private static string BuildScript()
	{
		List<string> lines = [];

		for (int section = 1; section <= SectionCount; section++)
		{
			for (int line = 1; line <= SectionLength; line++)
			{
				lines.Add(line switch
				{
					1 => $"[Section {section}]",
					10 => $"fn Fn {section}",
					20 => "end",
					_ => $"Command {section}.{line}"
				});
			}
		}

		return string.Join("\n", lines);
	}

	private static LanguageFeatures SymbolFeatures()
		=> new() { DocumentSymbols = new SectionSymbolProvider() };

	private static async Task<ScriptEditorView> CreateShownViewAsync(ScriptEditorFixture fixture, ScriptEditorSettings? settings = null)
	{
		ScriptEditorView view = fixture.CreateDetachedView(settings: settings);

		view.Editor.Text = BuildScript();
		view.Attach(fixture.Uri, SymbolFeatures());

		fixture.Show(view);

		await WpfTest.WaitUntilAsync(() => view.Session?.Symbols?.Symbols.Snapshot.Symbols.Count == SectionCount, because: "the symbols of the script");

		return view;
	}

	private static int LineOf(int section, int line)
		=> ((section - 1) * SectionLength) + line;

	private static void PutCaretOnLine(ScriptEditorView view, int line)
		=> view.Editor.CaretOffset = view.Editor.Document.GetLineByNumber(line).Offset;

	// The creation.

	[TestMethod]
	public void Attach_WithDocumentSymbols_CreatesTheSymbolFeatureAndShowsTheBar() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(SymbolFeatures(), BuildScript());

		Assert.IsNotNull(view.Session!.Symbols);
		Assert.IsTrue(view.Session.Symbols.HasBreadcrumbs);
		Assert.AreEqual(Visibility.Visible, view.Breadcrumbs.Visibility);
		Assert.AreEqual("script.txt", view.Breadcrumbs.FileName);
	});

	[TestMethod]
	public void Attach_WithoutDocumentSymbols_CreatesNoSymbolFeatureAndKeepsTheBarCollapsed() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, BuildScript());

		Assert.IsNull(view.Session!.Symbols);
		Assert.AreEqual(Visibility.Collapsed, view.Breadcrumbs.Visibility);
	});

	[TestMethod]
	public void Attach_ToALanguageWithoutSymbols_CollapsesTheBarThatTheEarlierSessionShowed() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(SymbolFeatures(), BuildScript());

		view.Attach(fixture.Uri, LanguageFeatures.None);

		Assert.AreEqual(Visibility.Collapsed, view.Breadcrumbs.Visibility);
		Assert.AreEqual(0, view.Breadcrumbs.Path.Count);
	});

	[TestMethod]
	public void Layout_PutsTheBreadcrumbsAboveTheEditorAndTheFindBarOverIt() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateDetachedView();

		Grid layout = (Grid)view.Content;

		Assert.AreEqual(0, Grid.GetRow(view.Breadcrumbs));
		Assert.AreEqual(1, Grid.GetRow(view.Editor));
		Assert.AreEqual(1, Grid.GetRow(view.FindBar));
		Assert.AreEqual(2, layout.RowDefinitions.Count);
	});

	// The breadcrumbs.

	[TestMethod]
	public void Breadcrumbs_FollowTheCaretThroughTheSymbolsOfTheLanguage() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = await CreateShownViewAsync(fixture);

		PutCaretOnLine(view, LineOf(section: 5, line: 15));

		await WpfTest.WaitUntilAsync(() => view.Breadcrumbs.Path.Count == 2, because: "the path of the caret");

		CollectionAssert.AreEqual(new[] { "Section 5", "Fn 5" }, view.Breadcrumbs.Path.Select(static segment => segment.Symbol.Name).ToArray());

		PutCaretOnLine(view, LineOf(section: 8, line: 3));

		await WpfTest.WaitUntilAsync(() => view.Breadcrumbs.Path.Count == 1, because: "the path of a line outside the function");

		Assert.AreEqual("Section 8", view.Breadcrumbs.Path[0].Symbol.Name);
	});

	// The settings.

	[TestMethod]
	public void Settings_AreOnByDefaultForTheBreadcrumbs()
	{
		Assert.IsTrue(ScriptEditorSettings.Default.Breadcrumbs);
	}

	[TestMethod]
	public void BreadcrumbsSetting_ShowsAndHidesTheBarLive() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = await CreateShownViewAsync(fixture);

		PutCaretOnLine(view, LineOf(section: 5, line: 15));
		await WpfTest.WaitUntilAsync(() => view.Breadcrumbs.Path.Count == 2, because: "the path while the setting is on");

		view.ApplySettings(new ScriptEditorSettings { Breadcrumbs = false });

		Assert.AreEqual(Visibility.Collapsed, view.Breadcrumbs.Visibility);
		Assert.AreEqual(0, view.Breadcrumbs.Path.Count);
		Assert.IsFalse(view.Session!.Symbols!.HasBreadcrumbs);

		view.ApplySettings(new ScriptEditorSettings { Breadcrumbs = true });

		Assert.AreEqual(Visibility.Visible, view.Breadcrumbs.Visibility);

		await WpfTest.WaitUntilAsync(() => view.Breadcrumbs.Path.Count == 2, because: "the path after the setting went on again");
	});

	[TestMethod]
	public void StartSettings_WithBreadcrumbsOff_CreateNoController() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ScriptEditorSettings settings = new() { Breadcrumbs = false };

		using ScriptEditorView view = fixture.CreateView(SymbolFeatures(), BuildScript(), settings: settings);

		Assert.IsFalse(view.Session!.Symbols!.HasBreadcrumbs);
		Assert.AreEqual(Visibility.Collapsed, view.Breadcrumbs.Visibility);
	});

	/// <summary>
	/// Answers a section for every line that opens with a bracket, which holds the lines up to the next such line, and a function
	/// for every line that opens with <c>fn</c>, which holds the lines up to the next <c>end</c>.
	/// </summary>
	private sealed class SectionSymbolProvider : IDocumentSymbolProvider
	{
		public Task<IReadOnlyList<DocumentSymbol>> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
		{
			string text = request.DocumentText;
			string[] lines = text.Split('\n');
			int[] starts = new int[lines.Length + 1];

			for (int i = 0; i < lines.Length; i++)
				starts[i + 1] = starts[i] + lines[i].Length + 1;

			List<DocumentSymbol> sections = [];

			for (int i = 0; i < lines.Length; i++)
			{
				if (!lines[i].StartsWith('['))
					continue;

				int next = i + 1;

				while (next < lines.Length && !lines[next].StartsWith('['))
					next++;

				List<DocumentSymbol> functions = [];

				for (int j = i + 1; j < next; j++)
				{
					if (!lines[j].StartsWith("fn ", StringComparison.Ordinal))
						continue;

					int end = j;

					while (end < next - 1 && lines[end] != "end")
						end++;

					functions.Add(new DocumentSymbol(lines[j][3..], DocumentSymbolKind.Function, Range(starts[j], starts[end] + lines[end].Length)));
				}

				int sectionEnd = Math.Min(text.Length, starts[next] - 1);

				sections.Add(new DocumentSymbol(lines[i].Trim('[', ']'), DocumentSymbolKind.Section, Range(starts[i], sectionEnd)) { Children = functions });
			}

			return Task.FromResult<IReadOnlyList<DocumentSymbol>>(sections);
		}

		private static TextRange Range(int start, int end)
			=> TextRange.FromBounds(start, end);
	}
}
