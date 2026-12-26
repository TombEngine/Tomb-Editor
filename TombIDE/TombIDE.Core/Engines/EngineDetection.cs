using System.Collections.Generic;

namespace TombIDE.Core.Engines;

/// <summary>
/// What the detection found: the engine, several engines that the files cannot tell apart, or nothing.
/// </summary>
/// <param name="Outcome">How the detection ended.</param>
/// <param name="Engine">The id of the engine for <see cref="DetectionOutcome.Detected"/>; otherwise <see langword="null"/>.</param>
/// <param name="Candidates">
/// The ids of the engines that remain for <see cref="DetectionOutcome.Ambiguous"/>, which the user is asked to choose from; otherwise an empty list.
/// </param>
/// <param name="ExecutablePath">The engine executable that was found, or <see langword="null"/> when there is none.</param>
public sealed record EngineDetection(DetectionOutcome Outcome, string? Engine, IReadOnlyList<string> Candidates, string? ExecutablePath)
{
	/// <summary>The detection found no engine executable, or an executable that no engine has.</summary>
	public static EngineDetection NotFound(string? executablePath = null)
		=> new(DetectionOutcome.NotFound, null, [], executablePath);
}

/// <summary>
/// How an engine detection ended.
/// </summary>
public enum DetectionOutcome
{
	/// <summary>One engine matches.</summary>
	Detected,

	/// <summary>Several engines match and the files do not decide between them. Two games of the TRX engine share an executable and level format.</summary>
	Ambiguous,

	/// <summary>No engine executable was found.</summary>
	NotFound
}
