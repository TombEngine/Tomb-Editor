using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.TRX.Completion;
using TombLib.Scripting.TRX.Hover;
using TombLib.Scripting.TRX.Models;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.Tests.TRX;

/// <summary>
/// The user types JSON5 that is incomplete most of the time. Every caret offset of a set of unfinished fragments must keep the live completion, hover
/// and analysis services safe: no exception, no range outside the text, and the same answer when asked twice (phase 5 review finding 14: these
/// tests guarded the live services before the old studio was deleted).
/// </summary>
[TestClass]
public class TRXIncompleteJson5ResilienceTests
{
	private static readonly DocumentUri s_uri = DocumentUri.Untitled("test");

	private static readonly string[] s_fragments =
	[
		"{",
		"{ levels: [",
		"{ title: \"",
		"{ levels: [{ sequence: [{ type: \"play_m",
		"{ /* unterminated comment",
		"{ key: value,",
		"{ title: \"escaped \\\" quote\", levels: [{ type: \"play_m\" },",
		"{ levels: [{ sequence: [{ type: \"play_m\", /* comment */ name: \"C:\\\\temp\" }], },",
		"",
		"\r\n{\r\n\t\"levels\": [\r\n\t\t{ \"title\": \"Cav",
		"{ \"a\": [[[[",
		"}}]]"
	];

	private static TRXGameFlowSchemaModel CreateModel()
		=> new(
			[
				new TRXGameFlowProperty("title", [TRXGameFlowPropertyType.String], "Display title."),
				new TRXGameFlowProperty("levels", [TRXGameFlowPropertyType.Array], "Level definitions."),
				new TRXGameFlowProperty("type", [TRXGameFlowPropertyType.String], "Entry type.")
			],
			new TRXSchemaKeywords(["levels"], ["title", "type"], ["play_movie"]));

	[TestMethod]
	public void IncompleteFragments_AllCaretOffsetsKeepCompletionAndHoverSafe()
	{
		var schemaService = new StubSchemaService(CreateModel());
		var completionService = new TRXGameFlowCompletionService(schemaService);
		var hoverService = new TRXGameFlowHoverService(schemaService);
		var analyzer = new TrxTextAnalyzer();
		var manager = new CompletionManager(new TRXLineService());

		foreach (string fragment in s_fragments)
		{
			var snapshot = new StringTextSnapshot(fragment);

			for (int offset = 0; offset <= fragment.Length; offset++)
			{
				string where = Describe(fragment, offset);

				// The items the live completion service offers.
				string[] firstItems = [.. completionService.GetCompletionItems(new CompletionRequest(s_uri, fragment, offset)).Select(static item => item.InsertText)];
				string[] secondItems = [.. completionService.GetCompletionItems(new CompletionRequest(s_uri, fragment, offset)).Select(static item => item.InsertText)];

				CollectionAssert.AreEqual(firstItems, secondItems, "Completion items changed. " + where);

				// What the analysis decides about the caret.
				bool ctrlSpace = analyzer.IsValidPositionForCtrlSpaceCompletion(snapshot, offset);
				bool context = analyzer.IsValidContextForCompletion(snapshot, offset);
				string word = analyzer.GetCurrentWordBeingTyped(snapshot, offset);

				Assert.AreEqual(ctrlSpace, analyzer.IsValidPositionForCtrlSpaceCompletion(snapshot, offset), "Ctrl+Space changed. " + where);
				Assert.AreEqual(context, analyzer.IsValidContextForCompletion(snapshot, offset), "The context changed. " + where);
				Assert.AreEqual(word, analyzer.GetCurrentWordBeingTyped(snapshot, offset), "The word changed. " + where);
				Assert.IsTrue(word.Length <= offset, "The word lies before the caret. " + where);

				// What the completion manager makes of it: a range inside the text, and a filtered list that is a subset of the items.
				(int start, int end) = manager.GetCompletionWindowOffsets(snapshot, offset, word);

				Assert.IsTrue(start >= 0 && start <= end && end <= fragment.Length, "The replacement range lies outside the text. " + where);

				IReadOnlyList<CompletionItem> items = completionService.GetCompletionItems(new CompletionRequest(s_uri, fragment, offset));
				string[] filtered = [.. manager.FilterCompletions(items, word).Select(static item => item.InsertText)];

				Assert.IsTrue(filtered.All(firstItems.Contains), "The filter invented an item. " + where);
				Assert.AreEqual(manager.ShouldTriggerCompletionOnEmptyLine(snapshot, offset), manager.ShouldTriggerCompletionOnEmptyLine(snapshot, offset), where);

				// The same words, with a quote typed first (the quote trigger): the word is still before the caret, and nothing throws.
				string quoted = fragment.Insert(offset, "\"");
				var quotedSnapshot = new StringTextSnapshot(quoted);
				string quotedWord = analyzer.GetCurrentWordBeingTyped(quotedSnapshot, offset + 1);

				Assert.IsTrue(quotedWord.Length <= offset + 1, "The word of the quote trigger lies before the caret. " + where);
				_ = manager.GetCompletionWindowOffsets(quotedSnapshot, offset + 1, quotedWord);

				// Hover answers the same twice.
				HoverInformation? firstHover = hoverService.GetHoverInfo(new HoverRequest(s_uri, fragment, offset));
				HoverInformation? secondHover = hoverService.GetHoverInfo(new HoverRequest(s_uri, fragment, offset));

				Assert.AreEqual(firstHover?.SymbolName, secondHover?.SymbolName, where);
				Assert.AreEqual(firstHover?.Content, secondHover?.Content, where);
				Assert.AreEqual(fragment, snapshot.GetText(0, snapshot.TextLength), "The text of the snapshot changed. " + where);
			}
		}
	}

	[TestMethod]
	public void KnownSchemaProperty_StillProducesCompletionAndHoverInformation()
	{
		var schemaService = new StubSchemaService(new TRXGameFlowSchemaModel(
			[new TRXGameFlowProperty("title", [TRXGameFlowPropertyType.String], "Display title.")],
			TRXSchemaKeywords.Empty));
		var completionService = new TRXGameFlowCompletionService(schemaService);
		var hoverService = new TRXGameFlowHoverService(schemaService);
		var analyzer = new TrxTextAnalyzer();
		var manager = new CompletionManager(new TRXLineService());
		const string completionFragment = "{\"tit";
		var snapshot = new StringTextSnapshot(completionFragment);

		string word = analyzer.GetCurrentWordBeingTyped(snapshot, completionFragment.Length);
		IReadOnlyList<CompletionItem> items = manager.FilterCompletions(completionService.GetCompletionItems(new CompletionRequest(s_uri, completionFragment, completionFragment.Length)), word);
		(int start, int end) = manager.GetCompletionWindowOffsets(snapshot, completionFragment.Length, word);

		Assert.IsTrue(items.Any(static item => item.InsertText == "\"title\": "));
		Assert.AreEqual(1, start);
		Assert.AreEqual(completionFragment.Length, end);

		HoverInformation? hover = hoverService.GetHoverInfo(new HoverRequest(s_uri, "{\"title\": ", 3));

		Assert.IsNotNull(hover);
		Assert.AreEqual("title", hover.SymbolName);
		StringAssert.Contains(hover.Content.Value, "Display title.");
	}

	private static string Describe(string fragment, int offset)
		=> $"At offset {offset} in '{fragment}'.";

	private sealed class StubSchemaService(TRXGameFlowSchemaModel model) : ITRXGameFlowSchemaService
	{
		public TRXSchemaLoadState LoadState => TRXSchemaLoadState.Loaded;

		public TRXGameFlowSchemaModel? Model => model;

		public TRXSchemaKeywords Keywords => model.Keywords;
	}
}
