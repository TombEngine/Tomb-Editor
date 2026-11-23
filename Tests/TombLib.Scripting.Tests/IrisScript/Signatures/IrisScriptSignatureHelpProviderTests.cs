using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.IrisScript.Mnemonics;
using TombLib.Scripting.IrisScript.Services;
using TombLib.Scripting.IrisScript.Signatures;
using TombLib.Scripting.IrisScript.Syntaxes;

namespace TombLib.Scripting.Tests.IrisScript.Signatures;

/// <summary>
/// Direct tests for <see cref="IrisScriptSignatureHelpProvider"/>.
/// </summary>
[TestClass]
public class IrisScriptSignatureHelpProviderTests
{
	private readonly IrisScriptSignatureHelpProvider _signatureHelpProvider;

	public IrisScriptSignatureHelpProviderTests()
	{
		var lineService = new IrisScriptLineService();
		var commandService = new IrisScriptCommandService(lineService, new IrisScriptMnemonicCatalogService(), new IrisScriptSyntaxCatalogService());

		_signatureHelpProvider = new IrisScriptSignatureHelpProvider(commandService);
	}

	[TestMethod]
	public void GetSignatureHelp_InsideKnownCommand_ReturnsSyntaxAndActiveParameter()
	{
		const string text = "[Level]\nLegend= ";
		SignatureHelpInformation? info = _signatureHelpProvider.GetSignatureHelp(new SignatureHelpRequest(DocumentUri.Untitled("test"), text, text.Length));

		Assert.IsNotNull(info);
		StringAssert.Contains(info!.ActiveSignature.Label, "Legend");
		Assert.IsTrue(info.ActiveParameterIndex >= 0);
	}

	[TestMethod]
	public void GetSignatureHelp_OutsideKnownCommand_ReturnsNull()
	{
		const string text = "not a command at all";
		SignatureHelpInformation? info = _signatureHelpProvider.GetSignatureHelp(new SignatureHelpRequest(DocumentUri.Untitled("test"), text, 5));

		Assert.IsNull(info);
	}

	[TestMethod]
	public void GetSignatureHelp_InCommentLine_ReturnsNull()
	{
		const string text = "[Level]\n; Legend= commented out";
		SignatureHelpInformation? info = _signatureHelpProvider.GetSignatureHelp(new SignatureHelpRequest(DocumentUri.Untitled("test"), text, text.Length));

		Assert.IsNull(info);
	}
}
