using Moq;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.Text;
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

	[TestMethod]
	public void GetSignatureHelp_TheFirstArgumentIsLocatedPastTheEqualsSign_NotInTheNameOfTheCommand()
	{
		const string syntax = "AnimationSlot= Slot, AnimSlotFlags (ASF_...), AnimIndex";
		SignatureHelpInformation info = GetSignatureHelp(syntax, 0);

		Assert.AreEqual(0, info.ActiveParameterIndex);
		AssertSpans(info, syntax, "Slot", "AnimSlotFlags (ASF_...)", "AnimIndex");
		Assert.AreEqual(syntax.IndexOf("= Slot", StringComparison.Ordinal) + 2, info.ActiveSignature.GetParameterLabelRange(0)?.Offset, "Slot is the argument, not the end of AnimationSlot.");
	}

	[TestMethod]
	public void GetSignatureHelp_TheRealAnimationSlotSyntax_HighlightsTheFirstArgument()
	{
		const string text = "[Level]\nAnimationSlot= ";
		SignatureHelpInformation? info = _signatureHelpProvider.GetSignatureHelp(new SignatureHelpRequest(DocumentUri.Untitled("test"), text, text.Length));

		Assert.IsNotNull(info);

		TextRange range = info.ActiveSignature.GetParameterLabelRange(0)!.Value;

		Assert.AreEqual("Slot", info.ActiveSignature.Label.Substring(range.Offset, range.Length));
		Assert.IsTrue(range.Offset > info.ActiveSignature.Label.IndexOf('='), "The argument stands past the equals sign.");
	}

	[TestMethod]
	public void GetSignatureHelp_AnArgumentNamedLikeTheCommandOrAnEarlierArgument_KeepsItsOwnSpan()
	{
		const string syntax = "Mode= Mode, Value, Valuer, Mode";
		SignatureHelpInformation info = GetSignatureHelp(syntax, 3);

		AssertSpans(info, syntax, "Mode", "Value", "Valuer", "Mode");
		Assert.AreEqual(6, info.ActiveSignature.GetParameterLabelRange(0)?.Offset, "The first Mode is the argument, not the name of the command.");
		Assert.AreEqual(syntax.LastIndexOf("Mode", StringComparison.Ordinal), info.ActiveSignature.GetParameterLabelRange(3)?.Offset);
		Assert.AreEqual(3, info.ActiveParameterIndex);
	}

	[TestMethod]
	public void GetSignatureHelp_TwoArgumentsWithTheSameName_EachHasItsOwnSpan()
	{
		const string syntax = "Cmd= Same, Same, Same";
		SignatureHelpInformation info = GetSignatureHelp(syntax, 1);

		AssertSpans(info, syntax, "Same", "Same", "Same");

		int first = syntax.IndexOf("Same", StringComparison.Ordinal);

		Assert.AreEqual(first, info.ActiveSignature.GetParameterLabelRange(0)?.Offset);
		Assert.AreEqual(first + 6, info.ActiveSignature.GetParameterLabelRange(1)?.Offset);
		Assert.AreEqual(first + 12, info.ActiveSignature.GetParameterLabelRange(2)?.Offset);
	}

	[TestMethod]
	public void GetSignatureHelp_ACaretPastTheLastArgument_SelectsTheLastArgumentAndItsSpan()
	{
		const string syntax = "Cmd= Cmd, Array...";
		SignatureHelpInformation info = GetSignatureHelp(syntax, 9);

		Assert.AreEqual(1, info.ActiveParameterIndex);
		AssertSpans(info, syntax, "Cmd", "Array...");
	}

	[TestMethod]
	public void GetSignatureHelp_ASyntaxWithoutAnEqualsSign_StartsTheFirstArgumentAtTheStart()
	{
		const string syntax = "Alpha, Beta,";
		SignatureHelpInformation info = GetSignatureHelp(syntax, 0);

		Assert.AreEqual(3, info.ActiveSignature.Parameters.Count);
		Assert.AreEqual(new TextRange(0, 5), info.ActiveSignature.GetParameterLabelRange(0));
		Assert.AreEqual(new TextRange(7, 4), info.ActiveSignature.GetParameterLabelRange(1));
		Assert.AreEqual(string.Empty, info.ActiveSignature.Parameters[2].Label);
	}

	[TestMethod]
	public void GetSignatureHelp_EveryArgumentOfEverySyntaxOfTheCatalog_IsLocatedAfterTheEqualsSignInOrder()
	{
		IReadOnlyList<IrisScriptSyntaxDefinition> definitions = new IrisScriptSyntaxCatalogService().GetCommandSyntaxDefinitions();
		var failures = new List<string>();

		Assert.IsTrue(definitions.Count > 100, "The catalog has the commands of the language.");

		foreach (IrisScriptSyntaxDefinition definition in definitions)
		{
			string syntax = definition.SyntaxText;

			if (string.IsNullOrWhiteSpace(syntax))
				continue;

			int equals = syntax.IndexOf('=');
			string[] arguments = [.. (equals >= 0 ? syntax[(equals + 1)..] : syntax).Split(',').Select(static argument => argument.Trim())];
			int searchStart = equals + 1;

			for (int i = 0; i < arguments.Length; i++)
			{
				SignatureHelpInformation info = GetSignatureHelp(syntax, i);
				TextRange? range = info.ActiveSignature.GetParameterLabelRange(i);
				int expected = arguments[i].Length == 0 ? -1 : syntax.IndexOf(arguments[i], searchStart, StringComparison.Ordinal);

				if (arguments[i].Length > 0 && (range is null || range.Value.Offset != expected || syntax.Substring(range.Value.Offset, range.Value.Length) != arguments[i]))
					failures.Add($"{definition.Key} argument {i} ({arguments[i]}): {range}, expected {expected}");

				if (expected >= 0)
					searchStart = expected + arguments[i].Length;
			}
		}

		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures.Take(10)));
	}

	private static SignatureHelpInformation GetSignatureHelp(string syntax, int argumentIndex)
	{
		var commandService = new Mock<IIrisScriptCommandService>();

		commandService.Setup(service => service.GetCommandSyntax(It.IsAny<ITextSnapshot>(), It.IsAny<int>())).Returns(syntax);
		commandService.Setup(service => service.GetArgumentIndexAtOffset(It.IsAny<ITextSnapshot>(), It.IsAny<int>())).Returns(argumentIndex);

		SignatureHelpInformation? info = new IrisScriptSignatureHelpProvider(commandService.Object).GetSignatureHelp(new SignatureHelpRequest(DocumentUri.Untitled("test"), "x", 0));

		Assert.IsNotNull(info);

		return info;
	}

	private static void AssertSpans(SignatureHelpInformation info, string syntax, params string[] expected)
	{
		SignatureInformation signature = info.ActiveSignature;

		Assert.AreEqual(expected.Length, signature.Parameters.Count);

		for (int i = 0; i < expected.Length; i++)
		{
			TextRange range = signature.GetParameterLabelRange(i)!.Value;

			Assert.AreEqual(expected[i], syntax.Substring(range.Offset, range.Length), $"Argument {i} is found where it stands.");
		}
	}
}
