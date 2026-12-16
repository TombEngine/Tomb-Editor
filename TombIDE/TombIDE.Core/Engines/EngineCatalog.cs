using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace TombIDE.Core.Engines;

/// <summary>
/// The catalog of a list of engine definitions. <see cref="BuiltIn"/> is the catalog of the built-in engines.
/// </summary>
public sealed class EngineCatalog : IEngineCatalog
{
	private readonly Dictionary<string, EngineDefinition> _byId;

	/// <summary>The catalog of <see cref="BuiltInEngines"/>.</summary>
	public static EngineCatalog BuiltIn { get; } = new(BuiltInEngines.All);

	/// <summary>
	/// Creates a catalog.
	/// </summary>
	/// <param name="engines">The engines. Their ids must be different.</param>
	public EngineCatalog(IReadOnlyList<EngineDefinition> engines)
	{
		Engines = engines;
		_byId = engines.ToDictionary(static engine => engine.Id, StringComparer.Ordinal);
	}

	/// <inheritdoc/>
	public IReadOnlyList<EngineDefinition> Engines { get; }

	/// <inheritdoc/>
	public bool TryGet(string? id, [NotNullWhen(true)] out EngineDefinition? definition)
	{
		if (id is null)
		{
			definition = null;
			return false;
		}

		return _byId.TryGetValue(id, out definition);
	}

	/// <inheritdoc/>
	public EngineDefinition Get(string id)
	{
		if (_byId.TryGetValue(id, out EngineDefinition? definition))
			return definition;

		throw new KeyNotFoundException("The catalog has no engine with the id '" + id + "'.");
	}

	/// <inheritdoc/>
	public IReadOnlyList<EngineDefinition> WithExecutable(string fileName)
		=> [.. Engines.Where(engine => engine.Executables.Names.Contains(fileName, StringComparer.OrdinalIgnoreCase))];
}
