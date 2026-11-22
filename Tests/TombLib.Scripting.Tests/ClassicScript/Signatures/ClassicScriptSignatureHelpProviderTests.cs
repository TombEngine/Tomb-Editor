using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.ClassicScript.Mnemonics;
using TombLib.Scripting.ClassicScript.Services;
using TombLib.Scripting.ClassicScript.Signatures;
using TombLib.Scripting.ClassicScript.Syntaxes;

namespace TombLib.Scripting.Tests.ClassicScript.Signatures;

/// <summary>
/// Direct tests for <see cref="ClassicScriptSignatureHelpProvider"/>.
/// </summary>
[TestClass]
public class ClassicScriptSignatureHelpProviderTests
{
	private readonly ClassicScriptSignatureHelpProvider _signatureHelpProvider;

	public ClassicScriptSignatureHelpProviderTests()
	{
		var lineService = new ClassicScriptLineService();
		var commandService = new ClassicScriptCommandService(lineService, new ClassicScriptMnemonicCatalogService(), new ClassicScriptSyntaxCatalogService());

		_signatureHelpProvider = new ClassicScriptSignatureHelpProvider(commandService);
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
