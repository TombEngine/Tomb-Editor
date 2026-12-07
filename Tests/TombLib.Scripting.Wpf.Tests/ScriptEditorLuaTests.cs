using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nickelony.CodeKit.Editor.Formatting;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.TextFormatting;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Lua;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Tests;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The Lua editor through the generic host: the semantic tokens of the language server are coloured by the theme (the old
/// <c>LuaEditor</c> colourizer) and the signature help opens on the trigger characters of the server and follows the active parameter.
/// The language server is a fake provider that answers what the editor asks about one document.
/// </summary>
[TestClass]
public class ScriptEditorLuaTests
{
	private const string Text = "local count = 1\nfunction greet(name, times)\n\treturn print(name)\nend\n";

	private static readonly TimeSpan s_slow = TimeSpan.FromSeconds(20);
	private static readonly ScriptResourceLocator s_resources = new(AppContext.BaseDirectory);
	private static readonly DocumentUri s_uri = DocumentUri.FromLocalPath(@"C:\Project\Scripts\Levels\test.lua");

	[TestMethod]
	public void SemanticTokens_AreColouredByTheThemeAndFollowTheNextTheme() => WpfTest.Run(async () =>
	{
		using FakeLuaServer server = new(Tokens());
		using Harness harness = await Harness.CreateAsync(server, Text);

		harness.View.Theme = ThemeProbe.GetTheme("tombide.vs15");

		// The converted theme carries the rules of the old Lua resolver: functions and methods, parameters, the standard library as a type.
		await WpfTest.WaitUntilAsync(() => harness.ColorAt("greet") == "#DCDCAA", s_slow, "the function to be painted");

		Assert.AreEqual("#9CDCFE", harness.ColorAt("name"), "a parameter is a Variable");
		Assert.AreEqual("#4EC9B0", harness.ColorAt("print"), "a variable of the default library is a Type");
		Assert.AreEqual("#9CDCFE", harness.ColorAt("count"), "a local variable");
		Assert.IsTrue(harness.IsBoldAt("greet"), "the declaration of a function is bold, as in the old editor");
		Assert.IsFalse(harness.IsBoldAt("print"));

		harness.View.Theme = ThemeProbe.GetTheme("tombide.monokai");

		await WpfTest.WaitUntilAsync(() => harness.ColorAt("greet") == "#E6DB74", s_slow, "the next theme to recolour the function");

		Assert.AreEqual("#FD971F", harness.ColorAt("name"));
		Assert.AreEqual("#A6E22E", harness.ColorAt("print"));
	});

	[TestMethod]
	public void SemanticTokens_OfATheme_ThatHasNoSemanticRules_LeaveTheColoursOfTheGrammar() => WpfTest.Run(async () =>
	{
		using FakeLuaServer server = new(Tokens());
		using Harness harness = await Harness.CreateAsync(server, Text);

		harness.View.Theme = ThemeProbe.GetTheme("tombide.vs15");

		await WpfTest.WaitUntilAsync(() => harness.ColorAt("greet") == "#DCDCAA", s_slow, "the function to be painted");

		// A theme with token rules only: the tokens have no style, so the text keeps what the grammar gives it (the keyword stays a keyword).
		harness.View.Theme = ThemeProbe.GetTheme("onedark-pro");

		await WpfTest.WaitUntilAsync(() => harness.ColorAt("local") != "#DCDCAA" && harness.ColorAt("local") != "none", s_slow, "the grammar colours of the next theme");

		Assert.AreNotEqual(harness.ColorAt("name"), harness.ColorAt("local"), "a parameter and a keyword do not share a colour");
	});

	[TestMethod]
	public void TheBracketColours_StayOnTopOfTheSemanticTokens_WhenAThemeBuildsThemAgain() => WpfTest.Run(async () =>
	{
		using FakeLuaServer server = new(Tokens());
		using Harness harness = await Harness.CreateAsync(server, Text);

		// The first theme gives the tokens a resolver, so the coloring of the tokens is built and adds its transformer to the text view.
		harness.View.Theme = ThemeProbe.GetTheme("tombide.vs15");

		await WpfTest.WaitUntilAsync(() => harness.ColorAt("greet") == "#DCDCAA", s_slow, "the function to be painted");

		Assert.AreSame(harness.View.Adornments.Brackets, harness.View.Editor.TextArea.TextView.LineTransformers[^1], "The colours of the brackets run last, as they did before.");

		// A theme with other rules gives the tokens another resolver, which builds the coloring again.
		harness.View.Theme = ThemeProbe.GetTheme("tombide.monokai");

		await WpfTest.WaitUntilAsync(() => harness.ColorAt("greet") == "#E6DB74", s_slow, "the next theme to recolour the function");

		Assert.AreSame(harness.View.Adornments.Brackets, harness.View.Editor.TextArea.TextView.LineTransformers[^1]);
	});

	[TestMethod]
	public void SignatureHelp_OpensOnTheTriggerCharacterOfTheServer_AndFollowsTheActiveParameter() => WpfTest.Run(async () =>
	{
		using FakeLuaServer server = new([]);
		using Harness harness = await Harness.CreateAsync(server, string.Empty);

		harness.View.Editor.CaretOffset = 0;
		harness.Activate();

		EditorInput.Type(harness.View.Editor, "greet(");

		await WpfTest.WaitUntilAsync(() => harness.View.RequireSession().SignatureHelp.Required().IsVisible, s_slow, "the signature help to open after the parenthesis");

		Assert.AreEqual(SignatureHelpTriggerKind.TriggerCharacter, server.LastRequest.Required().Context.Required().TriggerKind);
		Assert.AreEqual(0, server.LastActiveParameter);

		// The comma is a retrigger character: the popup refreshes and the second parameter leads.
		EditorInput.Type(harness.View.Editor, "1,");

		await WpfTest.WaitUntilAsync(() => server.LastActiveParameter == 1, s_slow, "the signature help to be asked again after the comma");

		SignatureHelpInformation answer = (await server.GetSignatureHelpAsync(server.LastRequest.Required())).Required();
		string content = VisualText.Read(harness.View.RequireSession().SignatureHelp.Required().BuildContent(answer));

		// The parameter under the caret leads the content (the signature itself is a code block).
		StringAssert.Contains(content, "times");
	});

	[TestMethod]
	public void SignatureHelp_Command_AsksTheServerAtTheCaret() => WpfTest.Run(async () =>
	{
		using FakeLuaServer server = new([]);
		using Harness harness = await Harness.CreateAsync(server, "greet(1, 2");

		harness.View.Editor.CaretOffset = harness.View.Editor.Text.Length;
		harness.Activate();

		Assert.IsTrue(await harness.View.RequestSignatureHelpAsync());
		Assert.IsTrue(harness.View.RequireSession().SignatureHelp.Required().IsVisible);
		Assert.AreEqual(1, server.LastActiveParameter);
	});

	// A long string whose inner lines start with tabs and end with spaces, between code that does the same.
	private const string LongString = "local s = [[  \n\tfirst  \n\t\tsecond  \n]]  \nlocal t = {\n\ta = 1  \n}  \n";

	private static async Task<Harness> CreateLongStringHarnessAsync(FakeLuaServer server)
	{
		Harness harness = await Harness.CreateAsync(server, LongString);

		// The lines inside a string are known once the grammar has read the whole text.
		await WpfTest.WaitUntilAsync(() => harness.View.Highlighting.Session?.GetLineNumbersInsideStrings() is not null, s_slow, "the grammar to read the text");

		return harness;
	}

	[TestMethod]
	public void TheConversions_SpareTheLinesInsideALongString_AndConvertTheCodeAroundIt() => WpfTest.Run(async () =>
	{
		using FakeLuaServer server = new([]);
		using Harness harness = await CreateLongStringHarnessAsync(server);

		Assert.IsTrue(harness.View.Indentation.ConvertToSpaces());
		Assert.AreEqual("local s = [[  \n\tfirst  \n\t\tsecond  \n]]  \nlocal t = {\n    a = 1  \n}  \n", harness.View.Editor.Text.Replace("\r\n", "\n"), "The tabs inside the string are its text; the one of the table is indentation.");

		Assert.IsTrue(harness.View.Indentation.ConvertToTabs());
		Assert.AreEqual(LongString, harness.View.Editor.Text.Replace("\r\n", "\n"));
	});

	[TestMethod]
	public void TheSavePass_SparesTheLinesInsideALongString_AndTheLineThatOpensIt() => WpfTest.Run(async () =>
	{
		using FakeLuaServer server = new([]);
		using Harness harness = await CreateLongStringHarnessAsync(server);

		// The caret is on the empty last line, so only the string itself spares its lines.
		harness.View.Editor.CaretOffset = harness.View.Editor.Document.TextLength;

		Assert.IsTrue(harness.View.ApplySavePass(new SavePassOptions { TrimTrailingWhitespace = true }));

		// The string keeps every space it holds, the opening line included; the code around it is trimmed, and so is what follows the closing bracket, which is no part of the string.
		Assert.AreEqual("local s = [[  \n\tfirst  \n\t\tsecond  \n]]\nlocal t = {\n\ta = 1\n}\n", harness.View.Editor.Text.Replace("\r\n", "\n"));
	});

	[TestMethod]
	public void TheSavePass_SparesTheLineOfTheCaretOfAnotherEditor() => WpfTest.Run(async () =>
	{
		using FakeLuaServer server = new([]);
		using Harness harness = await CreateLongStringHarnessAsync(server);

		int otherCaret = harness.View.Editor.Document.GetLineByNumber(6).EndOffset;

		harness.View.Editor.CaretOffset = harness.View.Editor.Document.TextLength;

		Assert.IsTrue(harness.View.ApplySavePass(new SavePassOptions { TrimTrailingWhitespace = true }, [otherCaret]));
		Assert.AreEqual("local s = [[  \n\tfirst  \n\t\tsecond  \n]]\nlocal t = {\n\ta = 1  \n}\n", harness.View.Editor.Text.Replace("\r\n", "\n"), "Line 6 is where another editor of the file has its caret.");
	});

	private static IReadOnlyList<SemanticToken> Tokens()
		=> [
			new SemanticToken(new TextRange(Text.IndexOf("count", StringComparison.Ordinal), 5), "variable", ["declaration"]),
			new SemanticToken(new TextRange(Text.IndexOf("greet", StringComparison.Ordinal), 5), "function", ["declaration"]),
			new SemanticToken(new TextRange(Text.IndexOf("name", StringComparison.Ordinal), 4), "parameter", ["declaration"]),
			new SemanticToken(new TextRange(Text.IndexOf("print", StringComparison.Ordinal), 5), "variable", ["defaultLibrary", "global"])
		];

	// A language server that publishes the semantic tokens of the document and answers signature help for greet(name, times).
	private sealed class FakeLuaServer(IReadOnlyList<SemanticToken> tokens) : FakeLanguageServerFeatureProvider, ISignatureHelpTriggerCharacters
	{
		public IReadOnlyList<char> TriggerCharacters { get; } = ['('];

		public IReadOnlyList<char> RetriggerCharacters { get; } = [','];

		public SignatureHelpRequest? LastRequest { get; private set; }

		public int? LastActiveParameter { get; private set; }

		public override SemanticTokensSnapshot GetSemanticTokens(DocumentUri documentUri)
			=> new(tokens, version: null);

		public override Task<SignatureHelpInformation?> GetSignatureHelpAsync(SignatureHelpRequest request, CancellationToken cancellationToken = default)
		{
			string before = request.DocumentText[..request.CaretOffset];
			int open = before.LastIndexOf('(');
			int active = open < 0 ? 0 : before[(open + 1)..].Count(static character => character == ',');

			LastRequest = request;
			LastActiveParameter = active;

			SignatureInformation signature = new("greet(name, times)", parameters: [new ParameterInformation("name"), new ParameterInformation("times")]);

			return Task.FromResult<SignatureHelpInformation?>(new SignatureHelpInformation([signature], 0, SignatureActiveParameterSelection.At(active)));
		}
	}

	private sealed class Harness : IDisposable
	{
		private readonly Window _window;
		private readonly ILanguageFeatureSet _set;

		private Harness(ScriptEditorView view, Window window, ILanguageFeatureSet set)
		{
			View = view;
			_window = window;
			_set = set;
		}

		public ScriptEditorView View { get; }

		public static async Task<Harness> CreateAsync(FakeLuaServer server, string text)
		{
			LuaLanguage language = new(_ => server);
			LanguageBinding binding = new(language.Id, ".", ["**/*.lua"], []);
			ScriptEngineProfile profile = new(new("test"), [binding], [], [], [], null);
			ScriptWorkspace workspace = new(@"C:\Project", @"C:\Project\Scripts", @"C:\Project", profile, s_resources);
			LanguageBindingContext context = LanguageBindingContext.Create(workspace, binding, new LuaOptions(), Mock.Of<IDocumentSnapshotSource>(), NullLogger.Instance);
			ILanguageFeatureSet set = language.CreateFeatures(context);

			ScriptEditorView view = new("Lua test", language, s_resources);

			view.Editor.Text = text;
			view.Attach(s_uri, set.Features);

			Window window = new()
			{
				Content = view,
				Width = 1000,
				Height = 700,
				Left = -4000,
				Top = 0,
				ShowInTaskbar = false,
				ShowActivated = false
			};

			window.Show();

			await WpfTest.WaitUntilAsync(() => !view.Highlighting.IsHidden, s_slow, "the editor to be shown");

			return new Harness(view, window, set);
		}

		public void Activate()
		{
			_window.Activate();
			View.Editor.TextArea.Focus();
		}

		public string ColorAt(string piece)
			=> TextRunAt(piece)?.ForegroundBrush is SolidColorBrush brush ? $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}" : "none";

		public bool IsBoldAt(string piece)
			=> TextRunAt(piece)?.Typeface.Weight >= FontWeights.Bold;

		public void Dispose()
		{
			_window.Content = null;
			_window.Close();
			View.Dispose();
			_set.DisposeAsync().AsTask().GetAwaiter().GetResult();
		}

		private TextRunProperties? TextRunAt(string piece)
		{
			int offset = View.Editor.Text.IndexOf(piece, StringComparison.Ordinal);

			if (offset < 0)
				return null;

			TextView textView = View.Editor.TextArea.TextView;
			DocumentLine line = View.Editor.Document.GetLineByOffset(offset);
			int column = offset - line.Offset;

			if (textView.GetVisualLine(line.LineNumber) is not { } visualLine)
				return null;

			foreach (VisualLineElement element in visualLine.Elements)
			{
				if (column >= element.RelativeTextOffset && column < element.RelativeTextOffset + element.DocumentLength)
					return element.TextRunProperties;
			}

			return null;
		}
	}
}
