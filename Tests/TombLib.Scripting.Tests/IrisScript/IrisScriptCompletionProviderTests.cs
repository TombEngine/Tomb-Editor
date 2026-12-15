using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.Toolkit.LocalPaths;
using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Completion;
using TombLib.Scripting.IrisScript.Mnemonics;
using TombLib.Scripting.IrisScript.ReferenceData;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Syntaxes;

namespace TombLib.Scripting.Tests.IrisScript;

/// <summary>
/// Tests for the <see cref="IrisScriptCompletionProvider"/> contextual argument resolution
/// from the caret position and null-request rejection.
/// </summary>
[TestClass]
public class IrisScriptCompletionProviderTests
{
	private static ICompletionProvider CreateProvider()
	{
		var lineService = new IrisScriptLineService();
		var mnemonicCatalogService = new IrisScriptMnemonicCatalogService();
		var syntaxCatalogService = new IrisScriptSyntaxCatalogService();
		var commandService = new IrisScriptCommandService(lineService, mnemonicCatalogService, syntaxCatalogService);

		return new IrisScriptCompletionProvider(commandService, mnemonicCatalogService);
	}

	[TestMethod]
	public void EmptyLineTrigger_DoesNotOfferTheUnknownTopicAsACommand()
	{
		ICompletionProvider provider = CreateProvider();

		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "[Options]\r\n", 11, IrisScriptCompletionTriggers.EmptyLine)).GetAwaiter().GetResult();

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
			new CompletionRequest(DocumentUri.Untitled("test"), "Horizon= ENABLED, ", 18, IrisScriptCompletionTriggers.Contextual)).GetAwaiter().GetResult();

		Assert.AreEqual(0, items.Count);
	}

	[TestMethod]
	public void ContextualTrigger_CaretInFirstArgument_OffersEnabledAndDisabled()
	{
		ICompletionProvider provider = CreateProvider();

		// The caret is inside the first argument, so the syntax resolves the first slot and
		// the ENABLED/DISABLED values are offered.
		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "Horizon= ", 9, IrisScriptCompletionTriggers.Contextual)).GetAwaiter().GetResult();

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

	// Parity recheck P10: the old editor offered the mnemonic constants for a word of any line, and a word after a directive is not a command.
	[DataTestMethod]
	[DataRow("#DEFINE VALUE ")]
	[DataRow("#FIRST_ID ")]
	public void InvokedRequest_InAWordAfterADirective_OffersTheMnemonicConstants_NotTheCommands(string linePrefix)
	{
		ICompletionProvider provider = CreateProvider();
		string flag = new IrisScriptMnemonicCatalogService().GetAllFlags().First(static candidate => candidate.Length > 6 && candidate.Contains('_', StringComparison.Ordinal));
		string line = linePrefix + flag[..5];

		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(new CompletionRequest(DocumentUri.Untitled("test"), "[Options]\r\n" + line, 11 + line.Length)).GetAwaiter().GetResult();

		Assert.IsTrue(items.Any(item => item.Label == flag), "The constant is offered.");
		Assert.IsFalse(items.Any(item => item.Kind == CompletionItemKind.Section || item.Kind == CompletionItemKind.Directive), "No section or directive is offered for a value.");
	}

	// Parity recheck P8 (decision D14): plain TR4 cannot compile the constants of NG, so its completion, like its catalog, offers none; TRNG still does.
	[DataTestMethod]
	[DataRow("#DEFINE X ")]
	[DataRow("#FIRST_ID ")]
	public void TheMnemonicConstants_AreOfferedForTrngOnly_NotForTr4(string linePrefix)
	{
		IrisScriptMnemonicCatalogService trngFlags = new(IrisScriptReferenceSource.Default, IrisScriptDialect.Trng);
		string flag = trngFlags.GetAllFlags().First(static candidate => candidate.Length > 6 && candidate.Contains('_', StringComparison.Ordinal));
		string line = linePrefix + flag[..5];
		var request = new CompletionRequest(DocumentUri.Untitled("test"), "[Options]\r\n" + line, 11 + line.Length);

		Assert.IsTrue(CreateProvider(IrisScriptDialect.Trng).GetCompletionItemsAsync(request).GetAwaiter().GetResult().Any(item => item.Label == flag), "TRNG offers the constant.");
		Assert.IsFalse(CreateProvider(IrisScriptDialect.Tr4).GetCompletionItemsAsync(request).GetAwaiter().GetResult().Any(item => item.Label == flag), "TR4 offers none of the NG constants.");
		Assert.AreEqual(0, new IrisScriptMnemonicCatalogService(IrisScriptReferenceSource.Default, IrisScriptDialect.Tr4).GetAllFlags().Count);
	}

	private static ICompletionProvider CreateProvider(IrisScriptDialect dialect)
	{
		var lineService = new IrisScriptLineService();
		var mnemonicCatalogService = new IrisScriptMnemonicCatalogService(IrisScriptReferenceSource.Default, dialect);
		var syntaxCatalogService = new IrisScriptSyntaxCatalogService();
		var commandService = new IrisScriptCommandService(lineService, mnemonicCatalogService, syntaxCatalogService);

		return new IrisScriptCompletionProvider(commandService, mnemonicCatalogService);
	}

	[TestMethod]
	public void NullRequest_Throws()
	{
		ICompletionProvider provider = CreateProvider();

		Assert.ThrowsException<ArgumentNullException>(() => provider.GetCompletionItemsAsync(null!).GetAwaiter().GetResult());
	}

	// F105: a space typed after an operator opens the values of the argument that starts at the caret.

	[TestMethod]
	public void ATypedSpaceAfterTheEqualsSign_OpensTheValuesOfTheFirstArgument()
	{
		IReadOnlyList<CompletionItem> items = Typed("[Options]\r\nHorizon= ", ' ');

		Assert.IsTrue(items.Any(static item => item.Label == "ENABLED"));
	}

	[DataTestMethod]
	[DataRow("[Level]\r\nCustomize= CUST_BACKGROUND, ", ' ', "BKGDT_")]
	[DataRow("[Level]\r\nEnemy= 1, 100, ", ' ', "NEF_")]
	[DataRow("[Level]\r\nEnemy= 1, 100, NEF_EXPLODE+ ", ' ', "NEF_")]
	public void ASpaceAfterAnOperator_OpensTheValuesOfTheArgument(string text, char typed, string prefix)
	{
		IReadOnlyList<CompletionItem> items = Typed(text, typed);

		Assert.IsTrue(items.Count > 0 && items.All(item => item.Label.StartsWith(prefix, StringComparison.Ordinal)), string.Join(" ", items.Select(static item => item.Label)));
	}

	[DataTestMethod]
	[DataRow("[Level]\r\nName= First ")]
	[DataRow("[Level]\r\n; Horizon= ")]
	[DataRow("[Level]\r\n#INCLUDE ")]
	[DataRow("[Level]\r\nHorizon= ENABLED, ")]
	public void ATypedSpaceAnywhereElse_OpensNothing(string text)
	{
		Assert.AreEqual(0, Typed(text, ' ').Count);
	}

	[TestMethod]
	public void TheProvider_TriggersOnASpace_AndOnTheQuoteOfAnInclude()
	{
		var provider = new IrisScriptIncludeCompletionProvider(CreateProvider());

		CollectionAssert.AreEquivalent(new[] { '"', ' ' }, provider.TriggerCharacters.ToArray());
	}

	// F107: the list is A-Z, as the WinForms editor showed it, and not in the order of the reference catalogs.

	[DataTestMethod]
	[DataRow("[Options]\r\n")]
	[DataRow("[Level]\r\nCustomize= CUST_BACKGROUND, ")]
	[DataRow("[Level]\r\nEnemy= 1, 100, ")]
	[DataRow("Horizon= ")]
	public void AnInvokedList_IsAlphabetical(string text)
	{
		IReadOnlyList<CompletionItem> items = CreateProvider().GetCompletionItemsAsync(new CompletionRequest(DocumentUri.Untitled("test"), text, text.Length)).GetAwaiter().GetResult();

		AssertAlphabetical(items);
	}

	[TestMethod]
	public void TheEmptyLineList_IsAlphabeticalAcrossTheCommandsSectionsAndDirectives()
	{
		IReadOnlyList<CompletionItem> items = CreateProvider().GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "[Options]\r\n", 11, IrisScriptCompletionTriggers.EmptyLine)).GetAwaiter().GetResult();

		Assert.IsTrue(items.Any(static item => item.Kind == CompletionItemKind.Section) && items.Any(static item => item.Kind == CompletionItemKind.Directive));
		AssertAlphabetical(items);
	}

	[TestMethod]
	public void TheContextualList_OfTheValuesOfAnArgument_IsAlphabetical()
	{
		IReadOnlyList<CompletionItem> items = CreateProvider().GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "[Level]\r\nEnemy= 1, 100, ", 24, IrisScriptCompletionTriggers.Contextual)).GetAwaiter().GetResult();

		Assert.IsTrue(items.Count > 2);
		AssertAlphabetical(items);
	}

	[TestMethod]
	public void TheWordList_OfTheConstantsThatStartWithTheWord_IsAlphabetical()
	{
		IReadOnlyList<CompletionItem> items = CreateProvider().GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "NEF_", 4, IrisScriptCompletionTriggers.Word)).GetAwaiter().GetResult();

		Assert.IsTrue(items.Count > 2);
		AssertAlphabetical(items);
	}

	[TestMethod]
	public void TheValuesOfEnabledOrDisabled_AreAlphabetical()
	{
		IReadOnlyList<CompletionItem> items = Typed("[Options]\r\nHorizon= ", ' ');

		CollectionAssert.AreEqual(new[] { "DISABLED", "ENABLED" }, items.Select(static item => item.Label).ToArray());
	}

	[TestMethod]
	public void TheEmptyLineList_KeepsTheGroupsOfTheLegacyEditor_CommandsThenSectionsThenDirectives()
	{
		IReadOnlyList<CompletionItem> items = CreateProvider().GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "[Options]\r\n", 11, IrisScriptCompletionTriggers.EmptyLine)).GetAwaiter().GetResult();

		int[] ranks = [.. items.Select(static item => GetGroupRank(item))];

		CollectionAssert.AreEqual(ranks.Order().ToArray(), ranks, "The groups are mixed.");
		CollectionAssert.AreEqual(new[] { 0, 1, 2 }, ranks.Distinct().ToArray());
		Assert.IsTrue(items.Where(static item => GetGroupRank(item) == 2).Select(static item => item.SortText!).All(static text => text.StartsWith('2')));
	}

	// The order of the constants file of the legacy editor is the lower-cased ordinal one: '_' comes before the letters.
	[TestMethod]
	public void TheConstants_FollowTheLowerCasedOrdinalOrder_SoAnUnderscoreComesBeforeALetter()
	{
		IReadOnlyList<CompletionItem> items = CreateProvider().GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), "ENV_NO", 6, IrisScriptCompletionTriggers.Word)).GetAwaiter().GetResult();

		string[] labels = [.. items.Select(static item => item.Label)];
		int underscore = Array.IndexOf(labels, "ENV_NO_BLOCK_AT_LEFT");
		int letter = Array.IndexOf(labels, "ENV_NON_TRUE");

		Assert.IsTrue(underscore >= 0 && letter > underscore, string.Join(" ", labels));
	}

	private static int GetGroupRank(CompletionItem item)
		=> item.Kind == CompletionItemKind.Section ? 1 : item.Kind == CompletionItemKind.Directive ? 2 : 0;

	private static void AssertAlphabetical(IReadOnlyList<CompletionItem> items)
	{
		Assert.IsTrue(items.Count > 1);

		// The key of the legacy order: the group, then the lower-cased label compared ordinally.
		string[] labels = [.. items.Select(static item => item.Label)];
		string[] expected = [.. items.OrderBy(static item => GetGroupRank(item)).ThenBy(static item => item.Label.ToLowerInvariant(), StringComparer.Ordinal).Select(static item => item.Label)];

		CollectionAssert.AreEqual(expected, labels, "The list is not A-Z.");

		// The fuzzy ranking of a typed word breaks the ties of equal scores by the sort text, so that text orders the items the same way.
		CompletionItem[] bySortText = [.. items.Order(CompletionItem.SortTextComparer)];

		CollectionAssert.AreEqual(items.ToArray(), bySortText, "The sort text does not keep the list A-Z.");
	}

	private static IReadOnlyList<CompletionItem> Typed(string text, char typed)
		=> CreateProvider().GetCompletionItemsAsync(new CompletionRequest(DocumentUri.Untitled("test"), text, text.Length, CompletionContext.ForCharacter(typed))).GetAwaiter().GetResult();
}
