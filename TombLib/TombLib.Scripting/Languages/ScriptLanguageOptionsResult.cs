using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace TombLib.Scripting.Languages;

/// <summary>
/// The outcome of parsing the options of a language binding: the typed options object, or the issues that stopped it.
/// </summary>
/// <remarks>
/// A result is either a success with an options object and no issues, or a failure with at least one issue and no
/// options object; <see cref="Succeeded"/> tells which, and the compiler knows that <see cref="Options"/> is set after it.
/// </remarks>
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
	[MemberNotNullWhen(true, nameof(Options))]
	public bool Succeeded => Options is not null;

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
	/// <exception cref="ArgumentException"><paramref name="issues"/> is empty, which would read as a success.</exception>
	public static ScriptLanguageOptionsResult Failure(IReadOnlyList<ScriptLanguageOptionsIssue> issues)
	{
		if (issues.Count == 0)
			throw new ArgumentException("A failure needs at least one issue.", nameof(issues));

		return new(null, issues);
	}
}
