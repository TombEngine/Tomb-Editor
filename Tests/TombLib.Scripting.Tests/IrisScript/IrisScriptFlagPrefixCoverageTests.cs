using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.Toolkit.LocalPaths;
using System.Text.RegularExpressions;
using TombLib.Scripting.IrisScript.Completion;
using TombLib.Scripting.IrisScript.Mnemonics;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Syntaxes;

namespace TombLib.Scripting.Tests.IrisScript;

/// <summary>
/// Holds which prefixes the syntaxes of the commands name, as in <c>AnimSlotFlags (ASF_...)</c>, and which of them have mnemonic
/// constants to offer: the list of values of an argument is empty where its prefix names none (F107 follow-up).
/// </summary>
[TestClass]
public class IrisScriptFlagPrefixCoverageTests
{
	// The help of TRNG names these prefixes, but the constants file (scripter_constants.txt) of the NG Scripter defines no constant of either,
	// and no other file of the NG Scripter or of the repository holds their values. The language service lists the same gap in its own
	// ReferenceDatasetConsistencyTests (with NSE_, which the syntaxes name only as a flag prefix of a parameter), so a constants file that gains
	// one makes this test ask for the entry to be removed here.
	private static readonly string[] s_prefixesWithoutConstants = ["ASF_", "DWF_"];

	private static readonly Regex s_prefixRegex = new(@"\((?<prefix>[A-Za-z0-9]+_)\.*\)", RegexOptions.CultureInvariant);

	private static string[] GetPrefixesOfTheSyntaxes()
	{
		IEnumerable<string> prefixes = new IrisScriptSyntaxCatalogService()
			.GetCommandSyntaxDefinitions()
			.SelectMany(static definition => s_prefixRegex.Matches(definition.SyntaxText).Select(static match => match.Groups["prefix"].Value));

		return [.. prefixes.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
	}

	[TestMethod]
	public void EveryPrefixOfTheSyntaxes_HasMnemonicConstants_ButThoseTheConstantsFileLacks()
	{
		var catalog = new IrisScriptMnemonicCatalogService();
		string[] prefixes = GetPrefixesOfTheSyntaxes();
		string[] withoutConstants = [.. prefixes.Where(prefix => !catalog.GetAllFlags().Any(flag => flag.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))];

		Assert.IsTrue(prefixes.Length > 20, "The syntaxes name few prefixes: " + string.Join(", ", prefixes));
		CollectionAssert.AreEqual(s_prefixesWithoutConstants, withoutConstants, "Prefixes without a mnemonic constant: " + string.Join(", ", withoutConstants));
	}

	[TestMethod]
	public void TheSlotFlagsOfAnimationSlot_AreOffered_AfterTheCommaAndASpace()
	{
		var lineService = new IrisScriptLineService();
		var mnemonicCatalogService = new IrisScriptMnemonicCatalogService();
		var commandService = new IrisScriptCommandService(lineService, mnemonicCatalogService, new IrisScriptSyntaxCatalogService());
		var provider = new IrisScriptCompletionProvider(commandService, mnemonicCatalogService);

		const string Text = "[Level]\r\nAnimationSlot= 1, ";

		IReadOnlyList<CompletionItem> items = provider.GetCompletionItemsAsync(
			new CompletionRequest(DocumentUri.Untitled("test"), Text, Text.Length, CompletionContext.ForCharacter(' '))).GetAwaiter().GetResult();

		// An empty list cannot tell the data gap from a broken resolution of the argument, so the gap is reported as such.
		if (!mnemonicCatalogService.GetAllFlags().Any(static flag => flag.StartsWith("ASF_", StringComparison.OrdinalIgnoreCase)))
			Assert.Inconclusive("Data gap: scripter_constants.txt has no ASF_ constants");

		Assert.IsTrue(items.Count > 0, "The slot flags of AnimationSlot are not offered although ASF_ constants exist.");
		Assert.IsTrue(items.All(static item => item.Label.StartsWith("ASF_", StringComparison.Ordinal)), string.Join(" ", items.Select(static item => item.Label)));
	}
}
