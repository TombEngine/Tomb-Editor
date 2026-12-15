using ICSharpCode.AvalonEdit.Folding;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The block around the caret that the find widget of the editor can be limited to (owner feedback 3): the innermost multi-line symbol of a language that
/// reports functions (Lua), the section of a script that runs to the next one (ClassicScript), and the fold where the language has no symbols.
/// </summary>
[TestClass]
public class ScriptEditorBlockTests
{
	private const string LuaText = "local Alpha = {}\nfunction Alpha.Run(value)\n\tlocal total = value + 1\n\tlocal function inner()\n\t\treturn total\n\tend\n\treturn inner()\nend\nlocal x = 3\n";

	private const string ClassicText = "[Language]\nFile= 0,English.txt\n; a trailing comment\n\n[Options]\nFlags= 1\n; the last comment\n";

	private static async Task<ScriptEditorView> ShowAsync(ScriptEditorFixture fixture, string text, IDocumentSymbolProvider? symbols)
	{
		ScriptEditorView view = fixture.CreateDetachedView();

		view.Editor.Text = text;
		view.Attach(fixture.Uri, symbols is null ? new LanguageFeatures() : new LanguageFeatures { DocumentSymbols = symbols });

		fixture.Show(view);

		if (symbols is not null)
			await WpfTest.WaitUntilAsync(() => view.Session?.Symbols?.Symbols.Snapshot.Symbols.Count > 0, because: "the symbols of the script");

		return view;
	}

	private static int At(string text, string needle)
		=> text.IndexOf(needle, StringComparison.Ordinal);

	[TestMethod]
	public void ALuaFunction_IsTheBlockOfItsBody_AndTheInnerFunctionIsTheBlockInsideIt() => WpfTest.Run(async () =>
	{
		using var fixture = new ScriptEditorFixture();

		ScriptEditorView view = await ShowAsync(fixture, LuaText, new LuaShapedSymbols());

		FindBlockShape inner = Shape(view.GetBlockAt(At(LuaText, "return total")));
		FindBlockShape outer = Shape(view.GetBlockAt(At(LuaText, "return inner")));

		Assert.AreEqual("inner", inner.Name);
		Assert.AreEqual(At(LuaText, "local function inner"), inner.Offset);
		Assert.AreEqual("Alpha.Run", outer.Name);
		Assert.AreEqual(At(LuaText, "function Alpha.Run"), outer.Offset);

		// A function ends where the language says: the text after its last line is no part of it.
		Assert.AreEqual(At(LuaText, "end\nlocal x") + "end".Length, outer.End);
	});

	[TestMethod]
	public void ALuaVariableOfOneLine_IsNoBlock_AndTheCaretBetweenFunctionsHasNone() => WpfTest.Run(async () =>
	{
		using var fixture = new ScriptEditorFixture();

		ScriptEditorView view = await ShowAsync(fixture, LuaText, new LuaShapedSymbols());

		Assert.IsNull(view.GetBlockAt(At(LuaText, "local Alpha") + 3), "A variable of one line is no scope.");
		Assert.IsNull(view.GetBlockAt(At(LuaText, "local x") + 3));
	});

	[TestMethod]
	public void AClassicScriptSection_RunsToTheNextSection_SoItsCommentsAreInIt_AndTheLastOneToTheEndOfTheText() => WpfTest.Run(async () =>
	{
		using var fixture = new ScriptEditorFixture();

		ScriptEditorView view = await ShowAsync(fixture, ClassicText, new ClassicShapedSymbols());

		FindBlockShape first = Shape(view.GetBlockAt(At(ClassicText, "a trailing comment")));
		FindBlockShape last = Shape(view.GetBlockAt(At(ClassicText, "the last comment")));

		Assert.AreEqual("Language", first.Name);
		Assert.AreEqual(0, first.Offset);
		Assert.AreEqual(At(ClassicText, "[Options]"), first.End, "The section ends where the next one starts.");
		Assert.AreEqual("Options", last.Name);
		Assert.AreEqual(ClassicText.Length, last.End, "The last section runs to the end of the text.");
	});

	[TestMethod]
	public void WithNoSymbols_TheFoldThatHoldsTheCaretIsTheBlock_NamedByItsFirstLine() => WpfTest.Run(async () =>
	{
		using var fixture = new ScriptEditorFixture();

		ScriptEditorView view = await ShowAsync(fixture, LuaText, symbols: null);

		FoldingManager folds = FoldingManager.Install(view.Editor.TextArea);

		_ = folds.CreateFolding(At(LuaText, "function Alpha.Run"), At(LuaText, "end\nlocal x") + 3);
		_ = folds.CreateFolding(At(LuaText, "local function inner"), At(LuaText, "\treturn inner") - 1);

		Assert.AreEqual("local function inner()", view.GetBlockAt(At(LuaText, "return total"))?.Name, "The innermost fold names itself by its first line.");
		Assert.AreEqual("function Alpha.Run(value)", view.GetBlockAt(At(LuaText, "return inner"))?.Name);
		Assert.IsNull(view.GetBlockAt(At(LuaText, "local x") + 2), "No fold holds the last line.");

		FoldingManager.Uninstall(folds);
	});

	private static FindBlockShape Shape(Nickelony.CodeKit.Editor.FindReplace.FindBlock? block)
	{
		Assert.IsNotNull(block);

		return new FindBlockShape(block.Value.Name, block.Value.Range.Offset, block.Value.Range.EndOffset);
	}

	private readonly record struct FindBlockShape(string Name, int Offset, int End);

	// What a Lua server reports: a variable of one line, a function with a nested function, a variable of one line.
	private sealed class LuaShapedSymbols : IDocumentSymbolProvider
	{
		public Task<IReadOnlyList<DocumentSymbol>?> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
		{
			string text = request.DocumentText;

			static TextRange Span(string text, string from, string to)
				=> TextRange.FromBounds(text.IndexOf(from, StringComparison.Ordinal), text.IndexOf(to, text.IndexOf(from, StringComparison.Ordinal), StringComparison.Ordinal) + to.Length);

			DocumentSymbol inner = new("inner", DocumentSymbolKind.Function, Span(text, "local function inner", "end"));
			int runEnd = text.IndexOf("end\nlocal x", StringComparison.Ordinal) + "end".Length;
			DocumentSymbol run = new("Alpha.Run", DocumentSymbolKind.Function, TextRange.FromBounds(text.IndexOf("function Alpha.Run", StringComparison.Ordinal), runEnd))
			{
				Children = [inner]
			};

			IReadOnlyList<DocumentSymbol> symbols =
			[
				new DocumentSymbol("Alpha", DocumentSymbolKind.Variable, Span(text, "local Alpha", "{}")),
				run,
				new DocumentSymbol("x", DocumentSymbolKind.Variable, Span(text, "local x", "3")),
			];

			return Task.FromResult<IReadOnlyList<DocumentSymbol>?>(symbols);
		}
	}

	// What the symbol provider of a ClassicScript file reports: a section runs from its header to its last statement, and no further.
	private sealed class ClassicShapedSymbols : IDocumentSymbolProvider
	{
		public Task<IReadOnlyList<DocumentSymbol>?> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
		{
			string text = request.DocumentText;

			IReadOnlyList<DocumentSymbol> symbols =
			[
				new DocumentSymbol("Language", DocumentSymbolKind.Section, TextRange.FromBounds(0, text.IndexOf("English.txt", StringComparison.Ordinal) + "English.txt".Length)),
				new DocumentSymbol("Options", DocumentSymbolKind.Section, TextRange.FromBounds(text.IndexOf("[Options]", StringComparison.Ordinal), text.IndexOf("Flags= 1", StringComparison.Ordinal) + "Flags= 1".Length)),
			];

			return Task.FromResult<IReadOnlyList<DocumentSymbol>?>(symbols);
		}
	}
}
