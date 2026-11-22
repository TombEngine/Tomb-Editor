using System;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.ClassicScript;

/// <summary>
/// Provides the paths to the ClassicScript resource files below the <c>Resources\ClassicScript</c> folder.
/// </summary>
public static class ClassicScriptResourcePaths
{
	private const string ResourceFolderName = "ClassicScript";

	private static readonly ScriptResourceLocator s_defaultLocator = new(AppContext.BaseDirectory);

	/// <summary>
	/// Gets the resource path for the given relative segments, using the locator of the application folder.
	/// </summary>
	/// <param name="relativeSegments">The relative path segments.</param>
	/// <returns>The full resource path.</returns>
	public static string GetResourcePath(params string[] relativeSegments)
		=> GetResourcePath(s_defaultLocator, relativeSegments);

	/// <summary>
	/// Gets the resource path for the given relative segments.
	/// </summary>
	/// <param name="locator">The locator of the content folders.</param>
	/// <param name="relativeSegments">The relative path segments.</param>
	/// <returns>The full resource path.</returns>
	public static string GetResourcePath(IScriptResourceLocator locator, params string[] relativeSegments)
	{
		string[] segments = new string[relativeSegments.Length + 1];

		segments[0] = ResourceFolderName;
		Array.Copy(relativeSegments, 0, segments, 1, relativeSegments.Length);

		return locator.GetPath(ScriptResourceArea.Resources, segments);
	}

	/// <summary>
	/// Gets the path of the command catalog resource.
	/// </summary>
	/// <returns>The path of the commands resource.</returns>
	public static string GetCommandsPath()
		=> GetResourcePath("Commands.json");

	/// <summary>
	/// Gets the path of the mnemonic constants resource.
	/// </summary>
	/// <returns>The path of the mnemonic constants resource.</returns>
	public static string GetMnemonicConstantsPath()
		=> GetResourcePath("MnemonicConstants.json");
}
