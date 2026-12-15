using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Engines.Profiles;

/// <summary>
/// The outcome of reading an engine profile file: the profile, or the issues that prevent one.
/// </summary>
/// <remarks>
/// A file with any issue yields no profile, so a caller never works with a profile that is only partly valid.
/// </remarks>
public sealed record ScriptEngineProfileReadResult
{
	private ScriptEngineProfileReadResult(ScriptEngineProfile? profile, IReadOnlyList<ScriptEngineProfileIssue> issues)
	{
		Profile = profile;
		Issues = issues;
	}

	/// <summary>
	/// Gets the profile, or <see langword="null"/> when the file has issues.
	/// </summary>
	public ScriptEngineProfile? Profile { get; }

	/// <summary>
	/// Gets the issues of the file; empty when the profile was read.
	/// </summary>
	public IReadOnlyList<ScriptEngineProfileIssue> Issues { get; }

	/// <summary>
	/// Gets a value that tells whether the profile was read without issues.
	/// </summary>
	[MemberNotNullWhen(true, nameof(Profile))]
	public bool Succeeded => Profile is not null;

	/// <summary>
	/// Creates the result of a valid profile.
	/// </summary>
	/// <param name="profile">The profile.</param>
	/// <returns>The result.</returns>
	public static ScriptEngineProfileReadResult Success(ScriptEngineProfile profile)
		=> new(profile, []);

	/// <summary>
	/// Creates the result of a file with issues.
	/// </summary>
	/// <param name="issues">The issues; there is at least one.</param>
	/// <returns>The result.</returns>
	public static ScriptEngineProfileReadResult Failure(IReadOnlyList<ScriptEngineProfileIssue> issues)
		=> new(null, issues);
}
