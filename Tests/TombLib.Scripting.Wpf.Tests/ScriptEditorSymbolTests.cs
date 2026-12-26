using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The breadcrumbs and the sticky scroll of the editor host, over a fake symbol provider and a long script: the path follows the
/// caret, the pinned headers follow the scroll position, and the settings switch each one off and on.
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

	private static async Task ScrollToLineAsync(ScriptEditorView view, int line)
	{
		view.UpdateLayout();
		view.Editor.ScrollToVerticalOffset(view.Editor.TextArea.TextView.GetVisualTopByDocumentLine(line));
		view.UpdateLayout();

		await Task.Yield();
	}

	private static string[] HeaderTexts(ScriptEditorView view)
		=> [.. view.RequireSession().Symbols.Required().StickyHeaders.Select(static header => header.Text)];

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

		Assert.IsNotNull(view.RequireSession().Symbols);
		Assert.IsTrue(view.RequireSession().Symbols.Required().HasBreadcrumbs);
		Assert.IsTrue(view.RequireSession().Symbols.Required().HasStickyScroll);
		Assert.AreEqual(Visibility.Visible, view.Breadcrumbs.Visibility);
		Assert.AreEqual("script.txt", view.Breadcrumbs.FileName);
	});

	[TestMethod]
	public void Attach_GivesTheFileSegmentTheIconThatTheApplicationSupplies() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();

		var icon = new Image();
		DocumentUri? asked = null;

		var services = new ScriptEditorServices
		{
			IdentityPolicy = new(),
			BreadcrumbFileIconFor = documentUri =>
			{
				asked = documentUri;

				return icon;
			}
		};

		using ScriptEditorView view = fixture.CreateView(SymbolFeatures(), BuildScript(), services);

		Assert.AreEqual(fixture.Uri, asked);
		Assert.AreSame(icon, view.Breadcrumbs.FileIcon);
	});

	[TestMethod]
	public void Attach_WithoutAFileIconService_ShowsNoIconOnTheFileSegment() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(SymbolFeatures(), BuildScript());

		Assert.IsNull(view.Breadcrumbs.FileIcon);
	});

	[TestMethod]
	public void Attach_WithoutDocumentSymbols_CreatesNoSymbolFeatureAndKeepsTheBarCollapsed() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, BuildScript());

		Assert.IsNull(view.RequireSession().Symbols);
		Assert.AreEqual(Visibility.Collapsed, view.Breadcrumbs.Visibility);
	});

	[TestMethod]
	public void Attach_ToALanguageWithoutSymbols_CollapsesTheBarThatTheEarlierSessionShowed() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(SymbolFeatures(), BuildScript());

		view.Attach(fixture.Uri, LanguageFeatures.None);

		Assert.AreEqual(Visibility.Collapsed, view.Breadcrumbs.Visibility);
		Assert.AreEqual(0, view.Breadcrumbs.Segments.Count);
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

	[TestMethod]
	public void Dispose_RemovesTheStickyStripFromTheTextView() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ScriptEditorView view = fixture.CreateView(SymbolFeatures(), BuildScript());

		int layers = view.Editor.TextArea.TextView.Layers.Count;

		view.Dispose();

		Assert.AreEqual(layers - 1, view.Editor.TextArea.TextView.Layers.Count);
	});

	// The breadcrumbs.

	[TestMethod]
	public void Breadcrumbs_FollowTheCaretThroughTheSymbolsOfTheLanguage() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = await CreateShownViewAsync(fixture);

		PutCaretOnLine(view, LineOf(section: 5, line: 15));

		await WpfTest.WaitUntilAsync(() => view.Breadcrumbs.Segments.Count == 2, because: "the path of the caret");

		CollectionAssert.AreEqual(new[] { "Section 5", "Fn 5" }, view.Breadcrumbs.Segments.Select(static segment => segment.Symbol.Name).ToArray());

		PutCaretOnLine(view, LineOf(section: 8, line: 3));

		await WpfTest.WaitUntilAsync(() => view.Breadcrumbs.Segments.Count == 1, because: "the path of a line outside the function");

		Assert.AreEqual("Section 8", view.Breadcrumbs.Segments[0].Symbol.Name);
	});

	[TestMethod]
	public void Breadcrumbs_SegmentsBuiltBeforeTheBarShows_TakeTheForegroundOfTheBar() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		ScriptEditorView view = fixture.CreateDetachedView();

		view.Editor.Text = BuildScript();

		view.Attach(fixture.Uri, SymbolFeatures());

		await WpfTest.WaitUntilAsync(() => view.Breadcrumbs.Segments.Count > 0, because: "the path of the caret");

		fixture.Show(view);

		await WpfTest.IdleAsync();

		Button[] segments = [.. FindVisualChildren<Button>(view.Breadcrumbs)];

		Assert.IsTrue(segments.Length > 0, "the path has segments");
		Color barColor = ((SolidColorBrush)view.Breadcrumbs.Foreground).Color;

		Assert.AreNotEqual(Colors.Black, barColor);
		Assert.IsTrue(segments.All(segment => ((SolidColorBrush)segment.Foreground).Color == barColor), "a segment draws in the colour of the bar");
		Assert.IsTrue(segments.All(segment => segment.FontSize == view.Breadcrumbs.FontSize && segment.FontFamily.Equals(view.Breadcrumbs.FontFamily)), "a segment draws in the font of the bar");

		view.Dispose();
	});

	private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T inner in FindVisualChildren<T>(child))
				yield return inner;
		}
	}

	// The sticky scroll.

	[TestMethod]
	public void StickyScroll_PinsTheHeadersOfTheScopesAroundTheFirstVisibleLine() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = await CreateShownViewAsync(fixture);

		await ScrollToLineAsync(view, LineOf(section: 5, line: 15));
		await WpfTest.WaitUntilAsync(() => HeaderTexts(view).Length == 2, because: "the headers of a line inside the function");

		CollectionAssert.AreEqual(new[] { "[Section 5]", "fn Fn 5" }, HeaderTexts(view));
	});

	[TestMethod]
	public void StickyScroll_FollowsTheScrollPositionOfALongScript() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = await CreateShownViewAsync(fixture);

		await ScrollToLineAsync(view, LineOf(section: 5, line: 15));
		await WpfTest.WaitUntilAsync(() => HeaderTexts(view).Length == 2, because: "the headers inside the function");

		await ScrollToLineAsync(view, LineOf(section: 7, line: 3));
		await WpfTest.WaitUntilAsync(() => HeaderTexts(view) is ["[Section 7]"], because: "the header of the next scope");

		await ScrollToLineAsync(view, LineOf(section: 7, line: 12));
		await WpfTest.WaitUntilAsync(() => HeaderTexts(view).Length == 2, because: "the function of section seven");

		CollectionAssert.AreEqual(new[] { "[Section 7]", "fn Fn 7" }, HeaderTexts(view));

		await ScrollToLineAsync(view, 1);
		await WpfTest.WaitUntilAsync(() => HeaderTexts(view).Length == 0, because: "no header at the top of the script");
	});

	// The settings.

	[TestMethod]
	public void Settings_AreOnByDefaultForTheBreadcrumbsAndTheStickyScroll()
	{
		Assert.IsTrue(ScriptEditorSettings.Default.Breadcrumbs);
		Assert.IsTrue(ScriptEditorSettings.Default.StickyScroll);
	}

	[TestMethod]
	public void StickyScrollSetting_ShowsAndHidesThePinnedHeadersLive() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = await CreateShownViewAsync(fixture);

		await ScrollToLineAsync(view, LineOf(section: 5, line: 15));
		await WpfTest.WaitUntilAsync(() => HeaderTexts(view).Length == 2, because: "the headers while the setting is on");

		view.ApplySettings(new ScriptEditorSettings { StickyScroll = false });

		Assert.IsFalse(view.RequireSession().Symbols.Required().HasStickyScroll);
		Assert.AreEqual(0, HeaderTexts(view).Length, "nothing pinned while it is off");
		Assert.IsTrue(view.RequireSession().Symbols.Required().HasBreadcrumbs, "the other feature is not affected");

		view.ApplySettings(new ScriptEditorSettings { StickyScroll = true });

		await WpfTest.WaitUntilAsync(() => HeaderTexts(view).Length == 2, because: "the headers after the setting went on again");
	});

	[TestMethod]
	public void BreadcrumbsSetting_ShowsAndHidesTheBarLive() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = await CreateShownViewAsync(fixture);

		PutCaretOnLine(view, LineOf(section: 5, line: 15));
		await WpfTest.WaitUntilAsync(() => view.Breadcrumbs.Segments.Count == 2, because: "the path while the setting is on");

		view.ApplySettings(new ScriptEditorSettings { Breadcrumbs = false });

		Assert.AreEqual(Visibility.Collapsed, view.Breadcrumbs.Visibility);
		Assert.AreEqual(0, view.Breadcrumbs.Segments.Count);
		Assert.IsFalse(view.RequireSession().Symbols.Required().HasBreadcrumbs);

		view.ApplySettings(new ScriptEditorSettings { Breadcrumbs = true });

		Assert.AreEqual(Visibility.Visible, view.Breadcrumbs.Visibility);

		await WpfTest.WaitUntilAsync(() => view.Breadcrumbs.Segments.Count == 2, because: "the path after the setting went on again");
	});

	[TestMethod]
	public void StartSettings_WithBothOff_CreateNeitherControl() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ScriptEditorSettings settings = new() { Breadcrumbs = false, StickyScroll = false };

		using ScriptEditorView view = fixture.CreateView(SymbolFeatures(), BuildScript(), settings: settings);

		Assert.IsFalse(view.RequireSession().Symbols.Required().HasBreadcrumbs);
		Assert.IsFalse(view.RequireSession().Symbols.Required().HasStickyScroll);
		Assert.AreEqual(Visibility.Collapsed, view.Breadcrumbs.Visibility);
	});

	/// <summary>
	/// Answers a section for every line that opens with a bracket, which holds the lines up to the next such line, and a function
	/// for every line that opens with <c>fn</c>, which holds the lines up to the next <c>end</c>.
	/// </summary>
	private sealed class SectionSymbolProvider : IDocumentSymbolProvider
	{
		public Task<IReadOnlyList<DocumentSymbol>?> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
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

			return Task.FromResult<IReadOnlyList<DocumentSymbol>?>(sections);
		}

		private static TextRange Range(int start, int end)
			=> TextRange.FromBounds(start, end);
	}
}
