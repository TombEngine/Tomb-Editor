using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.Text;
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
		// parameters. Each one carries its own range in the label: a search by text would find
		// the text of the first argument in the name of the command first (Slot in AnimationSlot).
		List<ParameterInformation> parameters = GetParameters(syntax);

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

	/// <summary>
	/// Splits a syntax into its arguments, each with its range in the syntax text.
	/// </summary>
	/// <param name="syntax">The syntax, such as <c>Level= Name, Data, Mode</c>.</param>
	/// <returns>The arguments in order; the first one starts after the <c>=</c> of the command, and the last one ends before a <c>;</c> comment.</returns>
	private static List<ParameterInformation> GetParameters(string syntax)
	{
		var parameters = new List<ParameterInformation>();
		int equalsIndex = syntax.IndexOf('=');
		int firstComma = syntax.IndexOf(',');

		// The sign belongs to the command only when it stands before the first comma.
		if (firstComma >= 0 && equalsIndex > firstComma)
			equalsIndex = -1;

		// A comment after the arguments (Cut= .TR4 ; Default value) is shown, but it is no argument and never highlighted.
		int end = equalsIndex >= 0 && syntax.IndexOf(';', equalsIndex) is var commentStart and >= 0 ? commentStart : syntax.Length;
		int segmentStart = 0;

		while (segmentStart <= end)
		{
			int comma = syntax.IndexOf(',', segmentStart, end - segmentStart);
			int segmentEnd = comma < 0 ? end : comma;
			int start = segmentStart;

			// The command and its sign stand before the first argument.
			if (parameters.Count == 0 && equalsIndex >= 0 && equalsIndex < segmentEnd)
				start = equalsIndex + 1;

			string argument = syntax[start..segmentEnd];
			string trimmed = argument.Trim();
			int offset = start + (argument.Length - argument.TrimStart().Length);

			parameters.Add(trimmed.Length == 0 ? new ParameterInformation(trimmed) : new ParameterInformation(trimmed, labelRange: new TextRange(offset, trimmed.Length)));

			if (comma < 0)
				break;

			segmentStart = comma + 1;
		}

		return parameters;
	}
}
