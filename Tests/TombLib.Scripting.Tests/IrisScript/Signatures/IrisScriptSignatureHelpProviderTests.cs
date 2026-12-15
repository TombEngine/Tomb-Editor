using IrisScript.LanguageService;
using Moq;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using TombLib.Scripting.IrisScript.Mnemonics;
using TombLib.Scripting.IrisScript.ReferenceData;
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

		TextRange range = GetRange(info, 0);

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
		var catalog = new IrisScriptSyntaxCatalogService();
		List<(string Key, string Syntax)> syntaxes = [.. catalog.GetCommandSyntaxDefinitions().Select(static definition => (definition.Key, definition.SyntaxText))];

		Assert.IsTrue(syntaxes.Count > 100, "The catalog has the commands of the language.");

		// The Customize and Parameters subcommands have their own syntaxes.
		int commands = syntaxes.Count;

		foreach (string name in new[] { "Customize", "Parameters" })
		{
			Assert.IsTrue(IrisScriptReferenceSource.Default.Reference.TryGetCommand(name, out ReferenceCommand? command), name + " is a command.");

			foreach (ReferenceSubcommand subcommand in command.Subcommands)
			{
				string? syntax = name == "Customize" ? catalog.GetCustomizeSyntax(subcommand.Name) : catalog.GetParameterSyntax(subcommand.Name);

				Assert.IsNotNull(syntax, $"{name} {subcommand.Name} has a syntax.");

				syntaxes.Add((name + " " + subcommand.Name, syntax));
			}
		}

		Assert.IsTrue(syntaxes.Count > commands, "The subcommands have syntaxes.");

		var failures = new List<string>();

		foreach ((string key, string syntax) in syntaxes)
		{
			if (string.IsNullOrWhiteSpace(syntax))
				continue;

			// The arguments stand after the equals sign of the command, and a comment after a semicolon is none of them.
			int equals = syntax.IndexOf('=');
			bool hasCommand = equals >= 0 && (syntax.IndexOf(',') is var comma && (comma < 0 || equals < comma));
			string text = hasCommand ? syntax[(equals + 1)..] : syntax;

			if (hasCommand && text.IndexOf(';') is var comment and >= 0)
				text = text[..comment];

			string[] arguments = [.. text.Split(',').Select(static argument => argument.Trim())];
			SignatureHelpInformation info = GetSignatureHelp(syntax, 0);

			if (info.ActiveSignature.Parameters.Count != arguments.Length)
			{
				failures.Add($"{key}: {info.ActiveSignature.Parameters.Count} parameters, expected {arguments.Length}");

				continue;
			}

			int searchStart = hasCommand ? equals + 1 : 0;

			for (int i = 0; i < arguments.Length; i++)
			{
				if (arguments[i].Length == 0)
					continue;

				TextRange? range = info.ActiveSignature.GetParameterLabelRange(i);
				int expected = syntax.IndexOf(arguments[i], searchStart, StringComparison.Ordinal);

				if (range is null || range.Value.Offset != expected || range.Value.Length != arguments[i].Length)
					failures.Add($"{key} argument {i} ({arguments[i]}): {range}, expected {expected}");

				searchStart = expected + arguments[i].Length;
			}
		}

		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures.Take(10)));
	}

	[TestMethod]
	public void GetSignatureHelp_ACommentAfterTheLastArgument_IsShownButNotHighlighted()
	{
		string? syntax = new IrisScriptSyntaxCatalogService().GetCommandSyntax("CutPC");

		Assert.IsNotNull(syntax);
		Assert.AreEqual("[PCExtensions] Cut= .TR4 ; Default value", syntax);

		SignatureHelpInformation info = GetSignatureHelp(syntax, 0);
		TextRange range = GetRange(info, 0);

		Assert.AreEqual(1, info.ActiveSignature.Parameters.Count);
		Assert.AreEqual(syntax, info.ActiveSignature.Label, "The comment stays in the label.");
		Assert.AreEqual(".TR4", syntax.Substring(range.Offset, range.Length), "The argument ends before the comment.");
		Assert.AreEqual(".TR4", info.ActiveSignature.Parameters[0].Label);

		// Several arguments: the comment ends the last one, and a comma in it adds no argument.
		const string several = "Cmd= A, B ; note, with a comma";

		info = GetSignatureHelp(several, 1);

		Assert.AreEqual(2, info.ActiveSignature.Parameters.Count);
		AssertSpans(info, several, "A", "B");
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
			TextRange range = GetRange(info, i);

			Assert.AreEqual(expected[i], syntax.Substring(range.Offset, range.Length), $"Argument {i} is found where it stands.");
		}
	}

	private static TextRange GetRange(SignatureHelpInformation info, int index)
	{
		TextRange? range = info.ActiveSignature.GetParameterLabelRange(index);

		Assert.IsNotNull(range, $"Argument {index} has a range.");

		return range.Value;
	}
}
