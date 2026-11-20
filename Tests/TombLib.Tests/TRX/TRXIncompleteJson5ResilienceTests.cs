using Nickelony.Toolkit.LocalPaths;
using ICSharpCode.AvalonEdit.Document;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Completion;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.UI.Completion;
using TombLib.Scripting.TRX.Completion;
using TombLib.Scripting.TRX.Hover;
using TombLib.Scripting.TRX.Models;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Tests;

[TestClass]
public class TRXIncompleteJson5ResilienceTests
{
	private static readonly string[] Fragments =
	[
		"{",
		"{ levels: [",
		"{ title: \"",
		"{ levels: [{ sequence: [{ type: \"play_m",
		"{ /* unterminated comment",
		"{ key: value,",
		"{ title: \"escaped \\\" quote\", levels: [{ type: \"play_m\" },",
		"{ levels: [{ sequence: [{ type: \"play_m\", /* comment */ name: \"C:\\\\temp\" }], },"
	];

	[TestMethod]
	public void IncompleteFragments_AllCaretOffsetsKeepCompletionAndHoverSafe()
	{
		var schemaService = new StubSchemaService(new TRXGameFlowSchemaModel(
			[
				new TRXGameFlowProperty("title", [TRXGameFlowPropertyType.String], "Display title."),
				new TRXGameFlowProperty("levels", [TRXGameFlowPropertyType.Array], "Level definitions."),
				new TRXGameFlowProperty("type", [TRXGameFlowPropertyType.String], "Entry type.")
			],
			new TRXSchemaKeywords(["levels"], ["title", "type"], ["play_movie"])));
		var completionService = new TRXGameFlowCompletionService(schemaService);
		var coordinator = new TRXCompletionSessionCoordinator(
			completionService,
			new TextAnalysisService(),
			new CompletionManager(new TRXLineService()));
		var hoverService = new TRXGameFlowHoverService(schemaService);

		foreach (string fragment in Fragments)
		{
			for (int offset = 0; offset <= fragment.Length; offset++)
			{
				var document = new TextDocument(fragment);
				CompletionSessionDirective firstCtrlSpace = coordinator.GetCtrlSpaceDirectiveAsync(DocumentUri.Untitled("test"), document, offset, false).GetAwaiter().GetResult();
				CompletionSessionDirective secondCtrlSpace = coordinator.GetCtrlSpaceDirectiveAsync(DocumentUri.Untitled("test"), document, offset, false).GetAwaiter().GetResult();
				AssertStable(firstCtrlSpace, secondCtrlSpace, fragment, offset, "Ctrl+Space");
				AssertValidRange(firstCtrlSpace, fragment, offset, "Ctrl+Space");

				CompletionSessionDirective firstQuoteTrigger = coordinator.GetTextEnteredDirectiveAsync(DocumentUri.Untitled("test"), document, offset, "\"", false).GetAwaiter().GetResult();
				CompletionSessionDirective secondQuoteTrigger = coordinator.GetTextEnteredDirectiveAsync(DocumentUri.Untitled("test"), document, offset, "\"", false).GetAwaiter().GetResult();
				AssertStable(firstQuoteTrigger, secondQuoteTrigger, fragment, offset, "quote trigger");
				AssertValidRange(firstQuoteTrigger, fragment, offset, "quote trigger");

				HoverInformation? firstHover = hoverService.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), fragment, offset));
				HoverInformation? secondHover = hoverService.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), fragment, offset));
				Assert.AreEqual(firstHover?.SymbolName, secondHover?.SymbolName, Describe(fragment, offset));
				Assert.AreEqual(firstHover?.Content, secondHover?.Content, Describe(fragment, offset));
				Assert.AreEqual(fragment, document.Text, Describe(fragment, offset));
			}
		}
	}

	[TestMethod]
	public void KnownSchemaProperty_StillProducesCompletionAndHoverInformation()
	{
		var schemaService = new StubSchemaService(new TRXGameFlowSchemaModel(
			[new TRXGameFlowProperty("title", [TRXGameFlowPropertyType.String], "Display title.")],
			TRXSchemaKeywords.Empty));
		var coordinator = new TRXCompletionSessionCoordinator(
			new TRXGameFlowCompletionService(schemaService),
			new TextAnalysisService(),
			new CompletionManager(new TRXLineService()));
		var hoverService = new TRXGameFlowHoverService(schemaService);
		const string completionFragment = "{\"tit";

		CompletionSessionDirective decision = coordinator.GetCtrlSpaceDirectiveAsync(DocumentUri.Untitled("test"), 
			new TextDocument(completionFragment),
			completionFragment.Length,
			false).GetAwaiter().GetResult();

		Assert.IsNotNull(decision.Items);
		Assert.IsTrue(decision.Items.Any(item => item.InsertText == "\"title\": "));
		Assert.AreEqual(1, decision.ReplacementRange?.Offset);
		Assert.AreEqual(completionFragment.Length, decision.ReplacementRange?.EndOffset);

		HoverInformation? hover = hoverService.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), "{\"title\": ", 3));

		Assert.IsNotNull(hover);
		Assert.AreEqual("title", hover.SymbolName);
		StringAssert.Contains(hover.Content.Value, "Display title.");
	}

	private static void AssertStable(
		CompletionSessionDirective first,
		CompletionSessionDirective second,
		string fragment,
		int offset,
		string operation)
	{
		string message = $"{operation} changed at offset {offset} in '{fragment}'.";
		Assert.AreEqual(first.ShouldClose, second.ShouldClose, message);
		Assert.AreEqual(first.ReplacementRange?.Offset, second.ReplacementRange?.Offset, message);
		Assert.AreEqual(first.ReplacementRange?.EndOffset, second.ReplacementRange?.EndOffset, message);

		string[] firstItems = first.Items?.Select(item => item.InsertText).ToArray() ?? [];
		string[] secondItems = second.Items?.Select(item => item.InsertText).ToArray() ?? [];
		CollectionAssert.AreEqual(firstItems, secondItems, message);
	}

	private static void AssertValidRange(
		CompletionSessionDirective decision,
		string fragment,
		int offset,
		string operation)
	{
		if (decision.ReplacementRange?.Offset is not int startOffset || decision.ReplacementRange?.EndOffset is not int endOffset)
			return;

		Assert.IsTrue(startOffset >= 0, Describe(fragment, offset, operation));
		Assert.IsTrue(startOffset <= endOffset, Describe(fragment, offset, operation));
		Assert.IsTrue(endOffset <= fragment.Length, Describe(fragment, offset, operation));
	}

	private static string Describe(string fragment, int offset, string operation = "Hover")
		=> $"{operation} failed at offset {offset} in '{fragment}'.";

	private sealed class StubSchemaService(TRXGameFlowSchemaModel model) : ITRXGameFlowSchemaService
	{
		public TRXSchemaLoadState LoadState => TRXSchemaLoadState.Loaded;

		public TRXGameFlowSchemaModel? Model => model;

		public TRXSchemaKeywords Keywords => model.Keywords;
	}
}