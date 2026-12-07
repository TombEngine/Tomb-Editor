using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using Moq;
using Nickelony.CodeKit.Editor.LineStatus;
using Nickelony.CodeKit.Editor.Notifications;
using Nickelony.CodeKit.Editor.Overview;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TextRange = Nickelony.CodeKit.Text.TextRange;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The code scroll map of an editor (owner feedback 2, Q4): the strip sits beside the text, follows its settings, marks the diagnostics, the selection, the
/// bookmarks and the changed lines, takes its colours from the theme keys, and shows the minimap in front of it when it is asked for.
/// </summary>
[TestClass]
public class ScriptEditorOverviewTests
{
	private static readonly string s_text = string.Join('\n', Enumerable.Range(1, 200).Select(static number => $"line {number} of the script"));

	private static ScriptEditorView CreateShownView(ScriptEditorFixture fixture, LanguageFeatures? features = null, ScriptEditorSettings? settings = null, Action<ResourceDictionary>? resources = null)
	{
		ScriptEditorView view = fixture.CreateView(features ?? new LanguageFeatures(), s_text, settings: settings);

		fixture.Show(view, resources);

		return view;
	}

	private static async Task LetItRenderAsync()
		=> await WpfTest.IdleAsync();

	// The pixels of the ruler as it is drawn: the whole view is rendered (an element alone is not drawn before its parent is) and the strip is cut out of it.
	private static byte[] Capture(ScriptEditorView view, out int width, out int height)
	{
		view.UpdateLayout();

		int viewWidth = (int)Math.Ceiling(view.ActualWidth);
		int viewHeight = (int)Math.Ceiling(view.ActualHeight);
		RenderTargetBitmap bitmap = new(viewWidth, viewHeight, 96, 96, PixelFormats.Pbgra32);

		bitmap.Render(view);

		byte[] all = new byte[viewWidth * viewHeight * 4];

		bitmap.CopyPixels(all, viewWidth * 4, 0);

		Point origin = view.Overview.TransformToAncestor(view).Transform(new Point(0.0, 0.0));
		int left = (int)Math.Round(origin.X);
		int top = (int)Math.Round(origin.Y);

		width = (int)Math.Ceiling(view.Overview.ActualWidth);
		height = (int)Math.Ceiling(view.Overview.ActualHeight);

		byte[] pixels = new byte[width * height * 4];

		for (int y = 0; y < height; y++)
			Array.Copy(all, (((top + y) * viewWidth) + left) * 4, pixels, y * width * 4, width * 4);

		return pixels;
	}

	// Whether a pixel of the colour is in the rows between two fractions of the height.
	private static bool HasColor(byte[] pixels, int width, int height, Color color, double from, double to)
	{
		for (int y = (int)(height * from); y < (int)(height * to); y++)
		{
			for (int x = 0; x < width; x++)
			{
				int index = ((y * width) + x) * 4;

				if (Math.Abs(pixels[index + 2] - color.R) < 6 && Math.Abs(pixels[index + 1] - color.G) < 6 && Math.Abs(pixels[index] - color.B) < 6 && pixels[index + 3] > 200)
					return true;
			}
		}

		return false;
	}

	private static Mock<IDiagnosticsSource> CreateSource()
	{
		Mock<IDiagnosticsSource> source = new();

		source.Setup(static diagnostics => diagnostics.GetDiagnostics(It.IsAny<DocumentUri>())).Returns(DiagnosticsSnapshot.Empty);

		return source;
	}

	[TestMethod]
	public void TheStrip_SitsInTheColumnBesideTheEditor_AndIsShownByDefault() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture);

		Assert.AreEqual(Visibility.Visible, view.Overview.Visibility);
		Assert.AreEqual(1, Grid.GetColumn(view.Overview));
		Assert.AreEqual(0, Grid.GetColumn(view.Editor));
		Assert.IsTrue(view.Overview.ActualWidth > 0.0, "The strip has a width of its own, so the text keeps the rest.");
		Assert.IsTrue(view.Overview.IsMinimapShown, "The minimap is on by default.");
	});

	[TestMethod]
	public void TheMinimapOptions_StayInANarrowEditorByDefault_AndFollowTheSettings() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture);

		Assert.AreEqual(MinimapVisibilityMode.Always, view.Overview.MinimapOptions.Visibility, "The minimap is never hidden for a narrow editor.");
		Assert.IsFalse(view.Overview.MinimapOptions.RenderCharacters);

		MinimapOptions options = new()
		{
			Visibility = MinimapVisibilityMode.Automatic,
			RenderCharacters = true,
			Size = MinimapSizeMode.Fill,
			SliderVisibility = MinimapSliderVisibilityMode.MouseOver,
			Scale = 2
		};

		view.ApplySettings(ScriptEditorFixture.Settings with { MinimapOptions = options });

		Assert.AreEqual(options, view.Overview.MinimapOptions);
		Assert.IsTrue(view.Overview.IsMinimapShown);
	});

	[TestMethod]
	public void WhileTheStripIsShown_ItIsTheOnlyVerticalBar_AndTheHorizontalBarIsUntouched() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture);

		ScrollBarVisibility horizontal = view.Editor.HorizontalScrollBarVisibility;

		Assert.AreEqual(ScrollBarVisibility.Hidden, view.Editor.VerticalScrollBarVisibility, "The strip is the vertical bar, with or without the minimap.");

		view.ApplySettings(ScriptEditorFixture.Settings with { Minimap = false });

		Assert.AreEqual(ScrollBarVisibility.Hidden, view.Editor.VerticalScrollBarVisibility, "without the minimap");

		view.ApplySettings(ScriptEditorFixture.Settings with { OverviewRuler = false });

		Assert.AreEqual(TextEditor.VerticalScrollBarVisibilityProperty.GetMetadata(view.Editor).DefaultValue, view.Editor.VerticalScrollBarVisibility, "Without the strip the editor has its own bar, at its default.");

		view.ApplySettings(ScriptEditorFixture.Settings);

		Assert.AreEqual(ScrollBarVisibility.Hidden, view.Editor.VerticalScrollBarVisibility);
		Assert.AreEqual(horizontal, view.Editor.HorizontalScrollBarVisibility, "The horizontal bar is not touched.");
	});

	[TestMethod]
	public void TheWheel_StillScrollsTheEditor_WhileItsOwnBarIsHidden() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture);

		view.Editor.Text = string.Join("\n", Enumerable.Range(0, 400).Select(static i => "line " + i));
		view.UpdateLayout();

		Assert.AreEqual(ScrollBarVisibility.Hidden, view.Editor.VerticalScrollBarVisibility);
		Assert.IsTrue(view.Editor.ExtentHeight > view.Editor.ViewportHeight, "The document is longer than the view.");

		view.Editor.ScrollToVerticalOffset(300.0);
		view.UpdateLayout();

		Assert.AreEqual(300.0, view.Editor.VerticalOffset, 1.0, "Scrolling by code, as the wheel and the strip do, works with the bar hidden.");
	});

	[TestMethod]
	public void TheSettings_ShowAndHideTheStripAndTheMinimap_AtOnce() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture);

		view.ApplySettings(ScriptEditorFixture.Settings with { Minimap = false });

		Assert.IsFalse(view.Overview.IsMinimapShown);

		view.ApplySettings(ScriptEditorFixture.Settings with { OverviewRuler = false, Minimap = true });

		Assert.AreEqual(Visibility.Collapsed, view.Overview.Visibility);
		Assert.IsFalse(view.Overview.IsMinimapShown, "The minimap needs the strip.");

		view.ApplySettings(ScriptEditorFixture.Settings);

		Assert.AreEqual(Visibility.Visible, view.Overview.Visibility);
		Assert.IsTrue(view.Overview.IsMinimapShown, "The default is on.");
	});

	[TestMethod]
	public void ADiagnostic_IsMarkedAtItsPlaceInTheDocument_AndGoesWithIt() => WpfTest.Run(async () =>
	{
		Mock<IDiagnosticsSource> source = CreateSource();

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, new LanguageFeatures { DiagnosticsSource = source.Object });

		await LetItRenderAsync();

		// The fallback of the ruler for an error, the colour it draws when the theme gives none.
		Color error = Color.FromRgb(0xDC, 0x4C, 0x3C);
		byte[] before = Capture(view, out int width, out int height);

		Assert.IsFalse(HasColor(before, width, height, error, 0.0, 1.0), "No diagnostic, no mark.");

		int offset = view.Editor.Document.GetLineByNumber(100).Offset;

		source.Raise(static diagnostics => diagnostics.DiagnosticsChanged += null, source.Object, new DiagnosticsChangedEventArgs(view.DocumentUri!, [new Diagnostic(DiagnosticSeverity.Error, "Broken", new TextRange(offset, 4))], null));

		await WpfTest.WaitUntilAsync(() => view.RequireSession().Diagnostics.Required().Current.Count == 1, because: "the diagnostic");
		await LetItRenderAsync();

		byte[] after = Capture(view, out width, out height);

		Assert.IsTrue(HasColor(after, width, height, error, 0.35, 0.65), "Line 100 of 200 is in the middle of the strip.");
		Assert.IsFalse(HasColor(after, width, height, error, 0.0, 0.3), "Nothing near the top.");

		source.Raise(static diagnostics => diagnostics.DiagnosticsChanged += null, source.Object, new DiagnosticsChangedEventArgs(view.DocumentUri!, [], null));

		await WpfTest.WaitUntilAsync(() => view.RequireSession().Diagnostics.Required().Current.Count == 0, because: "the diagnostics to be cleared");
		await LetItRenderAsync();

		Assert.IsFalse(HasColor(Capture(view, out width, out height), width, height, error, 0.0, 1.0), "The mark goes with the diagnostic.");
	});

	[TestMethod]
	public void TheTracks_TakeTheirColoursFromTheThemeKeys() => WpfTest.Run(async () =>
	{
		Color selectionColor = Color.FromRgb(0x12, 0xAB, 0x34);
		Color bookmarkColor = Color.FromRgb(0xAB, 0x12, 0x34);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(
			fixture,
			resources: resources =>
			{
				resources[EditorResourceKeys.EditorSurfaceSelectionBrush] = new SolidColorBrush(selectionColor);
				resources[EditorResourceKeys.BookmarkMarginIconBrush] = new SolidColorBrush(bookmarkColor);
			});

		await LetItRenderAsync();

		// A mark of one line is thinner than a pixel and blends with what is behind it, so a test marks a run of lines.
		for (int line = 50; line <= 60; line++)
		{
			view.Editor.CaretOffset = view.Editor.Document.GetLineByNumber(line).Offset;
			view.ToggleBookmark();
		}

		view.Editor.Select(view.Editor.Document.GetLineByNumber(150).Offset, view.Editor.Document.GetLineByNumber(160).Offset - view.Editor.Document.GetLineByNumber(150).Offset);

		await LetItRenderAsync();

		byte[] pixels = Capture(view, out int width, out int height);

		Assert.IsTrue(HasColor(pixels, width, height, selectionColor, 0.65, 0.85), "The selected line is at three quarters of the strip, in the colour of the selection key.");
		Assert.IsTrue(HasColor(pixels, width, height, bookmarkColor, 0.15, 0.35), "The bookmark is at a quarter, in the colour of the bookmark key.");
		Assert.IsFalse(HasColor(pixels, width, height, selectionColor, 0.0, 0.5), "The selection is not marked where it is not.");
	});

	[TestMethod]
	public void ASelectionOfSeveralLines_IsMarkedOnEachOfThem_AndGoesWhenItIsCleared() => WpfTest.Run(async () =>
	{
		Color selectionColor = Color.FromRgb(0x12, 0xAB, 0x34);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, resources: resources => resources[EditorResourceKeys.EditorSurfaceSelectionBrush] = new SolidColorBrush(selectionColor));

		await LetItRenderAsync();

		int start = view.Editor.Document.GetLineByNumber(20).Offset;
		int end = view.Editor.Document.GetLineByNumber(120).Offset;

		view.Editor.Select(start, end - start);

		await LetItRenderAsync();

		byte[] selected = Capture(view, out int width, out int height);

		Assert.IsTrue(HasColor(selected, width, height, selectionColor, 0.15, 0.2));
		Assert.IsTrue(HasColor(selected, width, height, selectionColor, 0.45, 0.55));
		Assert.IsFalse(HasColor(selected, width, height, selectionColor, 0.75, 1.0));

		view.Editor.Select(0, 0);

		await LetItRenderAsync();

		Assert.IsFalse(HasColor(Capture(view, out width, out height), width, height, selectionColor, 0.0, 1.0));
	});

	[TestMethod]
	public void TheSelectionTrack_ReportsOnceForABurstOfSelections_AndOnlyWhenItsLinesChange() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture);

		await LetItRenderAsync();

		IChangeNotificationSource track = (IChangeNotificationSource)view.OverviewTracks.SelectionTrack;
		int reports = 0;

		track.Changed += (_, _) => reports++;

		// A drag raises the event with every mouse move: fifty moves along lines 20 to 30.
		int start = view.Editor.Document.GetLineByNumber(20).Offset;

		for (int step = 1; step <= 50; step++)
			view.Editor.Select(start, view.Editor.Document.GetLineByNumber(20 + (step % 11)).Offset - start + 1);

		Assert.AreEqual(0, reports, "Nothing is reported while the burst goes on.");

		await LetItRenderAsync();

		Assert.AreEqual(1, reports, "The burst is reported once.");

		// The same lines again, with other columns: the ruler has nothing to map again.
		view.Editor.Select(start + 2, 3);
		view.Editor.Select(start, view.Editor.Document.GetLineByNumber(20 + (50 % 11)).Offset - start + 5);

		await LetItRenderAsync();

		Assert.AreEqual(1, reports, "A selection of the lines that are marked already is no change.");

		view.Editor.Select(start, view.Editor.Document.GetLineByNumber(40).Offset - start + 1);

		await LetItRenderAsync();

		Assert.AreEqual(2, reports);
	});

	[TestMethod]
	public void TheSelectionTrack_AnswersTheLinesAsARange_AndLeavesTheLineWhereTheSelectionEndsAlone() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture);

		await LetItRenderAsync();

		ILineStatusSource track = view.OverviewTracks.SelectionTrack;
		TextDocument document = view.Editor.Document;

		view.Editor.Select(document.GetLineByNumber(10).Offset + 3, 5);

		CollectionAssert.AreEqual(new[] { 10 }, track.GetMarkedLineNumbers().ToArray());

		// Whole lines 10 to 12 end where line 13 begins: line 13 is not selected.
		view.Editor.Select(document.GetLineByNumber(10).Offset, document.GetLineByNumber(13).Offset - document.GetLineByNumber(10).Offset);

		CollectionAssert.AreEqual(new[] { 10, 11, 12 }, track.GetMarkedLineNumbers().ToArray());

		view.Editor.SelectAll();

		IReadOnlyList<int> all = track.GetMarkedLineNumbers();

		Assert.AreEqual(200, all.Count);
		Assert.AreEqual(1, all[0]);
		Assert.AreEqual(200, all[^1]);
		Assert.IsNotInstanceOfType(all, typeof(List<int>), "A selection of the whole file holds no list of its lines.");

		view.Editor.Select(0, 0);

		Assert.AreEqual(0, track.GetMarkedLineNumbers().Count);
	});

	[TestMethod]
	public void ASwitchOfTheTheme_RepaintsTheTracksThroughTheKeysTheRulerResolves() => WpfTest.Run(async () =>
	{
		Color first = Color.FromRgb(0x12, 0xAB, 0x34);
		Color second = Color.FromRgb(0x34, 0x12, 0xAB);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(
			fixture,
			resources: resources =>
			{
				resources[EditorResourceKeys.EditorSurfaceSelectionBrush] = new SolidColorBrush(first);
				resources[EditorResourceKeys.BookmarkMarginIconBrush] = new SolidColorBrush(first);
				resources[EditorResourceKeys.ChangeMarkerMarginMarkerBrush] = new SolidColorBrush(first);
			});

		await LetItRenderAsync();

		ResourceDictionary theme = Window.GetWindow(view)!.Resources;

		theme[EditorResourceKeys.EditorSurfaceSelectionBrush] = new SolidColorBrush(second);
		theme[EditorResourceKeys.BookmarkMarginIconBrush] = new SolidColorBrush(second);
		theme[EditorResourceKeys.ChangeMarkerMarginMarkerBrush] = new SolidColorBrush(second);

		await LetItRenderAsync();

		view.Editor.Select(view.Editor.Document.GetLineByNumber(100).Offset, view.Editor.Document.GetLineByNumber(120).Offset - view.Editor.Document.GetLineByNumber(100).Offset);

		await LetItRenderAsync();

		Assert.IsTrue(HasColor(Capture(view, out int width, out int height), width, height, second, 0.45, 0.65), "The selection takes the colour of the new theme.");
	});

	[TestMethod]
	public void TheMinimap_IsColouredFromTheTokensOfTheGrammar_AndFollowsAGrammarThatChanges() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, settings: ScriptEditorFixture.Settings with { Minimap = true });

		await LetItRenderAsync();

		Assert.IsTrue(view.Overview.IsMinimapShown);
		Assert.IsNotNull(view.Overview.ColorSource, "The fake language has a grammar, so its session colours the minimap.");

		view.Attach(view.DocumentUri!, new LanguageFeatures(), fixture.CreateLanguage("other", ScriptEditorFixture.DefaultConfiguration, withGrammar: false));

		Assert.IsNull(view.Overview.ColorSource, "A language with no grammar has no tokens: the minimap is one colour.");
	});
}
