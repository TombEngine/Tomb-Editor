using System.Collections.Generic;
using System.IO;

namespace TombIDE.Core.PluginManager;

/// <summary>
/// A plugin of a project: a folder of the plugins folder with a plugin library in it.
/// </summary>
/// <param name="DllPath">The full path of the library in the plugin folder.</param>
/// <param name="FolderPath">The plugin folder.</param>
/// <param name="DisplayName">The name that the plugin gives itself (<c>NAME#</c> in its name file), or <see langword="null"/> when it has none.</param>
/// <param name="Description">The description of the plugin, or <see langword="null"/> when it has none.</param>
/// <param name="LogoPath">The image file that is the logo of the plugin, or <see langword="null"/> when it has none. The user interface loads it.</param>
/// <param name="IsDeployed">Whether the engine folder has this version of the library. A plugin that is not deployed shows Install in the list instead of Remove.</param>
/// <param name="DescriptionFormat">How the description is written: Markdown when it comes from a <c>.md</c> file, plain text when it comes from a <c>.txt</c> file.</param>
public sealed record PluginInfo(
	string DllPath,
	string FolderPath,
	string? DisplayName,
	string? Description,
	string? LogoPath,
	bool IsDeployed,
	PluginDescriptionFormat DescriptionFormat = PluginDescriptionFormat.PlainText)
{
	/// <summary>The file name of the library (<c>plugin_lanterns.dll</c>).</summary>
	public string DllFileName => Path.GetFileName(DllPath);

	/// <summary>The name that the scripts use for the plugin: the file name of the library without its extension.</summary>
	public string ScriptName => Path.GetFileNameWithoutExtension(DllPath);

	/// <summary>The name that the list shows: the display name, or the file name of the library for a plugin that has none.</summary>
	public string Name => DisplayName ?? DllFileName;
}

/// <summary>
/// How the description of a plugin is written. The file extension decides it, never the text: a <c>.md</c> file is Markdown and a <c>.txt</c> file is plain text.
/// </summary>
public enum PluginDescriptionFormat
{
	/// <summary>Plain text: shown as it is, with its own spaces and line breaks.</summary>
	PlainText,

	/// <summary>Markdown: shown rendered.</summary>
	Markdown
}

/// <summary>
/// Where a plugin is installed from.
/// </summary>
/// <param name="Path">The zip file or the folder.</param>
/// <param name="Kind">Whether <paramref name="Path"/> is a zip file or a folder.</param>
public sealed record PluginSource(string Path, PluginSourceKind Kind)
{
	/// <summary>
	/// The file name of the library that the user agreed to, or <see langword="null"/> when nobody was asked. The source can change after it was looked at, and an install refuses another library.
	/// </summary>
	public string? ExpectedLibrary { get; init; }

	/// <summary>
	/// Works out the source of something that was dropped on the plugin list: a folder, or a zip file.
	/// </summary>
	/// <param name="path">The path that was dropped.</param>
	/// <returns>The source, or <see langword="null"/> for anything else (a file that is not a zip file, or a path that is not there).</returns>
	public static PluginSource? FromDroppedPath(string path)
	{
		if (Directory.Exists(path))
			return new(path, PluginSourceKind.Folder);

		return File.Exists(path) && System.IO.Path.GetExtension(path).Equals(".zip", System.StringComparison.OrdinalIgnoreCase) ? new(path, PluginSourceKind.Archive) : null;
	}
}

/// <summary>
/// The kind of source that a plugin is installed from.
/// </summary>
public enum PluginSourceKind
{
	/// <summary>A zip file with the plugin in it (the library may be in a folder of the archive).</summary>
	Archive,

	/// <summary>A folder with the plugin in it.</summary>
	Folder
}

/// <summary>
/// The request to the Scripting Studio to add the references of a new plugin to the scripts: a <c>Plugin=</c> entry in the script and a string in the language file. The host maps it to
/// the studio's requests.
/// </summary>
/// <param name="PluginName">The name that the scripts use for the plugin (<see cref="PluginInfo.ScriptName"/>).</param>
public sealed record PluginScriptRequest(string PluginName);

/// <summary>
/// What deploying the plugins did.
/// </summary>
/// <param name="DeployedLibraries">The file names of the libraries that were copied into the engine folder.</param>
/// <param name="SyncedScripts">The file names of the script files that are in the folder of the plugin mnemonics now.</param>
public sealed record PluginDeployResult(IReadOnlyList<string> DeployedLibraries, IReadOnlyList<string> SyncedScripts);

/// <summary>
/// What installing a plugin did.
/// </summary>
/// <param name="Plugin">The installed plugin.</param>
/// <param name="Script">The request to add the plugin to the scripts.</param>
/// <param name="DeployWarning">Why the plugin was installed and not deployed (the library in the engine folder is in use, or the folder cannot be written), or <see langword="null"/> when it was deployed. The plugin is in the list either way, and Deploy puts it right.</param>
public sealed record PluginInstallResult(PluginInfo Plugin, PluginScriptRequest Script, string? DeployWarning);

/// <summary>
/// What taking the plugins from an older install of the IDE did.
/// </summary>
/// <param name="FromArchive">The names of the plugins that were taken from the old archive of the engine folder.</param>
/// <param name="FromIde">The names of the plugins that were taken from the plugins that ship with the IDE. A plugin in both places is listed here only: the copy of the IDE wins.</param>
public sealed record PluginMigrationResult(IReadOnlyList<string> FromArchive, IReadOnlyList<string> FromIde)
{
	/// <summary>Whether any plugin was taken.</summary>
	public bool HasPlugins => FromArchive.Count > 0 || FromIde.Count > 0;
}

/// <summary>
/// The steps of installing a plugin, for the progress in the row of the plugin.
/// </summary>
public enum PluginStep
{
	/// <summary>The source is read, and the library in it is found.</summary>
	Reading,

	/// <summary>The files are extracted or copied.</summary>
	Copying,

	/// <summary>The library is copied into the engine folder, and the script files to the folder of the plugin mnemonics.</summary>
	Deploying
}

/// <summary>
/// How far an install is.
/// </summary>
/// <param name="Step">The step.</param>
/// <param name="Fraction">How far the whole install is, from 0 to 1.</param>
/// <param name="CanCancel">Whether canceling still stops the install: it does not once the files are being copied into the project (a half-written plugin folder is worse than a finished install).</param>
public sealed record PluginProgress(PluginStep Step, double Fraction, bool CanCancel = true);

/// <summary>
/// What removing a plugin did.
/// </summary>
/// <param name="RemovedName">The name of the plugin that was removed.</param>
/// <param name="Deploy">What deploying the plugins that are left did (the script files of the removed plugin leave the folder of the plugin mnemonics), or <see langword="null"/> when it failed.</param>
/// <param name="DeployWarning">Why the deploy failed, or <see langword="null"/>. The plugin is removed either way.</param>
public sealed record PluginRemoveResult(string RemovedName, PluginDeployResult? Deploy, string? DeployWarning);
