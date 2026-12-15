using ICSharpCode.AvalonEdit.Editing;
using Moq;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The settings that the editor host owns (the editor settings of the old studio plus the switches of the features): the defaults
/// are those of the old editors, and every setting takes effect at once, without a new attach.
/// </summary>
[TestClass]
public class ScriptEditorSettingsTests
{
	private const string AllPairs = """
		{
		  "comments": { "lineComment": ";" },
		  "autoClosingPairs": [
		    { "open": "(", "close": ")" },
		    { "open": "{", "close": "}" },
		    { "open": "[", "close": "]" },
		    { "open": "\"", "close": "\"" }
		  ]
		}
		""";

	[TestMethod]
	public void TheDefaults_AreThoseOfTheOldEditors()
	{
		ScriptEditorSettings settings = ScriptEditorSettings.Default;

		Assert.AreEqual("Consolas", settings.FontFamily);
		Assert.AreEqual(16.0, settings.FontSize);
		Assert.AreEqual(256, settings.UndoStackSize);
		Assert.IsTrue(settings.AutocompleteEnabled);
		Assert.IsTrue(settings.LiveErrorUnderlining);
		Assert.IsTrue(settings.AutoCloseParentheses && settings.AutoCloseBraces && settings.AutoCloseBrackets && settings.AutoCloseQuotes);
		Assert.IsFalse(settings.WordWrap);
		Assert.IsTrue(settings.HighlightCurrentLine);
		Assert.IsTrue(settings.ShowLineNumbers);
		Assert.IsFalse(settings.ShowVisualSpaces || settings.ShowVisualTabs);
	}

	[TestMethod]
	public void ANewView_StartsWithTheSettingsItIsGiven() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();

		ScriptEditorSettings settings = new()
		{
			FontFamily = "Courier New",
			FontSize = 20.0,
			UndoStackSize = 64,
			WordWrap = true,
			HighlightCurrentLine = false,
			ShowLineNumbers = false,
			ShowVisualSpaces = true,
			ShowVisualTabs = true
		};

		using ScriptEditorView view = fixture.CreateDetachedView(settings: settings);

		Assert.AreEqual("Courier New", view.Editor.FontFamily.Source);
		Assert.AreEqual(20.0, view.Editor.FontSize);
		Assert.AreEqual(20.0, view.Behaviors.BaseFontSize);
		Assert.AreEqual(64, view.Editor.Document.UndoStack.SizeLimit);
		Assert.IsTrue(view.Editor.WordWrap);
		Assert.IsFalse(view.Editor.Options.HighlightCurrentLine);
		Assert.IsFalse(view.Editor.ShowLineNumbers);
		Assert.IsTrue(view.Editor.Options.ShowSpaces);
		Assert.IsTrue(view.Editor.Options.ShowTabs);
	});

	[TestMethod]
	public void ADefaultView_ShowsLineNumbersAndHighlightsTheCurrentLineAsTheOldEditorsDid() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateDetachedView(settings: ScriptEditorSettings.Default);

		Assert.IsTrue(view.Editor.ShowLineNumbers);
		Assert.IsTrue(view.Editor.Options.HighlightCurrentLine);
		Assert.AreEqual("Consolas", view.Editor.FontFamily.Source);
		Assert.AreEqual(16.0, view.Editor.FontSize);
	});

	[TestMethod]
	public void ApplySettings_ChangesTheLookOfTheTextAtOnce() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, "text");

		view.ApplySettings(ScriptEditorSettings.Default with
		{
			FontFamily = "Courier New",
			FontSize = 24.0,
			UndoStackSize = 32,
			WordWrap = true,
			HighlightCurrentLine = true,
			ShowLineNumbers = false,
			ShowVisualSpaces = true,
			ShowVisualTabs = true
		});

		Assert.AreEqual("Courier New", view.Editor.FontFamily.Source);
		Assert.AreEqual(24.0, view.Editor.FontSize);
		Assert.AreEqual(32, view.Editor.Document.UndoStack.SizeLimit);
		Assert.IsTrue(view.Editor.WordWrap);
		Assert.IsTrue(view.Editor.Options.HighlightCurrentLine);
		Assert.IsFalse(view.Editor.ShowLineNumbers);
		Assert.IsTrue(view.Editor.Options.ShowSpaces);
		Assert.IsTrue(view.Editor.Options.ShowTabs);
		Assert.AreEqual(24.0, view.Settings.FontSize);
	});

	[TestMethod]
	public void TheLineNumbers_ComeBackBehindTheBookmarkFlags() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, "text", settings: ScriptEditorSettings.Default);

		view.ApplySettings(ScriptEditorSettings.Default with { ShowLineNumbers = false });

		Assert.IsFalse(view.Editor.TextArea.LeftMargins.OfType<LineNumberMargin>().Any());

		view.ApplySettings(ScriptEditorSettings.Default);

		List<Type> margins = [.. view.Editor.TextArea.LeftMargins.Select(static margin => margin.GetType())];

		Assert.IsTrue(margins.IndexOf(typeof(LineNumberMargin)) > margins.FindIndex(static type => type.Name == "BookmarkMargin"), "the flags stay at the left end");
	});

	[TestMethod]
	public void TheGutter_HasNoDottedLine_AKeptSpacerLast_AndAToggleOfTheNumbersMovesNothingElse() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, "text", settings: ScriptEditorSettings.Default);

		var margins = view.Editor.TextArea.LeftMargins;

		await WpfTest.WaitUntilAsync(() => !margins.Any(DottedLineMargin.IsDottedLineMargin) && margins[^1] is System.Windows.Controls.Border, because: "the gutter reshaped the margins");

		view.ApplySettings(ScriptEditorSettings.Default with { ShowLineNumbers = false });
		view.ApplySettings(ScriptEditorSettings.Default);

		await WpfTest.WaitUntilAsync(() => !margins.Any(DottedLineMargin.IsDottedLineMargin) && margins[^1] is System.Windows.Controls.Border, because: "the gutter reshaped the margins again");

		List<Type> types = [.. margins.Select(static margin => margin.GetType())];
		int bookmarks = types.FindIndex(static type => type.Name == "BookmarkMargin");
		int numbers = types.FindIndex(static type => type.Name == "ActiveLineNumberMargin");

		Assert.AreEqual(1, types.Count(static type => type.Name == "BookmarkMargin"), "the flags are still one margin");
		Assert.AreEqual(1, types.Count(static type => type.Name == "ChangeMarkerMargin"), "the change bars are still one margin");
		Assert.IsTrue(bookmarks >= 0 && numbers > bookmarks, "the numbers sit behind the flags");
		Assert.IsTrue(view.Editor.Options.AllowScrollBelowDocument, "the text scrolls past its last line");
	});

	[TestMethod]
	public void TheZoom_ScalesTheFontSizeOfTheSettings_AndResetGoesBack() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, settings: ScriptEditorSettings.Default);

		int raised = 0;

		view.ZoomChanged += (_, _) => raised++;

		Assert.AreEqual(100, view.ZoomLevel);

		view.ZoomIn();

		Assert.IsTrue(view.ZoomLevel > 100, "zoomed in");
		Assert.AreEqual(1, raised);

		view.ZoomOut();
		view.ZoomOut();

		Assert.IsTrue(view.ZoomLevel < 100, "zoomed out");
		Assert.AreEqual(3, raised);

		view.ResetZoom();

		Assert.AreEqual(100, view.ZoomLevel);
		Assert.AreEqual(16.0, view.Editor.FontSize);
		Assert.AreEqual(4, raised);

		view.ResetZoom();

		Assert.AreEqual(4, raised, "a reset of an editor that is not zoomed changes nothing");
	});

	[TestMethod]
	public void ANewFontSize_KeepsTheZoomLevel() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, settings: ScriptEditorSettings.Default);

		view.ZoomIn();

		int zoomed = view.ZoomLevel;
		double zoomedFontSize = view.Editor.FontSize;

		view.ApplySettings(ScriptEditorSettings.Default with { FontSize = 24.0 });

		Assert.AreEqual(24.0, view.Behaviors.BaseFontSize);
		Assert.AreEqual(zoomed, view.ZoomLevel, "the text stays a step larger");
		Assert.AreEqual(24.0 * zoomedFontSize / 16.0, view.Editor.FontSize, 0.001);

		view.ResetZoom();

		Assert.AreEqual(24.0, view.Editor.FontSize, "a reset returns to the font size of the settings");
	});

	[TestMethod]
	public void TheZoomCommands_AreOnTheNeutralInterfaceToo() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None);

		TombLib.Scripting.Editing.IScriptEditorCommands commands = view;
		int raised = 0;

		commands.ZoomChanged += (_, _) => raised++;
		commands.ZoomIn();
		commands.ResetZoom();

		Assert.AreEqual(2, raised);
		Assert.AreEqual(100, commands.ZoomLevel);
	});

	[DataTestMethod]
	[DataRow("(", true, false, false, false, "()", "(")]
	[DataRow("{", false, true, false, false, "{}", "{")]
	[DataRow("[", false, false, true, false, "[]", "[")]
	[DataRow("\"", false, false, false, true, "\"\"", "\"")]
	public void EachAutoClosingSwitch_TurnsOffItsOwnPairOnly(string typed, bool parentheses, bool braces, bool brackets, bool quotes, string closed, string notClosed) => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ScriptEditorFixture.FakeLanguage language = fixture.CreateLanguage("pairs", AllPairs);
		ScriptEditorSettings onlyThis = ScriptEditorSettings.Default with
		{
			AutoCloseParentheses = parentheses,
			AutoCloseBraces = braces,
			AutoCloseBrackets = brackets,
			AutoCloseQuotes = quotes
		};

		using ScriptEditorView view = new("pairs #1", language, fixture.Resources, settings: onlyThis);

		EditorInput.Type(view.Editor, typed);

		Assert.AreEqual(closed, view.Editor.Text, "the pair whose switch is on is closed");

		// The same keystroke with its switch off closes nothing, live.
		view.Editor.Text = string.Empty;
		view.ApplySettings(ScriptEditorSettings.Default with { AutoCloseParentheses = false, AutoCloseBraces = false, AutoCloseBrackets = false, AutoCloseQuotes = false });

		EditorInput.Type(view.Editor, typed);

		Assert.AreEqual(notClosed, view.Editor.Text, "the pair whose switch is off is not closed");
	});

	[TestMethod]
	public void ASwitch_NeverAddsAPairThatTheLanguageConfigurationLacks() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(LanguageFeatures.None, settings: ScriptEditorSettings.Default);

		// The fake language closes only square brackets.
		EditorInput.Type(view.Editor, "{(\"");

		Assert.AreEqual("{(\"", view.Editor.Text);
	});

	[TestMethod]
	public void AutocompleteEnabled_TurnsTheCompletionOffAndOnLive() => WpfTest.Run(async () =>
	{
		Mock<ICompletionProvider> provider = new();

		provider.Setup(static completion => completion.GetCompletionItemsAsync(It.IsAny<CompletionRequest>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync([new CompletionItem("alpha")]);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Completion = provider.Object }, "al");

		fixture.Show(view);
		view.Editor.CaretOffset = 2;

		Assert.IsNotNull(view.Session?.Completion);

		view.ApplySettings(ScriptEditorSettings.Default with { AutocompleteEnabled = false });

		Assert.IsNull(view.Session?.Completion, "the controller is gone");
		Assert.IsFalse(await view.RequestCompletionAsync());
		provider.Verify(static completion => completion.GetCompletionItemsAsync(It.IsAny<CompletionRequest>(), It.IsAny<CancellationToken>()), Times.Never);

		view.ApplySettings(ScriptEditorSettings.Default);

		Assert.IsNotNull(view.Session?.Completion);

		await view.RequestCompletionAsync();

		provider.Verify(static completion => completion.GetCompletionItemsAsync(It.IsAny<CompletionRequest>(), It.IsAny<CancellationToken>()), Times.AtLeastOnce);
	});

	[TestMethod]
	public void LiveErrorUnderlining_TurnsTheDiagnosticsAndWhatNeedsThemOffAndOnLive() => WpfTest.Run(() =>
	{
		Mock<IDiagnosticsSource> source = new();

		source.Setup(static diagnostics => diagnostics.GetDiagnostics(It.IsAny<DocumentUri>())).Returns(DiagnosticsSnapshot.Empty);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { DiagnosticsSource = source.Object }, "text");

		Assert.IsNotNull(view.Session?.Diagnostics);
		Assert.IsNotNull(view.Session?.Hover, "a diagnostic shows under the pointer, so a file that is only checked gets the popup");

		view.ApplySettings(ScriptEditorSettings.Default with { LiveErrorUnderlining = false });

		Assert.IsNull(view.Session?.Diagnostics, "no squiggles");
		Assert.IsNull(view.Session?.Hover, "and no popup that only the diagnostic would have");

		view.ApplySettings(ScriptEditorSettings.Default);

		Assert.IsNotNull(view.Session?.Diagnostics);
		Assert.IsNotNull(view.Session?.Hover);
	});

	[TestMethod]
	public void HoverDelay_TakesEffectLive_WithoutANewAttach() => WpfTest.Run(() =>
	{
		Mock<IHoverProvider> provider = new();

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Hover = provider.Object }, "text");

		Features.HoverFeature? hover = view.Session?.Hover;

		Assert.IsNotNull(hover);
		Assert.IsNull(hover.RestDelay, "the library default");

		var before = hover.PointerController;

		view.ApplySettings(ScriptEditorSettings.Default with { HoverDelay = TimeSpan.FromMilliseconds(80) });

		Assert.AreSame(hover, view.Session?.Hover, "the popup stays, and so does the pointer controller, which takes the delay while it lives");
		Assert.AreEqual(TimeSpan.FromMilliseconds(80), hover.RestDelay);
		Assert.AreSame(before, hover.PointerController);
		Assert.AreEqual(TimeSpan.FromMilliseconds(80), hover.PointerController.RestDelay);

		view.ApplySettings(ScriptEditorSettings.Default);

		Assert.IsNull(hover.RestDelay, "the library default");
		Assert.AreEqual(TimeSpan.FromMilliseconds(400), hover.PointerController.RestDelay, "no delay of the host is the default of the library, not no hover");

		view.ApplySettings(ScriptEditorSettings.Default with { HoverDelay = TimeSpan.FromMilliseconds(80) });

		var after = hover.PointerController;

		view.ApplySettings(ScriptEditorSettings.Default with { HoverDelay = TimeSpan.FromMilliseconds(80), WordWrap = true });

		Assert.AreSame(after, hover.PointerController, "a setting that does not concern the hover leaves it alone");
	});

	[TestMethod]
	public void ASettingThatDoesNotConcernAFeature_LeavesItsControllerAlone() => WpfTest.Run(() =>
	{
		Mock<ICompletionProvider> provider = new();

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { Completion = provider.Object }, "text");

		Features.CompletionFeature? completion = view.Session?.Completion;

		view.ApplySettings(ScriptEditorSettings.Default with { FontSize = 20.0, WordWrap = true });

		Assert.IsNotNull(completion);
		Assert.AreSame(completion, view.Session?.Completion);
	});
}
