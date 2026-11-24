using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;
using Moq;
using Nickelony.CodeKit.Editor.Wpf.CharacterMarks;
using Nickelony.CodeKit.Editor.Wpf.Indentation;
using Nickelony.CodeKit.LanguageFeatures.DocumentHighlights;
using Nickelony.Toolkit.LocalPaths;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editing;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Wpf.Features;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// What the editor draws over the text for the reader of code (owner feedback 2, Q5): the indentation guides, the bracket colours and the pair at the caret, the boxes of the
/// invisible characters, and the marks of the word at the caret where the language has no provider of its own. Each one follows its setting at once.
/// </summary>
[TestClass]
public class ScriptEditorAdornmentsTests
{
	private static ScriptEditorView CreateShownView(ScriptEditorFixture fixture, string text, ScriptEditorSettings? settings = null, LanguageFeatures? features = null)
	{
		ScriptEditorView view = fixture.CreateView(features ?? new LanguageFeatures(), text, settings: settings);

		fixture.Show(view);

		return view;
	}

	private static async Task LetItRenderAsync()
		=> await WpfTest.IdleAsync();

	[TestMethod]
	public void TheDefaults_DrawTheGuidesTheBracketColoursAndTheBoxes() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures(), "text");

		Assert.IsTrue(view.Adornments.HasGuides);
		Assert.IsTrue(view.Adornments.HasCharacterMarks);
		Assert.IsTrue(view.Adornments.Brackets.IsPairColoringEnabled);
		Assert.IsTrue(view.Adornments.Brackets.IsMatchHighlightEnabled);
		Assert.IsTrue(view.Settings.WordHighlight);
	});

	[TestMethod]
	public void TheGuides_FollowTheirSetting_AndAreRemovedFromTheTextViewWhenOff() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures(), "a\n\tb\n");

		var renderers = view.Editor.TextArea.TextView.BackgroundRenderers;

		Assert.AreEqual(1, renderers.OfType<IndentationGuideRenderer>().Count());

		view.ApplySettings(ScriptEditorFixture.Settings with { IndentationGuides = false });

		Assert.IsFalse(view.Adornments.HasGuides);
		Assert.AreEqual(0, renderers.OfType<IndentationGuideRenderer>().Count());

		view.ApplySettings(ScriptEditorFixture.Settings with { IndentationGuides = true });
		view.ApplySettings(ScriptEditorFixture.Settings with { IndentationGuides = true });

		Assert.AreEqual(1, renderers.OfType<IndentationGuideRenderer>().Count(), "Turning it on twice draws one layer of guides.");
	});

	[TestMethod]
	public void TheGuides_ChangeWhatIsDrawnLeftOfAnIndentedLine() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, "a\n\t\tb\n\t\tc\n\t\td\n", ScriptEditorFixture.Settings with { IndentationGuides = false });

		await LetItRenderAsync();

		EditorRendering without = EditorRendering.Capture(view.Editor);

		view.ApplySettings(ScriptEditorFixture.Settings with { IndentationGuides = true });

		await LetItRenderAsync();

		Rect difference = EditorRendering.Capture(view.Editor).GetDifference(without);
		Rect indent = EditorRendering.GetSpan(view.Editor, view.Editor.Document.GetLineByNumber(2).Offset, 2);

		Assert.IsFalse(difference.IsEmpty, "The guides were drawn.");
		Assert.IsTrue(difference.Right <= indent.Right + 3.0, $"The guides stay in the indentation, left of the text: {difference}");
	});

	[TestMethod]
	public void TheBracketColours_FollowTheirSettings_AndTheBracketsOfTheLanguage() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures(), "[a]");

		Assert.AreEqual(1, view.Adornments.Brackets.Pairs.Count);
		Assert.AreEqual('[', view.Adornments.Brackets.Pairs[0].Open);

		view.ApplySettings(ScriptEditorFixture.Settings with { BracketPairColorization = false, BracketPairHighlight = false });

		Assert.IsFalse(view.Adornments.Brackets.IsPairColoringEnabled);
		Assert.IsFalse(view.Adornments.Brackets.IsMatchHighlightEnabled);

		const string Curly = """{ "brackets": [["{", "}"]] }""";

		view.Attach(view.DocumentUri!, new LanguageFeatures(), fixture.CreateLanguage("curly", Curly));

		Assert.AreEqual('{', view.Adornments.Brackets.Pairs[0].Open, "A rename to another language takes its brackets.");

		view.Attach(view.DocumentUri!, new LanguageFeatures(), fixture.CreateLanguage("none", """{ "comments": { "lineComment": ";" } }"""));

		Assert.IsTrue(view.Adornments.Brackets.Pairs.Count >= 3, "A language that lists no brackets has the round, square and curly ones.");
	});

	[TestMethod]
	public void TheBracketColorizer_RunsAfterTheOtherTransformers_EvenAfterANewSession() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures(), "[a]");

		var transformers = view.Editor.TextArea.TextView.LineTransformers;

		Assert.AreSame(view.Adornments.Brackets, transformers[^1], "After the attach the colorizer is the last one.");

		// A grammar that starts again (a rename to another language) adds a colorizer of its own; the bracket colours stay on top.
		view.Attach(view.DocumentUri!, new LanguageFeatures(), fixture.CreateLanguage("again", ScriptEditorFixture.DefaultConfiguration));

		Assert.AreSame(view.Adornments.Brackets, transformers[^1]);
	});

	[TestMethod]
	public void TheCharacterBoxes_WidenTheLineThatHoldsAnInvisibleCharacter_AndFollowTheirSetting() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, "a​b", ScriptEditorFixture.Settings with { CharacterMarks = false });

		await LetItRenderAsync();

		double Width()
		{
			view.Editor.TextArea.TextView.EnsureVisualLines();

			return view.Editor.TextArea.TextView.GetVisualLine(1)!.TextLines[0].WidthIncludingTrailingWhitespace;
		}

		double plain = Width();

		Assert.IsFalse(view.Adornments.HasCharacterMarks);

		view.ApplySettings(ScriptEditorFixture.Settings with { CharacterMarks = true });
		view.Editor.TextArea.TextView.Redraw();

		await LetItRenderAsync();

		Assert.IsTrue(view.Adornments.HasCharacterMarks);
		Assert.IsTrue(Width() > plain + 4.0, "The zero-width space is a box with its name now.");
		Assert.AreEqual(1, view.Editor.TextArea.TextView.ElementGenerators.OfType<CharacterMarkRenderer>().Count());

		view.ApplySettings(ScriptEditorFixture.Settings with { CharacterMarks = false });
		view.Editor.TextArea.TextView.Redraw();

		await LetItRenderAsync();

		Assert.AreEqual(0, view.Editor.TextArea.TextView.ElementGenerators.OfType<CharacterMarkRenderer>().Count());
		Assert.AreEqual(plain, Width(), 0.5, "And the line is as wide as it was.");
	});

	[TestMethod]
	public void TheWordAtTheCaret_IsMarkedWhereTheLanguageHasNoHighlightProvider() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, "foo bar foo\nsecond line of text");

		Assert.IsNotNull(view.RequireSession().Highlights, "No provider of the language: the word is the answer.");

		view.Editor.CaretOffset = 12;

		await WpfTest.SettleAsync();
		await LetItRenderAsync();

		EditorRendering plain = EditorRendering.Capture(view.Editor);

		view.Editor.CaretOffset = 1;

		await WpfTest.WaitUntilAsync(() => !EditorRendering.Capture(view.Editor).GetDifference(plain).IsEmpty, because: "the marks of the word");

		Rect difference = EditorRendering.Capture(view.Editor).GetDifference(plain);
		Rect first = EditorRendering.GetSpan(view.Editor, 0, 3);
		Rect second = EditorRendering.GetSpan(view.Editor, 8, 3);

		Assert.IsTrue(difference.Left >= first.Left - 3.0 && difference.Right <= second.Right + 3.0, $"The marks are on the two words: {difference}");

		view.ApplySettings(ScriptEditorFixture.Settings with { WordHighlight = false });

		Assert.IsNull(view.RequireSession().Highlights, "The setting turns the marks off at once.");

		view.ApplySettings(ScriptEditorFixture.Settings);

		Assert.IsNotNull(view.RequireSession().Highlights);
	});

	[TestMethod]
	public void TheWordsOfAVeryLongText_AreNotScanned_AsTheBracketColoursStopThere() => WpfTest.Run(async () =>
	{
		BoundedWordHighlightProvider provider = new(wordPattern: null, ignoreCase: false);
		DocumentUri uri = DocumentUri.FromLocalPath(@"C:\Scripts\script.txt");

		// "foo " repeated: the word at the caret is on every fourth character.
		string atTheLimit = string.Concat(Enumerable.Repeat("foo ", BoundedWordHighlightProvider.MaxTextLength / 4));
		string overTheLimit = atTheLimit + "x";

		Assert.AreEqual(BoundedWordHighlightProvider.MaxTextLength, atTheLimit.Length);

		IReadOnlyList<DocumentHighlight> marked = await provider.GetDocumentHighlightsAsync(new DocumentHighlightRequest(uri, atTheLimit, 1));
		IReadOnlyList<DocumentHighlight> skipped = await provider.GetDocumentHighlightsAsync(new DocumentHighlightRequest(uri, overTheLimit, 1));

		Assert.AreEqual(BoundedWordHighlightProvider.MaxTextLength / 4, marked.Count, "A text of the limit is scanned.");
		Assert.AreEqual(0, skipped.Count, "One character more and no word is marked.");
	});

	[TestMethod]
	public void TheSessionOfALanguageWithNoProvider_UsesTheBoundedProviderForTheWords() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		string filler = string.Concat(Enumerable.Repeat("filler line of text\n", BoundedWordHighlightProvider.MaxTextLength / 20 + 1));
		using ScriptEditorView view = CreateShownView(fixture, "foo bar foo\nsecond line of text\n" + filler);

		Assert.IsTrue(view.Editor.Document.TextLength > BoundedWordHighlightProvider.MaxTextLength);
		Assert.IsNotNull(view.RequireSession().Highlights);

		view.Editor.CaretOffset = 12;

		await WpfTest.SettleAsync();
		await LetItRenderAsync();

		EditorRendering plain = EditorRendering.Capture(view.Editor);

		// "foo" is twice in the text, so a scan would mark it; the text is over the limit, so nothing is marked however long the pause.
		view.Editor.CaretOffset = 1;

		await WpfTest.SettleAsync();
		await LetItRenderAsync();

		Assert.IsTrue(EditorRendering.Capture(view.Editor).GetDifference(plain).IsEmpty, "No word is marked in a text over the limit.");
	});

	[TestMethod]
	public void TheKeyboardColumnSelection_IsOnCtrlShiftAltAndTheArrows_AsInVisualStudioCode() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateShownView(fixture, "abcd\nefgh\nijkl\n");

		IReadOnlyList<KeyGesture> gestures = ScriptEditingBehaviors.ColumnSelectionGestures;

		CollectionAssert.AreEquivalent(new[] { Key.Up, Key.Down, Key.Left, Key.Right }, gestures.Select(static gesture => gesture.Key).ToArray());
		Assert.IsTrue(gestures.All(static gesture => gesture.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt)), "Shift+Alt and the arrows belong to the commands of the studio.");

		foreach (KeyGesture gesture in gestures)
			Assert.IsTrue(view.Editor.TextArea.InputBindings.OfType<KeyBinding>().Any(binding => binding.Key == gesture.Key && binding.Modifiers == gesture.Modifiers), $"{gesture.Key} is bound.");

		view.Editor.TextArea.Focus();
		view.Editor.CaretOffset = 2;

		byte[] saved = FakeModifiers(control: true, shift: true, alt: true);

		try
		{
			Assert.IsTrue(EditorInput.Press(view.Editor, Key.Down), "The key reaches the command of AvalonEdit.");
		}
		finally
		{
			_ = SetKeyboardState(saved);
		}

		await LetItRenderAsync();

		Assert.IsInstanceOfType(view.Editor.TextArea.Selection, typeof(RectangleSelection), "The selection is a box.");
		Assert.AreEqual(2, view.Editor.TextArea.Caret.Line, "It grew one line down.");
	});

	// WPF reads the left and the right key of each modifier, Windows Forms the one of both.
	private static readonly int[] s_shiftKeys = [0x10, 0xA0];
	private static readonly int[] s_controlKeys = [0x11, 0xA2];
	private static readonly int[] s_altKeys = [0x12, 0xA4];

	[DllImport("user32.dll")]
	private static extern bool GetKeyboardState(byte[] keyState);

	[DllImport("user32.dll")]
	private static extern bool SetKeyboardState(byte[] keyState);

	// The modifier keys of the thread are faked, as a keyboard that has them down; the state before is returned, to put it back.
	private static byte[] FakeModifiers(bool control, bool shift, bool alt)
	{
		byte[] state = new byte[256];

		_ = GetKeyboardState(state);

		byte[] saved = (byte[])state.Clone();

		foreach ((bool isDown, int[] keys) in new[] { (control, s_controlKeys), (shift, s_shiftKeys), (alt, s_altKeys) })
		{
			if (!isDown)
				continue;

			foreach (int key in keys)
				state[key] = 0x80;
		}

		_ = SetKeyboardState(state);

		return saved;
	}

	[TestMethod]
	public void ALanguageWithAProviderOfItsOwn_KeepsItWhateverTheSettingSays() => WpfTest.Run(() =>
	{
		Mock<IDocumentHighlightProvider> provider = new();

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = fixture.CreateView(new LanguageFeatures { DocumentHighlights = provider.Object }, "foo bar foo", settings: ScriptEditorFixture.Settings with { WordHighlight = false });

		Assert.IsNotNull(view.RequireSession().Highlights, "The language marks symbols; the setting is about words.");

		view.ApplySettings(ScriptEditorFixture.Settings with { WordHighlight = true });

		Assert.IsNotNull(view.RequireSession().Highlights);
	});

	[TestMethod]
	public void TheWordsOfALanguageThatIgnoresTheCase_AreTheSameWord() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		ScriptEditorFixture.FakeLanguage language = fixture.CreateLanguage("insensitive", ScriptEditorFixture.DefaultConfiguration, isCaseSensitive: false);
		using ScriptEditorView view = new("insensitive #1", language, fixture.Resources, settings: ScriptEditorFixture.Settings);

		view.Editor.Text = "Level level LEVEL\nother";
		view.Attach(fixture.Uri, new LanguageFeatures());

		fixture.Show(view);

		view.Editor.CaretOffset = 20;

		await WpfTest.SettleAsync();
		await LetItRenderAsync();

		EditorRendering plain = EditorRendering.Capture(view.Editor);

		view.Editor.CaretOffset = 1;

		await WpfTest.WaitUntilAsync(() => !EditorRendering.Capture(view.Editor).GetDifference(plain).IsEmpty, because: "the marks of the word");

		Rect difference = EditorRendering.Capture(view.Editor).GetDifference(plain);

		Assert.IsTrue(difference.Right >= EditorRendering.GetSpan(view.Editor, 12, 5).Right - 3.0, $"The third spelling is marked too: {difference}");
	});
	[TestMethod]
	public void ALanguageWhoseBracketsDoNotNest_IsNotColouredByDepth_ButStillHighlightsThePair() => WpfTest.Run(() =>
	{
		using ScriptEditorFixture fixture = new();
		ScriptEditorFixture.FakeLanguage sections = fixture.CreateLanguage("sections", ScriptEditorFixture.DefaultConfiguration, hasNestedBrackets: false);
		using ScriptEditorView view = new("sections #1", sections, fixture.Resources, settings: ScriptEditorFixture.Settings);

		Assert.IsFalse(view.Adornments.Brackets.IsPairColoringEnabled, "The section headers of such a language have the colours of its grammar.");
		Assert.IsTrue(view.Adornments.Brackets.IsMatchHighlightEnabled);

		view.Attach(fixture.Uri, new LanguageFeatures(), fixture.CreateLanguage("code", ScriptEditorFixture.DefaultConfiguration));

		Assert.IsTrue(view.Adornments.Brackets.IsPairColoringEnabled, "A rename to a language that nests its brackets colours them.");

		view.ApplySettings(ScriptEditorFixture.Settings with { BracketPairColorization = false });

		Assert.IsFalse(view.Adornments.Brackets.IsPairColoringEnabled);
	});

}
