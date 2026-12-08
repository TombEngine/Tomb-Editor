using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using TombLib.Scripting.IrisScript.Services;

namespace TombLib.Scripting.IrisScript.Signatures;

/// <summary>
/// Resolves signature help information for IrisScript commands.
/// </summary>
public sealed class IrisScriptSignatureHelpProvider : ISignatureHelpProvider
{
	private readonly IIrisScriptCommandService _commandService;

	/// <summary>
	/// Initializes a new instance of the <see cref="IrisScriptSignatureHelpProvider"/> class.
	/// </summary>
	/// <param name="commandService">The command service used to resolve command syntax.</param>
	public IrisScriptSignatureHelpProvider(IIrisScriptCommandService commandService)
		=> _commandService = commandService;

	/// <inheritdoc/>
	public Task<SignatureHelpInformation?> GetSignatureHelpAsync(SignatureHelpRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(GetSignatureHelp(request));
	}

	/// <summary>
	/// Gets the signature help for the given request.
	/// </summary>
	/// <param name="request">The signature help request.</param>
	/// <returns>The signature help information, or <c>null</c> when the caret is not inside a known command.</returns>
	public SignatureHelpInformation? GetSignatureHelp(SignatureHelpRequest request)
	{
		var source = new StringTextSnapshot(request.DocumentText);
		string? syntax = _commandService.GetCommandSyntax(source, request.CaretOffset);

		if (string.IsNullOrWhiteSpace(syntax))
			return null;

		int activeParameterIndex = _commandService.GetArgumentIndexAtOffset(source, request.CaretOffset);

		// The list-based model resolves the effective active parameter against the signature's
		// parameter list, so the syntax text's comma-separated argument fragments become the
		// parameters; the fragments are literal substrings of the label.
		string[] argumentTexts = syntax.Split(',');
		var parameters = new List<ParameterInformation>(argumentTexts.Length);

		for (int i = 0; i < argumentTexts.Length; i++)
		{
			string argument = argumentTexts[i].Trim();

			if (i == 0 && argument.Contains('='))
				argument = argument[(argument.IndexOf('=') + 1)..].Trim();

			parameters.Add(new ParameterInformation(argument));
		}

		// A caret past the last argument selects the last parameter here; the shared payload applies
		// the LSP default (first parameter) to an out-of-range index, so the provider clamps its own
		// caret-derived index to keep the local highlight behavior. This is by design: the last parameter of a
		// command is often an array that takes the values past the end, so the signature popup and the status
		// bar hint both keep it highlighted there.
		activeParameterIndex = Math.Clamp(activeParameterIndex, 0, parameters.Count - 1);

		return new SignatureHelpInformation(
			[new SignatureInformation(syntax, parameters: parameters)],
			activeParameter: SignatureActiveParameterSelection.At(activeParameterIndex));
	}
}
