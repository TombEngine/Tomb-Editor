using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace TombIDE.Core.Engines;

/// <summary>
/// Decides which engine a folder that is imported has, from what the detection found and what the user chose.
/// </summary>
public static class EngineChoice
{
	/// <summary>
	/// Decides the engine.
	/// </summary>
	/// <param name="catalog">The engines.</param>
	/// <param name="detection">What the detection found.</param>
	/// <param name="requested">The id of the engine that the user chose, or <see langword="null"/> when the user was not asked.</param>
	/// <param name="engine">The engine, when there is one.</param>
	/// <returns>
	/// <see cref="EngineChoiceProblem.None"/> when the engine is decided: the engine that was detected (the user cannot change it), or the one of the candidates that the user chose.
	/// </returns>
	public static EngineChoiceProblem Resolve(IEngineCatalog catalog, EngineDetection detection, string? requested, [NotNullWhen(true)] out EngineDefinition? engine)
	{
		engine = null;

		if (detection.Engine is { } detected)
		{
			if (requested is not null && requested != detected)
				return EngineChoiceProblem.NotPossible;

			engine = catalog.Get(detected);

			return EngineChoiceProblem.None;
		}

		if (requested is null)
			return EngineChoiceProblem.NotChosen;

		if (!detection.Candidates.Contains(requested))
			return EngineChoiceProblem.NotPossible;

		engine = catalog.Get(requested);

		return EngineChoiceProblem.None;
	}
}

/// <summary>
/// Why no engine could be decided.
/// </summary>
public enum EngineChoiceProblem
{
	/// <summary>The engine is decided.</summary>
	None,

	/// <summary>The files do not tell the engine, and none was chosen.</summary>
	NotChosen,

	/// <summary>The engine that was chosen is not one that the files leave.</summary>
	NotPossible
}
