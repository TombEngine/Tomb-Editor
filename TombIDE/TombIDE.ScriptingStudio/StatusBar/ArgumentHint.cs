using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.Text;
using System;
using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.StatusBar;

/// <summary>
/// The signature that the argument hint box shows (plan T10): the text, where each argument stands in it, and which one the caret is in.
/// </summary>
/// <param name="Label">The signature text, such as <c>Level= Name, Data, Mode</c>.</param>
/// <param name="Parameters">The start and length of each argument in <paramref name="Label"/>.</param>
/// <param name="ActiveIndex">The argument the caret is in, or <see langword="null"/> on the command name or before the <c>=</c>; an index past the last argument means the caret is past the end (more values than arguments). IrisScript never gives one: its provider clamps to the last argument by design, because the last argument of a TRNG command is often an array that takes the values past the end.</param>
internal sealed record ArgumentHint(string Label, IReadOnlyList<(int Start, int Length)> Parameters, int? ActiveIndex)
{
	private const string Ellipsis = "...";

	/// <summary>
	/// Gets a value indicating whether the caret is past the last argument: more values than the signature has arguments.
	/// </summary>
	public bool IsPastEnd => ActiveIndex is { } index && index >= Parameters.Count;

	/// <summary>
	/// Gets a value indicating whether the last argument stands for a list that repeats (<c>Value...</c>), so a value past the end still belongs to it.
	/// </summary>
	public bool RepeatsLastArgument
	{
		get
		{
			if (Parameters.Count == 0)
				return false;

			(int start, int length) = Parameters[^1];

			if (length <= 0 || start < 0 || start + length > Label.Length)
				return false;

			ReadOnlySpan<char> text = Label.AsSpan(start, length);

			return text.EndsWith(Ellipsis, StringComparison.Ordinal) || text.StartsWith(Ellipsis, StringComparison.Ordinal);
		}
	}

	/// <summary>
	/// Works out the argument that is highlighted: the one of the caret, or the last one when the caret is past a list that repeats.
	/// </summary>
	/// <returns>The index of the argument, or <see langword="null"/> when none is highlighted (the caret is not in an argument, or is past the end of a signature that does not repeat).</returns>
	public int? GetHighlightedIndex()
	{
		if (ActiveIndex is not { } index || index < 0)
			return null;

		if (index < Parameters.Count)
			return index;

		return IsPastEnd && RepeatsLastArgument ? Parameters.Count - 1 : null;
	}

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

		for (int index = 0; index < signature.Parameters.Count; index++)
		{
			// The library gives the range of the parameter, or finds its text after the one before it; a range that does not fit the label, or none, shows no highlight.
			TextRange? range = signature.GetParameterLabelRange(index);

			parameters.Add(range is { Offset: >= 0 } located && located.EndOffset <= signature.Label.Length ? (located.Offset, located.Length) : (0, 0));
		}

		return new ArgumentHint(signature.Label, parameters, GetActiveIndex(information, signature, parameters.Count));
	}

	// The library turns an index past the arguments into the first argument (the LSP default), which would hide a caret past the end, so the selection is read as given.
	private static int? GetActiveIndex(SignatureHelpInformation information, SignatureInformation signature, int parameterCount)
	{
		if (signature.ActiveParameterSelection.IsNone)
			return information.ActiveParameterIndex;

		SignatureActiveParameterSelection selection = signature.ActiveParameterSelection.IsSpecified ? signature.ActiveParameterSelection : information.ActiveParameterSelection;

		return selection.Index is { } index && parameterCount > 0 && index >= parameterCount ? index : information.ActiveParameterIndex;
	}
}
