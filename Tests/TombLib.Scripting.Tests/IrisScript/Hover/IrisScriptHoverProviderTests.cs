using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.IrisScript.Hover;
using TombLib.Scripting.IrisScript.Mnemonics;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Syntaxes;
using TombLib.Scripting.IrisScript.Types;

namespace TombLib.Scripting.Tests.IrisScript.Hover;

/// <summary>
/// Direct tests for <see cref="IrisScriptHoverProvider"/> covering commands,
/// section headers, directives, mnemonics, and invalid contexts.
/// </summary>
[TestClass]
public class IrisScriptHoverProviderTests
{
	private readonly IrisScriptHoverProvider _hoverProvider;

	public IrisScriptHoverProviderTests()
	{
		var lineService = new IrisScriptLineService();
		var mnemonicCatalogService = new IrisScriptMnemonicCatalogService();
		var syntaxCatalogService = new IrisScriptSyntaxCatalogService();
		var commandService = new IrisScriptCommandService(lineService, mnemonicCatalogService, syntaxCatalogService);

		_hoverProvider = new IrisScriptHoverProvider(lineService, commandService, mnemonicCatalogService);
	}

	[TestMethod]
	public void GetHoverInfo_KnownCommand_ReturnsCommandHover()
	{
		const string text = "Legend= 42";
		HoverInformation? hoverInfo = _hoverProvider.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), text, 1));

		Assert.IsNotNull(hoverInfo);
		StringAssert.Contains(hoverInfo!.Content.Value, "Legend");
		Assert.AreEqual("Legend", hoverInfo.SymbolName);
	}

	[TestMethod]
	public void GetHoverInfo_SectionHeader_ReturnsSectionHoverWithTypedDiscriminator()
	{
		const string text = "[Level]";
		HoverInformation? hoverInfo = _hoverProvider.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), text, 1));

		Assert.IsNotNull(hoverInfo);
		Assert.AreEqual(new IrisScriptObjectDiscriminator(IrisScriptObjectType.Section), hoverInfo!.DefinitionDiscriminator);
	}

	[TestMethod]
	public void GetHoverInfo_Directive_ReturnsDirectiveHover()
	{
		const string text = "#include \"file.txt\"";
		HoverInformation? hoverInfo = _hoverProvider.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), text, 2));

		Assert.IsNotNull(hoverInfo);
		Assert.AreEqual("#include", hoverInfo!.SymbolName);
	}

	[TestMethod]
	public void GetHoverInfo_UnknownWord_ReturnsNull()
	{
		// A bare word that is not a command, section, directive, number, or mnemonic
		// yields no hover information.
		const string text = "hello";
		HoverInformation? hoverInfo = _hoverProvider.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), text, 1));

		Assert.IsNull(hoverInfo);
	}

	[TestMethod]
	public void GetHoverInfo_InvalidContext_ReturnsNull()
	{
		// Hovering a plain decimal value that is not a known mnemonic yields no hover.
		const string text = "Legend= 1234";
		HoverInformation? hoverInfo = _hoverProvider.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), text, text.IndexOf("1234", StringComparison.Ordinal) + 2));

		Assert.IsNull(hoverInfo);
	}

	[TestMethod]
	public void GetHoverInfo_SectionHeader_NamesTheSection()
	{
		const string text = "[Options]";
		HoverInformation? hoverInfo = _hoverProvider.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), text, 3));

		Assert.IsNotNull(hoverInfo);
		Assert.AreEqual("[Options]", hoverInfo.SymbolName, "The word of a header is the text in its brackets, as the catalog lists a section.");
	}

	[TestMethod]
	public void GetHoverInfo_ConstantInAFlagArgument_NamesTheConstant()
	{
		// A constant of a flag argument resolves by its name, as the old lookup did; its value is no part of the question.
		const string text = "Customize= CUST_BAR, 5";
		HoverInformation? hoverInfo = _hoverProvider.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), text, text.IndexOf("CUST_BAR", StringComparison.Ordinal) + 3));

		Assert.IsNotNull(hoverInfo);
		Assert.AreEqual("CUST_BAR", hoverInfo.SymbolName);
	}

	[TestMethod]
	public void GetHoverInfo_ConstantOutsideAFlagArgument_NamesTheConstant()
	{
		const string text = "Legend= CUST_BAR";
		HoverInformation? hoverInfo = _hoverProvider.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), text, text.IndexOf("CUST_BAR", StringComparison.Ordinal) + 3));

		Assert.IsNotNull(hoverInfo);
		Assert.AreEqual("CUST_BAR", hoverInfo.SymbolName);
	}

	[TestMethod]
	public void GetHoverInfo_NoHoverStringTellsToPressF12()
	{
		string[] texts = ["[Options]", "Legend= 42", "#include \"file.txt\"", "Customize= CUST_BAR, 5", "Legend= CUST_BAR"];

		foreach (string text in texts)
		{
			for (int offset = 1; offset < text.Length; offset++)
			{
				HoverInformation? hoverInfo = _hoverProvider.GetHoverInfo(new HoverRequest(DocumentUri.Untitled("test"), text, offset));

				if (hoverInfo is not null)
					Assert.IsFalse(hoverInfo.Content.Value.Contains("F12", StringComparison.OrdinalIgnoreCase), $"{text} at {offset}: {hoverInfo.Content.Value}");
			}
		}
	}
}
