using ICSharpCode.AvalonEdit.Folding;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Folding;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Completion;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using System.Windows.Input;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Building;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Lua;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Tests;
using TombLib.Scripting.Tests.ClassicScript.Building;
using TombLib.Scripting.TRX;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Wpf.Features;
using TextRange = Nickelony.CodeKit.Text.TextRange;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The exit test of the editor host: a window hosts <see cref="ScriptEditorView"/> for each of the four languages, and the
/// language's completion, hover, diagnostics and folding all work through it. ClassicScript, GameFlow and TRX run their real
/// language objects, which work headless (the TRNG compiler runs in the process); Lua answers through a language server, so the
/// test gives its language a fake provider in place of the server.
/// </summary>
[TestClass]
public class ScriptEditorLanguageTests
{
	private static readonly TimeSpan s_slow = TimeSpan.FromSeconds(20);

	private static readonly TimeSpan s_testTimeout = TimeSpan.FromMinutes(2);

	private static readonly ScriptResourceLocator s_resources = new(AppContext.BaseDirectory);

	private static LanguageBindingContext CreateContext(ScriptWorkspace workspace, LanguageBinding binding, object options)
		=> LanguageBindingContext.Create(workspace, binding, options, Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);

	private static LanguageBindingContext CreateContext(IScriptLanguage language, string root, string scripts, string glob, object options)
	{
		LanguageBinding binding = new(language.Id, ".", [glob], []);
		ScriptEngineProfile profile = new(new("test"), [binding], [], [], [], null);

		return CreateContext(new ScriptWorkspace(root, scripts, root, profile, s_resources), binding, options);
	}

	private static ScriptEditorView CreateView(ScriptEditorFixture fixture, IScriptLanguage language, DocumentUri uri, LanguageFeatures features, string text)
	{
		ScriptEditorView view = new($"{language.DisplayName} test", language, s_resources, settings: ScriptEditorFixture.Settings);

		view.Editor.Text = text;
		view.Attach(uri, features);
		fixture.Show(view);
		view.Editor.TextArea.Focus();

		return view;
	}

	// The popups open only over the active window, and the reference views of the diagnostics checks open windows of their own.
	private static void Activate(ScriptEditorView view)
	{
		Window.GetWindow(view)?.Activate();
		view.Editor.TextArea.Focus();
	}

	private static int OffsetOf(string text, string part, int occurrence = 0)
	{
		int offset = -1;

		for (int i = 0; i <= occurrence; i++)
		{
			offset = text.IndexOf(part, offset + 1, StringComparison.Ordinal);

			Assert.IsTrue(offset >= 0, $"'{part}' occurs {occurrence + 1} times in the test text");
		}

		return offset;
	}

	// Folding: the folds of the view start at the end of their first line and end at the end of their last one (the lines are 0-based, as the language gives them).
	private static async Task AssertFoldsAsync(ScriptEditorView view, params (int StartLine, int EndLine)[] expected)
	{
		FoldingManager manager = (FoldingManager)view.Editor.TextArea.GetService(typeof(FoldingManager)).Required();

		await WpfTest.WaitUntilAsync(() => manager.AllFoldings.Count() >= expected.Length, s_slow, "the folds of the language");

		var document = view.Editor.Document;
		(int, int)[] actual = [.. manager.AllFoldings
			.Select(fold => (document.GetLineByOffset(fold.StartOffset).LineNumber - 1, document.GetLineByOffset(fold.EndOffset).LineNumber - 1))
			.OrderBy(static fold => fold.Item1).ThenBy(static fold => fold.Item2)];

		foreach ((int start, int end) in expected)
			CollectionAssert.Contains(actual, (start, end), $"a fold from line {start} to line {end}; the folds are {string.Join(", ", actual)}");

		// Collapsing one hides its lines, so the folds are live in the editor and not only in the list.
		FoldingSection first = manager.AllFoldings.First(fold => document.GetLineByOffset(fold.StartOffset).LineNumber - 1 == expected[0].StartLine);

		first.IsFolded = true;
		view.Editor.TextArea.TextView.EnsureVisualLines();

		int hiddenLine = expected[0].StartLine + 2;

		Assert.AreNotEqual(hiddenLine, view.Editor.TextArea.TextView.GetVisualLine(hiddenLine)?.FirstDocumentLine.LineNumber, "the body of the fold is hidden");

		first.IsFolded = false;
	}

	// Hover: the language answers for the word, and the editor shows it (the popup opens with the language's text in it).
	private static async Task AssertHoverAsync(ScriptEditorView view, LanguageFeatures features, int offset, string expectedText)
	{
		Activate(view);
		view.Editor.CaretOffset = offset;

		HoverInformation? answer = await features.Hover.Required().GetHoverAsync(new HoverRequest(view.DocumentUri.Required(), view.Editor.Text, offset));

		Assert.IsNotNull(answer, "the language answers a hover for the word");
		Assert.IsTrue(await view.ShowHoverAsync(), "the popup opens");
		Assert.IsTrue(view.RequireSession().Hover.Required().IsOpen);
		StringAssert.Contains(VisualText.Read(view.RequireSession().Hover.Required().BuildContent(answer, null)), expectedText);
	}

	// The list selects its best match a moment after it opens (the engine does it when the dispatcher is idle), and Tab accepts the
	// selection or, when there is none yet, only closes the list, so the test lets the dispatcher run before it presses the key.
	private static async Task AcceptAsync(ScriptEditorView view)
	{
		await WpfTest.IdleAsync(5);

		Assert.IsTrue(EditorInput.Press(view.Editor, Key.Tab), "the list takes the key");
		Assert.IsFalse(view.RequireSession().Completion.Required().Presenter.PopupPresenter.IsPopupOpen);
	}
	// Completion: Ctrl+Space at the caret opens the list, and accepting its first item writes the language's text.
	private static async Task AssertCompletionAsync(ScriptEditorView view, int offset, Action<string> assertText)
	{
		Activate(view);
		view.Editor.CaretOffset = offset;

		Assert.IsTrue(await view.RequestCompletionAsync(), "the list opens");
		Assert.IsTrue(view.RequireSession().Completion.Required().Presenter.PopupPresenter.IsPopupOpen);

		await AcceptAsync(view);

		assertText(view.Editor.Text);
	}

	// The view as it looks without the diagnostics of the language, to measure the squiggle against.
	private static async Task<EditorRendering> CaptureWithoutDiagnosticsAsync(ScriptEditorFixture fixture, IScriptLanguage language, DocumentUri uri, LanguageFeatures features, string text)
	{
		using ScriptEditorView reference = CreateView(fixture, language, uri, features with { Diagnostics = null, DiagnosticsSource = null }, text);

		await WpfTest.WaitUntilAsync(() => !reference.Highlighting.IsHidden, s_slow, "the reference view to be shown");
		await WpfTest.IdleAsync(5);

		return EditorRendering.Capture(reference.Editor);
	}

	// Diagnostics: the view holds the diagnostic of the language on a range that holds the text, and the squiggle is drawn under it (the lower part of the
	// line holds more ink than the same place of a view that has no diagnostics).
	private static async Task AssertDiagnosticAsync(ScriptEditorView view, string rangeText, DiagnosticSeverity severity, string messagePart, EditorRendering reference)
	{
		string text = view.Editor.Text;

		await WpfTest.WaitUntilAsync(
			() => view.RequireSession().Diagnostics.Required().Current.Any(diagnostic => diagnostic.Severity == severity && text.Substring(diagnostic.Range.Offset, diagnostic.Range.Length).Contains(rangeText, StringComparison.Ordinal)),
			s_slow,
			$"the {severity} diagnostic on '{rangeText}'");

		Diagnostic found = view.RequireSession().Diagnostics.Required().Current.First(diagnostic => diagnostic.Severity == severity && text.Substring(diagnostic.Range.Offset, diagnostic.Range.Length).Contains(rangeText, StringComparison.Ordinal));

		StringAssert.Contains(found.Message, messagePart);

		await WpfTest.IdleAsync(5);

		Rect span = EditorRendering.GetSpan(view.Editor, found.Range.Offset, found.Range.Length);
		Rect underText = new(span.Left, span.Top + (span.Height * 0.7), span.Width, span.Height * 0.3);

		Assert.IsTrue(
			EditorRendering.Capture(view.Editor).GetInk(underText) > reference.GetInk(underText) + 500,
			$"the squiggle is drawn under '{rangeText}'");
	}

	// ClassicScript (TRNG).

	[TestMethod]
	public void ClassicScript_Trng_CompletesHoversDiagnosesAndFolds() => WpfTest.Run(async () =>
	{
		const string text = "[Language]\r\nFile= 0,English.txt\r\n\r\n[Title]\r\nLevel= data\\title,0\r\nLoadCamera= 0,0,0,0,0,0,0\r\n\r\n"
			+ "[Level]\r\nName= First Level\r\nLevel= data\\first,1\r\nNoSuchCommand= 1\r\nLoadCamera= 0,0,0,0,0,0,0\r\nHorizon= ";

		using NgProjectFixture project = new();
		using ScriptEditorFixture fixture = new();

		project.WriteScript(text);

		DocumentUri uri = DocumentUri.FromLocalPath(project.ScriptPath);
		string path = project.ScriptPath;
		ScriptEditorView? viewForBuffers = null;

		// The compiler reads the script from the open buffers first, as the studio gives it, so the unsaved text is what is checked.
		ClassicScriptLanguage language = new(new ClassicScriptLanguageHost(UiDispatcher.FromCurrent(), () => new Dictionary<string, string> { [path] = viewForBuffers?.Editor.Text ?? text }));
		LanguageBindingContext context = CreateContext(project.CreateWorkspace(), new LanguageBinding(language.Id, ".", ["*.txt"], []), new ClassicScriptOptions());

		await using ILanguageFeatureSet set = language.CreateFeatures(context);

		using ScriptEditorView view = CreateView(fixture, language, uri, set.Features, text);

		viewForBuffers = view;

		Assert.IsNotNull(view.RequireSession().Completion);
		Assert.IsNotNull(view.RequireSession().Hover);
		Assert.IsNotNull(view.RequireSession().Diagnostics);
		Assert.IsNotNull(view.RequireSession().Folding);

		await WpfTest.WaitUntilAsync(() => !view.Highlighting.IsHidden, s_slow, "the view to be shown");
		await WpfTest.IdleAsync(5);

		EditorRendering reference = await CaptureWithoutDiagnosticsAsync(fixture, language, uri, set.Features, text);

		// Folding: the sections.
		await AssertFoldsAsync(view, (3, 5), (7, 12));

		// Diagnostics: the compiler stops at the unknown command.
		((NgScripterDiagnosticsSource)set.Features.DiagnosticsSource.Required()).HandleProjectChanged();

		await AssertDiagnosticAsync(view, "NoSuchCommand", DiagnosticSeverity.Error, "NoSuchCommand", reference);

		// Hover: a command of the language.
		await AssertHoverAsync(view, set.Features, OffsetOf(text, "LoadCamera") + 3, "LoadCamera");

		// Completion: the values of a command that takes ENABLED or DISABLED.
		await AssertCompletionAsync(view, view.Editor.Text.Length, inserted =>
			Assert.IsTrue(inserted.EndsWith("Horizon= ENABLED", StringComparison.Ordinal) || inserted.EndsWith("Horizon= DISABLED", StringComparison.Ordinal), inserted));
	}, s_testTimeout);

	[TestMethod]
	public void ClassicScript_TypingACommandAtTheStartOfALine_CompletesItWithTheEqualsSign() => WpfTest.Run(async () =>
	{
		using NgProjectFixture project = new();
		using ScriptEditorFixture fixture = new();

		ClassicScriptLanguage language = new();
		LanguageBindingContext context = CreateContext(project.CreateWorkspace(), new LanguageBinding(language.Id, ".", ["*.txt"], []), new ClassicScriptOptions());

		await using ILanguageFeatureSet set = language.CreateFeatures(context);

		using ScriptEditorView view = CreateView(fixture, language, DocumentUri.FromLocalPath(project.ScriptPath), set.Features, "[Options]\r\n");

		Activate(view);
		view.Editor.CaretOffset = view.Editor.Text.Length;
		EditorInput.Type(view.Editor, "Hori");

		await WpfTest.WaitUntilAsync(() => view.RequireSession().Completion.Required().Presenter.PopupPresenter.IsPopupOpen, s_slow, "the list of the typed word");

		await AcceptAsync(view);

		Assert.IsTrue(view.Editor.Text.EndsWith("\r\nHorizon=", StringComparison.Ordinal), view.Editor.Text);
	}, s_testTimeout);

	// GameFlow.

	[TestMethod]
	public void GameFlow_CompletesHoversDiagnosesAndFolds() => WpfTest.Run(async () =>
	{
		const string text = "OPTIONS:\r\n\tCYPHER_CODE: 5\r\n\tNO_SUCH_THING: 5\r\nEND:\r\n\r\nLEVEL: Caves\r\n\tGAME: data/caves.tr2\r\n\tTRACK: 4\r\nEND:\r\n\r\nOPTI";

		GameFlowLanguage language = new();
		DocumentUri uri = DocumentUri.FromLocalPath(@"C:\Project\Script\Script.txt");
		LanguageBindingContext context = CreateContext(language, @"C:\Project", @"C:\Project\Script", "*.txt", new GameFlowOptions());

		await using ILanguageFeatureSet set = language.CreateFeatures(context);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateView(fixture, language, uri, set.Features, text);

		Assert.IsNotNull(view.RequireSession().Completion);
		Assert.IsNotNull(view.RequireSession().Hover);
		Assert.IsNotNull(view.RequireSession().Diagnostics);
		Assert.IsNotNull(view.RequireSession().Folding);

		await WpfTest.WaitUntilAsync(() => !view.Highlighting.IsHidden, s_slow, "the view to be shown");
		await WpfTest.IdleAsync(5);

		EditorRendering reference = await CaptureWithoutDiagnosticsAsync(fixture, language, uri, set.Features, text);

		await AssertFoldsAsync(view, (0, 2), (5, 7));
		await AssertDiagnosticAsync(view, "NO_SUCH_THING", DiagnosticSeverity.Warning, "Unknown keyword 'NO_SUCH_THING'", reference);
		await AssertHoverAsync(view, set.Features, OffsetOf(text, "LEVEL") + 2, "LEVEL");
		await AssertCompletionAsync(view, view.Editor.Text.Length, inserted => Assert.IsTrue(inserted.EndsWith("OPTIONS: ", StringComparison.Ordinal), inserted));
	}, s_testTimeout);

	// TRX.

	[TestMethod]
	public void Trx_CompletesHoversDiagnosesAndFolds() => WpfTest.Run(async () =>
	{
		const string text = "{\n\t\"title\": \"Caves\",\n\t\"file\": \"level1\",\n\t\n\t\"levels\": [\n\t\t{ \"name\": \"x\" }\n\t]\n}\n";

		TrxLanguage language = new();
		DocumentUri uri = DocumentUri.FromLocalPath(@"C:\Project\data\gameflow.json5");
		LanguageBindingContext context = CreateContext(language, @"C:\Project", @"C:\Project\data", "*.json5", new TrxOptions(new Version(4, 8)));

		await using ILanguageFeatureSet set = language.CreateFeatures(context);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateView(fixture, language, uri, set.Features, text);

		Assert.IsNotNull(view.RequireSession().Completion);
		Assert.IsNotNull(view.RequireSession().Hover);
		Assert.IsNotNull(view.RequireSession().Diagnostics);
		Assert.IsNotNull(view.RequireSession().Folding);

		await WpfTest.WaitUntilAsync(() => !view.Highlighting.IsHidden, s_slow, "the view to be shown");
		await WpfTest.IdleAsync(5);

		EditorRendering reference = await CaptureWithoutDiagnosticsAsync(fixture, language, uri, set.Features, text);

		await AssertFoldsAsync(view, (0, 6), (4, 5));
		await AssertDiagnosticAsync(view, "file", DiagnosticSeverity.Error, "removed", reference);
		await AssertHoverAsync(view, set.Features, OffsetOf(text, "\"title\"") + 2, "title");
		await AssertCompletionAsync(view, OffsetOf(text, "\t\n\t\"levels\"") + 1, inserted => StringAssert.Contains(inserted, "\n\t\""));
	}, s_testTimeout);

	// Lua, with a fake language server.

	[TestMethod]
	public void Lua_WithAFakeServer_CompletesHoversDiagnosesAndFolds() => WpfTest.Run(async () =>
	{
		const string text = "local unused = 1\r\nfunction greet(name)\r\n\treturn name\r\nend\r\nprin";

		DocumentUri uri = DocumentUri.FromLocalPath(@"C:\Project\Scripts\Levels\test.lua");
		using FakeLuaServer server = new(uri, text);
		LuaLanguage language = new(_ => server);
		LanguageBindingContext context = CreateContext(language, @"C:\Project", @"C:\Project\Scripts", "**/*.lua", new LuaOptions());

		await using ILanguageFeatureSet set = language.CreateFeatures(context);

		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = CreateView(fixture, language, uri, set.Features, text);

		Assert.IsNotNull(view.RequireSession().Completion);
		Assert.IsNotNull(view.RequireSession().Hover);
		Assert.IsNotNull(view.RequireSession().Diagnostics);
		Assert.IsNotNull(view.RequireSession().Folding);

		await WpfTest.WaitUntilAsync(() => !view.Highlighting.IsHidden, s_slow, "the view to be shown");
		await WpfTest.IdleAsync(5);

		EditorRendering reference = await CaptureWithoutDiagnosticsAsync(fixture, language, uri, set.Features, text);

		await AssertFoldsAsync(view, (1, 3));

		server.PublishDiagnostics();

		await AssertDiagnosticAsync(view, "unused", DiagnosticSeverity.Warning, "Unused local", reference);
		await AssertHoverAsync(view, set.Features, OffsetOf(text, "greet") + 1, "Greets the player");
		await AssertCompletionAsync(view, view.Editor.Text.Length, inserted => Assert.IsTrue(inserted.EndsWith("print", StringComparison.Ordinal), inserted));
	}, s_testTimeout);

	// A language server that answers what a Lua session asks, about one document.
	private sealed class FakeLuaServer(DocumentUri uri, string text) : FakeLanguageServerFeatureProvider, IDiagnosticsSource
	{
		private EventHandler<DiagnosticsUpdatedEventArgs>? _published;

		// The base class has no real event, so the server states the contract of the editor again: the diagnostics are pushed.
		event EventHandler<DiagnosticsUpdatedEventArgs>? IDiagnosticsSource.DiagnosticsUpdated
		{
			add => _published += value;
			remove => _published -= value;
		}

		public override Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(CompletionRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult<IReadOnlyList<CompletionItem>>([new CompletionItem("print"), new CompletionItem("pairs"), new CompletionItem("tostring")]);

		public override Task<HoverInformation?> GetHoverAsync(HoverRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult<HoverInformation?>(new HoverInformation("```lua\nfunction greet(name)\n```\nGreets the player."));

		public override Task<IReadOnlyList<FoldingRange>?> GetFoldingRangesAsync(FoldingRangeRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult<IReadOnlyList<FoldingRange>?>([new FoldingRange(1, 3)]);

		public void PublishDiagnostics()
		{
			int offset = text.IndexOf("unused", StringComparison.Ordinal);

			_published?.Invoke(this, new DiagnosticsUpdatedEventArgs(uri, [new Diagnostic(DiagnosticSeverity.Warning, "Unused local 'unused'.", new TextRange(offset, 6))], null));
		}
	}
}
