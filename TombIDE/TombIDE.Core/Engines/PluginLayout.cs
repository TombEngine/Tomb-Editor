using System.Collections.Generic;

namespace TombIDE.Core.Engines;

/// <summary>
/// How the plugins of an engine are made of files. A plugin is a folder in the plugins folder of the project with one library in it (and optionally script, name, description and
/// image files); the library is copied into the engine folder to deploy the plugin, and the script files are copied to where the Scripting Studio reads the plugin mnemonics. All of
/// it is data: nothing that installs, deploys or removes a plugin needs to know which engine it is.
/// </summary>
public sealed record PluginLayout
{
	/// <summary>The pattern of the library of a plugin (<c>plugin_*.dll</c>). Its file name without the extension is the name that the scripts use for the plugin.</summary>
	public required string DllPattern { get; init; }

	/// <summary>The pattern of the script files of a plugin (<c>plugin_*.script</c>).</summary>
	public required string ScriptPattern { get; init; }

	/// <summary>The extension of the file, named after the library, that has the display name of the plugin (<c>.btn</c>).</summary>
	public required string NameFileExtension { get; init; }

	/// <summary>The start of the line of that file that holds the display name (<c>NAME#</c>).</summary>
	public required string NameLinePrefix { get; init; }

	/// <summary>The extension of the file, named after the library, that has the description of the plugin (<c>.txt</c>).</summary>
	public required string DescriptionFileExtension { get; init; }

	/// <summary>The extensions of the files that can be the logo of a plugin.</summary>
	public IReadOnlyList<string> LogoExtensions { get; init; } = [".jpg", ".png", ".bmp", ".gif"];

	/// <summary>
	/// The name of the file in the engine folder that older versions of the IDE kept a copy of the plugins in (a zip file with one folder for each plugin), or <see langword="null"/>.
	/// A project whose plugins folder is empty takes its plugins from it.
	/// </summary>
	public string? LegacyArchiveName { get; init; }

	/// <summary>The web address of the page where more plugins are found, which the Plugin Manager links to, or <see langword="null"/> when there is none.</summary>
	public string? DownloadAddress { get; init; }
}
