using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using System;
using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The signature that the argument hint box shows (plan T10): the text, where each argument stands in it, and which one the caret is in.
/// </summary>
/// <param name="Label">The signature text, such as <c>Level= Name, Data, Mode</c>.</param>
/// <param name="Parameters">The start and length of each argument in <paramref name="Label"/>.</param>
/// <param name="ActiveIndex">The argument the caret is in, or <see langword="null"/> on the command name, before the <c>=</c> or past the last argument.</param>
internal sealed record ArgumentHint(string Label, IReadOnlyList<(int Start, int Length)> Parameters, int? ActiveIndex)
{
	/// <summary>
	/// Makes the hint from what the language answered for the caret.
	/// </summary>
	/// <param name="information">The signature help, or <see langword="null"/> when the caret is not in a call.</param>
	/// <returns>The hint, or <see langword="null"/> when there is nothing to show.</returns>
	public static ArgumentHint? From(SignatureHelpInformation? information)
	{
		if (information is null || information.Signatures.Count == 0)
			return null;

		SignatureInformation signature = information.ActiveSignature;
		var parameters = new List<(int Start, int Length)>(signature.Parameters.Count);
		int searchFrom = 0;

		foreach (ParameterInformation parameter in signature.Parameters)
		{
			if (parameter.LabelRange is { } range && range.Offset >= 0 && range.Offset + range.Length <= signature.Label.Length)
			{
				parameters.Add((range.Offset, range.Length));
				searchFrom = range.Offset + range.Length;

				continue;
			}

			// A parameter without a range is found by its text, after the one before it.
			int found = parameter.Label.Length == 0 ? -1 : signature.Label.IndexOf(parameter.Label, searchFrom, StringComparison.Ordinal);

			parameters.Add(found < 0 ? (0, 0) : (found, parameter.Label.Length));
			searchFrom = found < 0 ? searchFrom : found + parameter.Label.Length;
		}

		return new ArgumentHint(signature.Label, parameters, information.ActiveParameterIndex);
	}
}
