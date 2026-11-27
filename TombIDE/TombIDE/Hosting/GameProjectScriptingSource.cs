#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Shared;
using TombIDE.Shared.NewStructure;

namespace TombIDE.Hosting;

/// <summary>
/// Gives the Scripting Studio the project of TombIDE: implements the host contract over <see cref="IDE"/> and <see cref="IGameProject"/>
/// (plan T25, T40). It is the one place of the host where the studio's contract table (section 2.7) meets the current project model.
/// </summary>
/// <param name="ide">The TombIDE instance, whose <see cref="IDE.Project"/> is the opened project.</param>
internal sealed class GameProjectScriptingSource(IDE ide) : IScriptingStudioProjectSource
{
	private IGameProject Project => ide.Project ?? throw new InvalidOperationException("The TombIDE project has not been initialized.");

	/// <inheritdoc/>
	public string ProjectRoot => Project.DirectoryPath;

	/// <inheritdoc/>
	public string DisplayName => Project.Name;

	/// <inheritdoc/>
	public string ScriptFolder => Project.GetScriptRootDirectory();

	/// <inheritdoc/>
	public string EngineFolder => Project.GetEngineRootDirectoryPath();

	/// <inheritdoc/>
	public string? EngineExecutable => NullIfEmpty(Project.GetEngineExecutableFilePath());

	/// <inheritdoc/>
	public string EngineId => LegacyEngines.GetEngineId(Project.GameVersion);

	/// <inheritdoc/>
	public string ScriptProfileId => LegacyEngines.GetScriptProfileId(Project.GameVersion);

	/// <inheritdoc/>
	public Version? EngineVersion => ReadEngineVersion();

	/// <inheritdoc/>
	public string? MainScriptFile => NullIfEmpty(Project.MainScriptFilePath);

	/// <inheritdoc/>
	public IReadOnlyList<string> GameLanguageNames => [.. Project.GameLanguageNames];

	/// <inheritdoc/>
	public string? DefaultLanguageFile => NullIfEmpty(Project.GetDefaultGameLanguageFilePath());

	/// <inheritdoc/>
	public string? PluginsFolder => Project.SupportsPlugins ? NullIfEmpty(Project.PluginsDirectoryPath) : null;

	/// <inheritdoc/>
	public IReadOnlyList<ScriptingLevelInfo> Levels
		=> [.. Project.GetAllValidLevelProjects().Select(static level => new ScriptingLevelInfo(level.Name, level.DirectoryPath))];

	// The project model reads the version from the engine files, and an engine that has none, or whose file cannot be read now, reports 0.0 or throws: the version is
	// then unknown, which only drops the rules that depend on it.
	private Version? ReadEngineVersion()
	{
		try
		{
			Version version = Project.GetCurrentEngineVersion();

			return version is null || (version.Major == 0 && version.Minor == 0) ? null : version;
		}
		catch (Exception exception) when (exception is System.IO.IOException or UnauthorizedAccessException or FormatException or InvalidOperationException)
		{
			return null;
		}
	}

	private static string? NullIfEmpty(string? value)
		=> string.IsNullOrWhiteSpace(value) ? null : value;
}
