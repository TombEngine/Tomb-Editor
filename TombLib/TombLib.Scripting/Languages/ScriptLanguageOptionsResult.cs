using System.Collections.Generic;

namespace TombLib.Scripting.Languages;

/// <summary>
/// The outcome of parsing the options of a language binding: the typed options object, or the issues that stopped it.
/// </summary>
public sealed record ScriptLanguageOptionsResult
{
	private ScriptLanguageOptionsResult(object? options, IReadOnlyList<ScriptLanguageOptionsIssue> issues)
	{
		Options = options;
		Issues = issues;
	}

	/// <summary>
	/// Gets the typed options object, or <see langword="null"/> when the parse failed.
	/// </summary>
	public object? Options { get; }

	/// <summary>
	/// Gets the issues found in the options; empty when the parse succeeded.
	/// </summary>
	public IReadOnlyList<ScriptLanguageOptionsIssue> Issues { get; }

	/// <summary>
	/// Gets a value indicating whether the options are valid and <see cref="Options"/> is set.
	/// </summary>
	public bool Succeeded => Issues.Count == 0;

	/// <summary>
	/// Creates the result of a successful parse.
	/// </summary>
	/// <param name="options">The typed options object; the defaults of the language when the binding supplies none.</param>
	/// <returns>A successful result.</returns>
	public static ScriptLanguageOptionsResult Success(object options)
		=> new(options, []);

	/// <summary>
	/// Creates the result of a failed parse.
	/// </summary>
	/// <param name="issues">The issues found; there must be at least one.</param>
	/// <returns>A failed result.</returns>
	public static ScriptLanguageOptionsResult Failure(IReadOnlyList<ScriptLanguageOptionsIssue> issues)
		=> new(null, issues);
}
