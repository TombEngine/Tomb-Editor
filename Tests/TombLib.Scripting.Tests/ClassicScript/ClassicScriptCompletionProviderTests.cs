using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.Toolkit.LocalPaths;
using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.ClassicScript.Completion;
using TombLib.Scripting.ClassicScript.Mnemonics;
using TombLib.Scripting.ClassicScript.Services;
using TombLib.Scripting.ClassicScript.Syntaxes;

namespace TombLib.Scripting.Tests.ClassicScript;

/// <summary>
/// Tests for the <see cref="ClassicScriptCompletionProvider"/> contextual argument resolution
/// from the caret position and null-request rejection.
/// </summary>
[TestClass]
public class ClassicScriptCompletionProviderTests
{
	private static ICompletionProvider CreateProvider()
	{
		var lineService = new ClassicScriptLineService();
		var mnemonicCatalogService = new ClassicScriptMnemonicCatalogService();
		var syntaxCatalogService = new ClassicScriptSyntaxCatalogService();
		var commandService = new ClassicScriptCommandService(lineService, mnemonicCatalogService, syntaxCatalogService);

		return new ClassicScriptCompletionProvider(commandService, mnemonicCatalogService);
	}

	[TestMethod]
	public void EmptyLineTrigger_DoesNotOfferTheUnknownTopicAsACommand()
	{
		ICompletionProvider provider = CreateProvider();

		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "[Options]\r\n", 11, ClassicScriptCompletionTriggers.EmptyLine)).GetAwaiter().GetResult();

		Assert.IsTrue(items.Any(item => item.Label == "LoadSave"));
		Assert.IsFalse(items.Any(item => item.Label.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase)));
	}

	[TestMethod]
	public void ContextualTrigger_CaretInSecondArgument_ResolvesArgumentFromCaret()
	{
		ICompletionProvider provider = CreateProvider();

		// The caret sits after the comma, in the second argument, so the index resolved
		// from the caret is beyond the single-argument syntax and yields no items.
		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "Horizon= ENABLED, ", 18, ClassicScriptCompletionTriggers.Contextual)).GetAwaiter().GetResult();

		Assert.AreEqual(0, items.Count);
	}

	[TestMethod]
	public void ContextualTrigger_CaretInFirstArgument_OffersEnabledAndDisabled()
	{
		ICompletionProvider provider = CreateProvider();

		// The caret is inside the first argument, so the syntax resolves the first slot and
		// the ENABLED/DISABLED values are offered.
		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "Horizon= ", 9, ClassicScriptCompletionTriggers.Contextual)).GetAwaiter().GetResult();

		Assert.IsTrue(items.Any(item => item.Label == "ENABLED"));
		Assert.IsTrue(items.Any(item => item.Label == "DISABLED"));
	}

	// The generic editor host asks with an invoked request or a trigger character, never with the contexts of the legacy session coordinator.

	[TestMethod]
	public void InvokedRequest_InTheArgumentsOfACommand_ResolvesTheContextualItemsFromTheCaret()
	{
		ICompletionProvider provider = CreateProvider();

		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(new CompletionRequest(DocumentUri.Untitled("test"), "Horizon= ", 9)).GetAwaiter().GetResult();

		CollectionAssert.AreEquivalent(new[] { "ENABLED", "DISABLED" }, items.Select(item => item.Label).ToArray());
	}

	[TestMethod]
	public void TriggerCharacter_AfterTheEqualsSign_ResolvesTheContextualItemsFromTheCaret()
	{
		ICompletionProvider provider = CreateProvider();

		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "Horizon=", 8, CompletionContext.ForCharacter('='))).GetAwaiter().GetResult();

		Assert.IsTrue(items.Any(item => item.Label == "ENABLED"));
	}

	[TestMethod]
	public void InvokedRequest_OnAnEmptyLine_OffersTheCommandsAndSections()
	{
		ICompletionProvider provider = CreateProvider();

		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(new CompletionRequest(DocumentUri.Untitled("test"), "[Options]\r\n", 11)).GetAwaiter().GetResult();

		Assert.IsTrue(items.Any(item => item.Label == "LoadSave" && item.InsertText == "LoadSave="));
		Assert.IsTrue(items.Any(item => item.Label == "[Level]"));
	}

	[TestMethod]
	public void InvokedRequest_InTheFirstWordOfALine_OffersTheCommandsForTheKernelToFilter()
	{
		ICompletionProvider provider = CreateProvider();

		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(new CompletionRequest(DocumentUri.Untitled("test"), "[Options]\r\nHori", 15)).GetAwaiter().GetResult();

		Assert.IsTrue(items.Any(item => item.Label == "Horizon" && item.InsertText == "Horizon="));
	}

	[TestMethod]
	public void InvokedRequest_InAStringSection_OffersNoCommand()
	{
		ICompletionProvider provider = CreateProvider();

		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(new CompletionRequest(DocumentUri.Untitled("test"), "[Strings]\r\nFi", 13)).GetAwaiter().GetResult();

		Assert.AreEqual(0, items.Count);
	}

	[TestMethod]
	public void InvokedRequest_AfterTheEqualsSignOfACommandWithNoFixedValues_OffersNothing()
	{
		ICompletionProvider provider = CreateProvider();

		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(new CompletionRequest(DocumentUri.Untitled("test"), "Horizon= ENABLED, ", 18)).GetAwaiter().GetResult();

		Assert.AreEqual(0, items.Count);
	}

	[DataTestMethod]
	[DataRow("#INCLUDE ", 9)]
	[DataRow("#INCLUDE \"", 10)]
	[DataRow("#INCLUDE \"Inc", 13)]
	[DataRow("  #include \"", 12)]
	public void InvokedRequest_AfterTheIncludeDirective_OffersNothing(string line, int caret)
	{
		ICompletionProvider provider = CreateProvider();

		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(new CompletionRequest(DocumentUri.Untitled("test"), "[Options]\r\n" + line, 11 + caret)).GetAwaiter().GetResult();

		Assert.AreEqual(0, items.Count);
	}

	[TestMethod]
	public void InvokedRequest_InTheWordOfTheIncludeDirective_StillOffersTheDirective()
	{
		ICompletionProvider provider = CreateProvider();

		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(new CompletionRequest(DocumentUri.Untitled("test"), "[Options]\r\n#INC", 15)).GetAwaiter().GetResult();

		Assert.IsTrue(items.Any(item => item.Label == "#INCLUDE "));
	}

	[TestMethod]
	public void NullRequest_Throws()
	{
		ICompletionProvider provider = CreateProvider();

		Assert.ThrowsException<ArgumentNullException>(() => provider.GetCompletionItemsAsync(null!).GetAwaiter().GetResult());
	}
}
