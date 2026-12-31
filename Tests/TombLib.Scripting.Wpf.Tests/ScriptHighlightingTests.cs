using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Wpf.Highlighting;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The syntax highlighting of the editor host, on the grammar that the IrisScript language ships: the colors of the theme reach
/// the text, a loaded document is never on show as plain text, and typing is colored in the first frame.
/// </summary>
[TestClass]
public class ScriptHighlightingTests
{
	private const string SectionColor = ScriptHighlightingTestsTheme.SectionColor;
	private const string CommandColor = ScriptHighlightingTestsTheme.CommandColor;
	private const string ValueColor = ScriptHighlightingTestsTheme.ValueColor;
	private const string CommentColor = ScriptHighlightingTestsTheme.CommentColor;
	private const string MnemonicColor = ScriptHighlightingTestsTheme.MnemonicColor;

	private static readonly ScriptResourceLocator s_resources = new(AppContext.BaseDirectory);

	private static readonly string[] s_themeColors = [SectionColor, CommandColor, ValueColor, CommentColor, MnemonicColor];

	[TestMethod]
	public void Load_RightAfterTheViewWasCreated_ColorsTheFirstLine() => WpfTest.Run(async () =>
	{
		// A session that started on the empty document and saw its text replaced at once kept the first line as it was tokenized empty
		// (a fixed defect of the library). The host starts the session as soon as it has the grammar, on the empty document, as the library now
		// allows, so this test keeps the fix honest.
		List<string> failures = [];

		for (int i = 0; i < 40; i++)
		{
			using Harness harness = new("[Level]\nName= Caves ; note\nCustomize= CUST_KEEP_LARA_HP");

			DateTime end = DateTime.UtcNow.AddSeconds(3);

			while (!harness.AllNonBlankLinesColored() && DateTime.UtcNow < end)
				await Task.Delay(10);

			if (!harness.AllNonBlankLinesColored())
				failures.Add($"load {i}: the line colours are {harness.ColorAt("[Level]")}, {harness.ColorAt("Name")}, {harness.ColorAt("CUST_KEEP_LARA_HP")}");
		}

		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
	});

	[TestMethod]
	public void Theme_ColorsTheTextOfTheGrammarOfTheLanguage() => WpfTest.Run(async () =>
	{
		using Harness harness = new("[Level]\nName= Caves ; note\nCustomize= CUST_KEEP_LARA_HP");

		await harness.WaitForColorsAsync();

		Assert.IsTrue(harness.View.Highlighting.IsHighlighting);
		Assert.AreEqual(SectionColor, harness.ColorAt("[Level]"));
		Assert.AreEqual(CommandColor, harness.ColorAt("Name"));
		Assert.AreEqual(ValueColor, harness.ColorAt("Caves"));
		Assert.AreEqual(CommentColor, harness.ColorAt("; note"));
		Assert.AreEqual(MnemonicColor, harness.ColorAt("CUST_KEEP_LARA_HP"));
	});

	[TestMethod]
	public void Theme_ANewOne_RecolorsTheTextWithoutTokenizingItAgain() => WpfTest.Run(async () =>
	{
		using Harness harness = new("[Level]\nName= Caves");

		await harness.WaitForColorsAsync();

		Assert.AreEqual(SectionColor, harness.ColorAt("[Level]"));

		harness.View.Theme = Harness.CreateTheme(sectionColor: "#112233");

		await WpfTest.WaitUntilAsync(() => harness.ColorAt("[Level]") == "#112233", because: "the new section colour");
	});

	[TestMethod]
	public void TheColorsOfAHint_UseOneResolverForATheme_AndANewThemeGetsANewOne() => WpfTest.Run(async () =>
	{
		using Harness harness = new("[Level]\nName= Caves");

		await harness.WaitForColorsAsync();

		Highlighting.SyntaxHighlightingFeature highlighting = harness.View.Highlighting;

		for (int i = 0; i < 5; i++)
			Assert.IsTrue(harness.View.GetSyntaxColors("[Level]").Count > 0, "The hint is coloured.");

		Assert.AreEqual(1, highlighting.HintResolverCount, "The resolver and its cache serve every call of one theme.");
		Assert.AreEqual(SectionColor, ColorOfFirstPart(harness.View.GetSyntaxColors("[Level]")));

		harness.View.Theme = Harness.CreateTheme(sectionColor: "#112233");

		Assert.AreEqual("#112233", ColorOfFirstPart(harness.View.GetSyntaxColors("[Level]")), "A new theme recolours the hint at once.");
		Assert.AreEqual(2, highlighting.HintResolverCount, "One resolver for the new theme.");

		static string ColorOfFirstPart(IReadOnlyList<TombLib.Scripting.Wpf.Highlighting.ScriptTextColor> colors)
			=> "#" + colors[0].Color.R.ToString("X2", System.Globalization.CultureInfo.InvariantCulture) + colors[0].Color.G.ToString("X2", System.Globalization.CultureInfo.InvariantCulture) + colors[0].Color.B.ToString("X2", System.Globalization.CultureInfo.InvariantCulture);
	});

	[TestMethod]
	public void Theme_Null_LeavesTheTextInTheColorOfTheEditor() => WpfTest.Run(async () =>
	{
		using Harness harness = new("[Level]\nName= Caves");

		await harness.WaitForColorsAsync();

		harness.View.Theme = null;

		await WpfTest.WaitUntilAsync(() => !s_themeColors.Contains(harness.ColorAt("[Level]")), because: "the colours to go");
	});

	[TestMethod]
	public void LoadingAFiveThousandLineScript_ShowsNoUnhighlightedFrame() => WpfTest.Run(async () =>
	{
		using Harness harness = new(string.Empty);

		await harness.IdleAsync();

		string script = BuildScript(5000);

		// The document is shown the moment its text arrives, as the studio's document view does it.
		harness.View.Editor.Text = script;

		Assert.IsTrue(harness.View.Highlighting.IsHidden, "a loaded document is hidden until the lines on show are tokenized");

		await harness.WaitUntilRevealedAsync();
		await harness.IdleAsync();

		Assert.AreEqual(0, harness.UnhighlightedFrames, "a frame showed text that was not coloured yet: " + string.Join(" / ", harness.Diagnostics));
		Assert.IsTrue(harness.FramesAfterReveal > 0, "the editor drew frames after the reveal");
		Assert.IsTrue(harness.AllNonBlankLinesColored(), "every line on show is coloured");
		Assert.AreEqual(1.0, harness.View.Editor.Opacity);
	});

	[TestMethod]
	public void LoadingAScriptWithTheCaretFarDown_ShowsNoUnhighlightedFrame() => WpfTest.Run(async () =>
	{
		using Harness harness = new(string.Empty);

		await harness.IdleAsync();

		string script = BuildScript(5000);

		// The studio restores the caret in the same pass as the text, so the tokenizer has to reach line 4000 from the top.
		harness.View.Editor.Text = script;
		harness.View.Editor.CaretOffset = harness.View.Editor.Document.GetLineByNumber(4000).Offset;
		harness.View.Editor.ScrollToLine(4000);

		await harness.WaitUntilRevealedAsync();
		await harness.IdleAsync();

		Assert.AreEqual(0, harness.UnhighlightedFrames, "a frame showed text that was not coloured yet: " + string.Join(" / ", harness.Diagnostics));
		Assert.IsTrue(harness.AllNonBlankLinesColored(), "every line on show is coloured");
		Assert.IsTrue(harness.View.Editor.TextArea.TextView.VisualLines[0].FirstDocumentLine.LineNumber > 3000, "the view shows the end of the script");
	});

	[TestMethod]
	public void LoadingASmallScript_NeverHidesTheEditor() => WpfTest.Run(async () =>
	{
		using Harness harness = new(string.Empty);

		await harness.IdleAsync();

		harness.View.Editor.Text = BuildScript(200);

		Assert.IsFalse(harness.View.Highlighting.IsHidden, "a small script tokenizes in a frame, so there is no flash to hide");
		Assert.AreEqual(1.0, harness.View.Editor.Opacity);
	});

	[TestMethod]
	public void Typing_NeverHidesTheEditor() => WpfTest.Run(async () =>
	{
		using Harness harness = new(BuildScript(5000));

		await harness.WaitUntilRevealedAsync();

		harness.View.Editor.CaretOffset = harness.View.Editor.Document.GetLineByNumber(2500).Offset;

		for (int i = 0; i < 40; i++)
		{
			harness.View.Editor.TextArea.PerformTextInput("Customize= CUST_KEEP_LARA_HP, 4, 248, 2195\n"[i % 20].ToString());

			Assert.IsFalse(harness.View.Highlighting.IsHidden);
		}
	});

	// It measures frames, which a shared CI runner cannot hold steady, so CI leaves the Performance category to a person.
	[TestMethod]
	[TestCategory("Performance")]
	public void Typing_ColorsTheTypedLettersInTheFirstFrame() => WpfTest.Run(async () =>
	{
		using Harness harness = new(BuildScript(5000));

		await harness.WaitUntilRevealedAsync();
		await harness.IdleAsync();

		TypingResult result = await harness.TypeAsync(lineNumber: 2500, "Customize= CUST_KEEP_LARA_HP, 4, 248, 2195\nAddEffect= 12, ADD_SMOKE, FADD_NONE, 7\n; a comment about the effect\n");

		// The tokenizer finishes the line in under a millisecond, long before the next frame; a loaded machine may lose a frame now
		// and then, so the check allows a few letters, and the whole text must be colored once the tokenizer has caught up.
		Assert.IsTrue(result.Letters > 60, "the test typed letters");
		Assert.IsTrue(result.ColoredInFirstFrame >= result.Letters * 0.9, $"{result.ColoredInFirstFrame} of {result.Letters} typed letters were coloured in the first frame");
		Assert.IsTrue(result.AllColoredAtTheEnd, "every typed letter is coloured once the tokenizer has caught up");
	});

	[TestMethod]
	public void ALoad_ThatTheTokenizerNeverReports_IsShownByTheTimeout() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		RecordingLogger logger = new();
		TextEditor editor = new();

		// The tokenizer never answers for the lines on show, so only the timeout can show the editor.
		using SyntaxHighlightingFeature highlighting = new(editor, logger, TimeSpan.FromMilliseconds(150)) { ViewportTokenizedProbe = static () => false };

		Assert.IsTrue(highlighting.SetGrammar(fixture.Language.Assets.ResolveGrammar(fixture.Resources)));

		editor.Text = new string('x', SyntaxHighlightingFeature.LoadThreshold * 2);

		Assert.IsTrue(highlighting.IsHidden, "a load of that size hides the editor");
		Assert.AreEqual(0.0, editor.Opacity);

		await WpfTest.WaitUntilAsync(() => !highlighting.IsHidden, TimeSpan.FromSeconds(5), "the timeout to show the editor");

		Assert.AreEqual(1.0, editor.Opacity);
		Assert.AreEqual(1, logger.Informations.Count, "the early reveal is logged");
		StringAssert.Contains(logger.Informations[0], "shown before");
	});

	[TestMethod]
	public void ALoad_ThatIsTokenizedInTime_IsShownByTheCheckAndNotByTheTimeout() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		RecordingLogger logger = new();
		TextEditor editor = new();

		using SyntaxHighlightingFeature highlighting = new(editor, logger, TimeSpan.FromSeconds(20)) { ViewportTokenizedProbe = static () => true };

		Assert.IsTrue(highlighting.SetGrammar(fixture.Language.Assets.ResolveGrammar(fixture.Resources)));

		editor.Text = new string('x', SyntaxHighlightingFeature.LoadThreshold * 2);

		await WpfTest.WaitUntilAsync(() => !highlighting.IsHidden, TimeSpan.FromSeconds(5), "the check to show the editor");

		Assert.AreEqual(1.0, editor.Opacity);
		Assert.AreEqual(0, logger.Informations.Count, "nothing was shown early");
	});

	[TestMethod]
	public void MissingGrammar_ShowsPlainText_AndNeverHidesTheEditor() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = new("script.txt #1", fixture.CreateLanguage("nogrammar", ScriptEditorFixture.DefaultConfiguration, withGrammar: false), fixture.Resources);

		view.Editor.Text = BuildScript(1000);

		Assert.IsFalse(view.Highlighting.IsHighlighting, "the language has no grammar file");
		Assert.IsFalse(view.Highlighting.IsHidden);
		Assert.AreEqual(1.0, view.Editor.Opacity);

		await Task.CompletedTask;
	});

	[TestMethod]
	public void Attach_WithAnotherLanguage_StartsItsGrammar() => WpfTest.Run(async () =>
	{
		using Harness harness = new("[Level]\nName= Caves");

		await harness.WaitForColorsAsync();

		Lua.LuaLanguage lua = new();

		harness.View.Editor.Text = "local x = 1 -- note";
		harness.View.Attach(ScriptEditorFixtureUri, TombLib.Scripting.Languages.LanguageFeatures.None, lua);

		await WpfTest.WaitUntilAsync(() => harness.ColorAt("-- note") == CommentColor, because: "the comment colour of the Lua grammar");
	});

	[TestMethod]
	public void Dispose_RemovesTheColorsAndStopsTheTokenizer() => WpfTest.Run(async () =>
	{
		Harness harness = new("[Level]");

		await harness.WaitForColorsAsync();

		ScriptEditorView view = harness.View;
		Assert.AreEqual(1, view.Editor.TextArea.TextView.LineTransformers.Count(static transformer => transformer.GetType().Name == "TextMateColorizer"));

		harness.Dispose();

		Assert.AreEqual(0, view.Editor.TextArea.TextView.LineTransformers.Count(static transformer => transformer.GetType().Name == "TextMateColorizer"));
		Assert.IsFalse(view.Highlighting.IsHighlighting);
	});

	[TestMethod]
	public void GrammarCache_ReadsAFileOnce_AndAgainWhenItChanged()
	{
		string path = Path.Combine(Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N"), "g.tmLanguage.json");

		Directory.CreateDirectory(Path.GetDirectoryName(path).Required());

		try
		{
			File.WriteAllText(path, """{ "scopeName": "source.one", "patterns": [] }""");

			var first = ScriptGrammarCache.TryGet(path, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
			var second = ScriptGrammarCache.TryGet(path, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);

			Assert.IsNotNull(first);
			Assert.AreSame(first, second, "one read serves every editor");

			File.WriteAllText(path, """{ "scopeName": "source.two", "patterns": [] }""");
			File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(5));

			var third = ScriptGrammarCache.TryGet(path, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);

			Assert.AreEqual("source.two", third?.GetScopeName());
		}
		finally
		{
			Directory.Delete(Path.GetDirectoryName(path).Required(), recursive: true);
		}
	}

	[TestMethod]
	public void GrammarCache_AMissingOrBrokenFile_GivesNullAndLogsTheReason()
	{
		string folder = Path.Combine(Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(folder);
		string broken = Path.Combine(folder, "broken.tmLanguage.json");

		try
		{
			File.WriteAllText(broken, "{ not json");

			RecordingLogger logger = new();

			Assert.IsNull(ScriptGrammarCache.TryGet(Path.Combine(folder, "missing.tmLanguage.json"), logger));
			Assert.IsNull(ScriptGrammarCache.TryGet(broken, logger));
			Assert.AreEqual(2, logger.Warnings);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	[TestMethod]
	public void GrammarCache_APathTheFileSystemRefuses_GivesNullAndLogsTheReason()
	{
		RecordingLogger logger = new();

		// A NUL in the path is refused by the file system before any file is looked at, as an access error or a too long path would be.
		Assert.IsNull(ScriptGrammarCache.TryGet("grammar" + (char)0 + ".tmLanguage.json", logger));
		Assert.AreEqual(1, logger.Warnings);
	}

	private static readonly Nickelony.Toolkit.LocalPaths.DocumentUri ScriptEditorFixtureUri = Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(@"C:\Scripts\script.txt");

	// Sections, commands with mnemonics, values, hex numbers and comments, as in a real script.
	private static string BuildScript(int lineCount)
	{
		StringBuilder text = new();
		int line = 0;

		while (line < lineCount)
		{
			text.Append("[Level]\n");
			text.Append("Name= Caves ").Append(line).Append('\n');
			text.Append("Level= DATA\\CAVES, 105\n");
			text.Append("Customize= CUST_KEEP_LARA_HP, 4, $248, 2195\n");
			text.Append("AddEffect= 12, ADD_SMOKE, FADD_NONE, 7, -59, 235\n");
			text.Append("; a comment about the effect\n");
			text.Append('\n');
			line += 7;
		}

		return text.ToString();
	}

	private sealed class RecordingLogger : Microsoft.Extensions.Logging.ILogger
	{
		public int Warnings { get; private set; }

		public List<string> Informations { get; } = [];

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
			=> null;

		public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

		public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (logLevel == Microsoft.Extensions.Logging.LogLevel.Warning)
				Warnings++;

			if (logLevel == Microsoft.Extensions.Logging.LogLevel.Information)
				Informations.Add(formatter(state, exception));
		}
	}

	/// <summary>
	/// An IrisScript editor in a window outside the screen with a theme of known colors, and a count of the frames that showed
	/// text before its colors.
	/// </summary>
	private sealed class Harness : IDisposable
	{
		private readonly Window _window;
		private int _revealedFrames;
		private bool _disposed;

		public Harness(string text)
		{
			View = new ScriptEditorView("script.txt #1", new IrisScriptLanguage(), s_resources);
			View.Theme = CreateTheme();
			View.Editor.Text = text;
			View.Attach(ScriptEditorFixtureUri, TombLib.Scripting.Languages.LanguageFeatures.None);

			_window = new Window
			{
				Content = View,
				Width = 1000,
				Height = 700,
				Left = -4000,
				Top = 0,
				ShowInTaskbar = false,
				ShowActivated = false
			};

			_window.Show();

			CompositionTarget.Rendering += HandleRendering;
		}

		public ScriptEditorView View { get; }

		/// <summary>Gets the frames that were drawn while the editor was shown and a line on show was not colored yet.</summary>
		public int UnhighlightedFrames { get; private set; }

		public List<string> Diagnostics { get; } = [];

		/// <summary>Gets the frames that were drawn after the editor was shown, with every line colored.</summary>
		public int FramesAfterReveal => _revealedFrames;

		public static ColorTheme CreateTheme(string sectionColor = SectionColor)
			=> ScriptHighlightingTestsTheme.Create(sectionColor);

		public Task IdleAsync()
			=> System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeAsync(static () => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle).Task;

		public Task WaitUntilRevealedAsync()
			=> WpfTest.WaitUntilAsync(() => !View.Highlighting.IsHidden, TimeSpan.FromSeconds(20), "the editor to be shown");

		public Task WaitForColorsAsync()
			=> WpfTest.WaitUntilAsync(AllNonBlankLinesColored, TimeSpan.FromSeconds(20), "the lines on show to be coloured");

		/// <summary>Gets the color, as #RRGGBB, of the character where a piece of text starts, or <c>none</c> when it is not on show.</summary>
		public string ColorAt(string piece)
		{
			int offset = View.Editor.Text.IndexOf(piece, StringComparison.Ordinal);

			return offset < 0 ? "none" : ColorAtOffset(offset);
		}

		public string ColorAtOffset(int offset)
		{
			TextView textView = View.Editor.TextArea.TextView;
			DocumentLine line = View.Editor.Document.GetLineByOffset(offset);
			int column = offset - line.Offset;
			VisualLine? visualLine = textView.GetVisualLine(line.LineNumber);

			if (visualLine is null)
				return "none";

			foreach (VisualLineElement element in visualLine.Elements)
			{
				if (column >= element.RelativeTextOffset && column < element.RelativeTextOffset + element.DocumentLength)
					return element.TextRunProperties?.ForegroundBrush is SolidColorBrush brush ? $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}" : "none";
			}

			return "none";
		}

		public bool AllNonBlankLinesColored()
			=> Inspect() is { Valid: true, Uncolored: 0, NonBlank: > 0 };

		/// <summary>
		/// Types a text one character at a time and counts the letters that are colored in the first frame after their keystroke.
		/// </summary>
		public async Task<TypingResult> TypeAsync(int lineNumber, string text)
		{
			View.Editor.CaretOffset = View.Editor.Document.GetLineByNumber(lineNumber).Offset;
			View.Editor.ScrollToLine(lineNumber);
			View.Editor.Focus();

			await IdleAsync();

			int letters = 0;
			int coloredInFirstFrame = 0;

			foreach (char character in text)
			{
				int offset = View.Editor.CaretOffset;
				bool frameChecked = false;
				bool colored = false;

				void OnFrame(object? sender, EventArgs e)
				{
					if (frameChecked)
						return;

					frameChecked = true;
					colored = s_themeColors.Contains(ColorAtOffset(offset));
				}

				CompositionTarget.Rendering += OnFrame;

				View.Editor.TextArea.PerformTextInput(character.ToString());

				await WpfTest.WaitUntilAsync(() => frameChecked, TimeSpan.FromSeconds(5), "the first frame after the keystroke");

				CompositionTarget.Rendering -= OnFrame;

				if (char.IsLetterOrDigit(character))
				{
					letters++;

					if (colored)
						coloredInFirstFrame++;
				}

				await Task.Delay(25);
			}

			await WpfTest.WaitUntilAsync(AllNonBlankLinesColored, TimeSpan.FromSeconds(5), "the typed lines to be coloured");

			return new TypingResult(letters, coloredInFirstFrame, AllNonBlankLinesColored());
		}

		public void Dispose()
		{
			if (_disposed)
				return;

			_disposed = true;

			CompositionTarget.Rendering -= HandleRendering;

			_window.Content = null;
			_window.Close();
			View.Dispose();
		}

		// A frame counts when the editor is shown, the lines are laid out and one of them is plain text; the first frames of an editor
		// that never had text are empty and count for nothing.
		private void HandleRendering(object? sender, EventArgs e)
		{
			if (View.Editor.Opacity <= 0.0)
				return;

			ViewportState state = Inspect();

			if (!state.Valid || state.NonBlank == 0)
				return;

			if (state.Uncolored > 0)
			{
				UnhighlightedFrames++;
				Diagnostics.Add($"frame: opacity={View.Editor.Opacity} hidden={View.Highlighting.IsHidden} top={View.Editor.TextArea.TextView.VisualLines[0].FirstDocumentLine.LineNumber} nonblank={state.NonBlank} uncoloured={state.Uncolored}");
			}
			else if (!View.Highlighting.IsHidden)
				_revealedFrames++;
		}

		private ViewportState Inspect()
		{
			TextView textView = View.Editor.TextArea.TextView;

			if (!textView.VisualLinesValid || textView.VisualLines.Count == 0)
				return default;

			int nonBlank = 0;
			int uncolored = 0;

			foreach (VisualLine visualLine in textView.VisualLines)
			{
				if (View.Editor.Document.GetText(visualLine.FirstDocumentLine).Trim().Length == 0)
					continue;

				nonBlank++;

				if (!visualLine.Elements.Any(static element => element.TextRunProperties?.ForegroundBrush is SolidColorBrush brush && s_themeColors.Contains($"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}")))
					uncolored++;
			}

			return new ViewportState(true, nonBlank, uncolored);
		}

		private readonly record struct ViewportState(bool Valid, int NonBlank, int Uncolored);
	}

	private readonly record struct TypingResult(int Letters, int ColoredInFirstFrame, bool AllColoredAtTheEnd);
}
