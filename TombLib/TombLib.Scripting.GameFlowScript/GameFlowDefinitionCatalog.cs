using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.GameFlowScript;

/// <summary>
/// Provides the GameFlow definitions loaded from the bundled definitions resource.
/// </summary>
public static class GameFlowDefinitionCatalog
{
	// The catalog is a process-wide static, so it has no logger of its own; a failure to load degrades to the empty catalog.
	private static readonly ILogger s_logger = NullLogger.Instance;

	private static readonly Lazy<GameFlowDefinitionSet> s_definitions = new(LoadDefinitions);

	private static readonly ScriptResourceLocator s_locator = new(AppContext.BaseDirectory);

	/// <summary>
	/// Gets the special property names.
	/// </summary>
	public static IReadOnlyList<string> SpecialProperties => s_definitions.Value.SpecialProperties;

	/// <summary>
	/// Gets the section names.
	/// </summary>
	public static IReadOnlyList<string> Sections => s_definitions.Value.Sections;

	/// <summary>
	/// Gets the constant names.
	/// </summary>
	public static IReadOnlyList<string> Constants => s_definitions.Value.Constants;

	/// <summary>
	/// Gets the property names.
	/// </summary>
	public static IReadOnlyList<string> Properties => s_definitions.Value.Properties;

	private static GameFlowDefinitionSet LoadDefinitions()
	{
		string filePath = s_locator.GetPath(ScriptResourceArea.Resources, "GameFlow", "GameFlowDefinitions.json");

		if (!File.Exists(filePath))
		{
			s_logger.LogWarning("GameFlow definitions resource '{Path}' was not found; using an empty catalog.", filePath);
			return GameFlowDefinitionSet.Empty;
		}

		try
		{
			string json = File.ReadAllText(filePath);
			return JsonSerializer.Deserialize<GameFlowDefinitionSet>(json) ?? GameFlowDefinitionSet.Empty;
		}
		catch (Exception exception)
		{
			s_logger.LogWarning(exception, "Failed to load GameFlow definitions from '{Path}'; using an empty catalog.", filePath);
			return GameFlowDefinitionSet.Empty;
		}
	}
}
