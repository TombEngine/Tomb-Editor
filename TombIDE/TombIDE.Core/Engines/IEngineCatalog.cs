using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace TombIDE.Core.Engines;

/// <summary>
/// The engines that the IDE knows. Everything that depends on the engine of a project asks the catalog for its <see cref="EngineDefinition"/>.
/// </summary>
public interface IEngineCatalog
{
	/// <summary>All engines, in the order of <see cref="EngineIds.All"/>.</summary>
	IReadOnlyList<EngineDefinition> Engines { get; }

	/// <summary>
	/// Finds an engine by its id.
	/// </summary>
	/// <param name="id">The id of the engine.</param>
	/// <param name="definition">The engine, when it is known.</param>
	/// <returns><see langword="true"/> when the catalog has the engine.</returns>
	bool TryGet(string? id, [NotNullWhen(true)] out EngineDefinition? definition);

	/// <summary>
	/// Gets an engine by its id.
	/// </summary>
	/// <param name="id">The id of the engine.</param>
	/// <returns>The engine.</returns>
	/// <exception cref="KeyNotFoundException">The catalog has no engine with that id.</exception>
	EngineDefinition Get(string id);

	/// <summary>
	/// Finds the engines that have an executable of a name.
	/// </summary>
	/// <param name="fileName">The file name of the executable, compared without regard to case.</param>
	/// <returns>The engines, in catalog order; an empty list when no engine has an executable of that name.</returns>
	IReadOnlyList<EngineDefinition> WithExecutable(string fileName);
}
