using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.TRX.Completion;
using TombLib.Scripting.TRX.Hover;
using TombLib.Scripting.TRX.Models;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.Tests.TRX;

/// <summary>
/// The user types JSON5 that is incomplete most of the time. Every caret offset of a set of unfinished fragments must keep the live completion and
/// hover services safe: no exception, and the same answer when asked twice.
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

		foreach (string fragment in s_fragments)
		{
			for (int offset = 0; offset <= fragment.Length; offset++)
			{
				string where = Describe(fragment, offset);

				string[] firstItems = [.. completionService.GetCompletionItems(new CompletionRequest(s_uri, fragment, offset)).Select(static item => item.InsertText)];
				string[] secondItems = [.. completionService.GetCompletionItems(new CompletionRequest(s_uri, fragment, offset)).Select(static item => item.InsertText)];

				CollectionAssert.AreEqual(firstItems, secondItems, "Completion items changed. " + where);

				HoverInformation? firstHover = hoverService.GetHoverInfo(new HoverRequest(s_uri, fragment, offset));
				HoverInformation? secondHover = hoverService.GetHoverInfo(new HoverRequest(s_uri, fragment, offset));

				Assert.AreEqual(firstHover?.SymbolName, secondHover?.SymbolName, where);
				Assert.AreEqual(firstHover?.Content, secondHover?.Content, where);
			}
		}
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
