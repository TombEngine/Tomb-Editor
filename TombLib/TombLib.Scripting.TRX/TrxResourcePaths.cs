using System;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.TRX;

/// <summary>
/// Provides resource paths used by the TRX scripting project, below the <c>Resources\TRX</c> folder.
/// </summary>
public static class TRXResourcePaths
{
	private const string ResourceFolderName = "TRX";

	private static readonly ScriptResourceLocator s_defaultLocator = new(AppContext.BaseDirectory);

	/// <summary>
	/// Gets the resource path for the given relative segments under the TRX resource root, using the locator of the application folder.
	/// </summary>
	/// <param name="relativeSegments">The relative path segments.</param>
	/// <returns>The combined resource path.</returns>
	public static string GetResourcePath(params string[] relativeSegments)
		=> GetResourcePath(s_defaultLocator, relativeSegments);

	/// <summary>
	/// Gets the resource path for the given relative segments under the TRX resource root.
	/// </summary>
	/// <param name="locator">The locator of the content folders.</param>
	/// <param name="relativeSegments">The relative path segments.</param>
	/// <returns>The combined resource path.</returns>
	public static string GetResourcePath(IScriptResourceLocator locator, params string[] relativeSegments)
	{
		string[] segments = new string[relativeSegments.Length + 1];

		segments[0] = ResourceFolderName;
		Array.Copy(relativeSegments, 0, segments, 1, relativeSegments.Length);

		return locator.GetPath(ScriptResourceArea.Resources, segments);
	}

	/// <summary>
	/// Gets the path of the GameFlow schema resource.
	/// </summary>
	/// <returns>The path of the GameFlow schema file.</returns>
	public static string GetGameFlowSchemaPath()
		=> GetResourcePath("gameflow.schema.json");

	/// <summary>
	/// Gets the path of the GameFlow schema resource.
	/// </summary>
	/// <param name="locator">The locator of the content folders.</param>
	/// <returns>The path of the GameFlow schema file.</returns>
	public static string GetGameFlowSchemaPath(IScriptResourceLocator locator)
		=> GetResourcePath(locator, "gameflow.schema.json");
}
