using System.Text;
using TombLib.Scripting.GameFlowScript.Navigation;
using TombLib.Scripting.GameFlowScript.Services;
using TombLib.Scripting.Languages;
using TombLib.Scripting.TRX.Navigation;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The sticky scroll over the real document symbol providers of TRX and GameFlow (plan phase 6): a long file pins the header of the block that holds the first
/// visible line.
/// </summary>
[TestClass]
public class ScriptEditorLanguageSymbolTests
{
	private const int LevelCount = 8;
	private const int LevelLength = 30;

	private static string BuildTrx()
	{
		var text = new StringBuilder("{\n    \"engine\": 1,\n    \"levels\": [\n");

		for (int level = 1; level <= LevelCount; level++)
		{
			_ = text.Append("        // Level ").Append(level).Append(": Level ").Append(level).Append('\n');
			_ = text.Append("        {\n");

			for (int line = 0; line < LevelLength - 3; line++)
				_ = text.Append("            \"injections\": [],\n");

			_ = text.Append("        },\n");
		}

		return text.Append("    ],\n}\n").ToString();
	}

	private static string BuildGameFlow()
	{
		var text = new StringBuilder();

		for (int level = 1; level <= LevelCount; level++)
		{
			_ = text.Append("LEVEL: Level ").Append(level).Append('\n');

			for (int line = 0; line < LevelLength - 2; line++)
				_ = text.Append("  SECRET: ").Append(line).Append('\n');

			_ = text.Append("END:\n");
		}

		return text.ToString();
	}

	private static async Task<ScriptEditorView> ShowAsync(ScriptEditorFixture fixture, string text, LanguageFeatures features)
	{
		ScriptEditorView view = fixture.CreateDetachedView();

		view.Editor.Text = text;
		view.Attach(fixture.Uri, features);

		fixture.Show(view);

		await WpfTest.WaitUntilAsync(() => view.Session?.Symbols?.Symbols.Snapshot.Symbols.Count == LevelCount, because: "the symbols of the file");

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

	[TestMethod]
	public void ALongTrxFile_PinsItsLevelObject_WhileTheFirstVisibleLineIsInsideIt() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = await ShowAsync(fixture, BuildTrx(), new LanguageFeatures { DocumentSymbols = new TrxDocumentSymbolProvider() });

		// Each level is LevelLength lines (its comment, the object and its closing line), after the three lines that open the file.
		int firstLineOfFifth = 4 + (4 * LevelLength);

		await ScrollToLineAsync(view, firstLineOfFifth + 12);
		await WpfTest.WaitUntilAsync(() => HeaderTexts(view).Length == 1, because: "the header of the level object");

		CollectionAssert.AreEqual(new[] { "// Level 5: Level 5" }, HeaderTexts(view).Select(static text => text.Trim()).ToArray());

		await ScrollToLineAsync(view, 1);
		await WpfTest.WaitUntilAsync(() => HeaderTexts(view).Length == 0, because: "no header at the top of the file");
	});

	[TestMethod]
	public void ALongGameFlowScript_PinsItsLevelBlock_WhileTheFirstVisibleLineIsInsideIt() => WpfTest.Run(async () =>
	{
		using ScriptEditorFixture fixture = new();
		using ScriptEditorView view = await ShowAsync(fixture, BuildGameFlow(), new LanguageFeatures { DocumentSymbols = new GameFlowDocumentSymbolProvider(new GameFlowScriptLineService()) });

		int firstLineOfThird = 1 + (2 * LevelLength);

		await ScrollToLineAsync(view, firstLineOfThird + 10);
		await WpfTest.WaitUntilAsync(() => HeaderTexts(view).Length == 1, because: "the header of the level block");

		Assert.AreEqual("LEVEL: Level 3", HeaderTexts(view)[0].Trim());
	});
}
