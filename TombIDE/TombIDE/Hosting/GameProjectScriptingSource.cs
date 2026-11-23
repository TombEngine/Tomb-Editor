#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Shared;
using TombIDE.Shared.NewStructure;
using TombLib.LevelData;

namespace TombIDE.Hosting;

/// <summary>
/// Gives the Scripting Studio the project of TombIDE: implements the host contract over <see cref="IDE"/> and <see cref="IGameProject"/>
/// (plan T25, T40). It is the one place of the host where the studio's contract table (section 2.7) meets the current project model.
/// </summary>
/// <param name="ide">The TombIDE instance, whose <see cref="IDE.Project"/> is the opened project.</param>
internal sealed class GameProjectScriptingSource(IDE ide) : IScriptingStudioProjectSource
{
	/// <summary>
	/// Gets the TombIDE instance. The adapter of the old studio needs it (the old shell takes an <see cref="IDE"/>); the new studio never sees it.
	/// </summary>
	public IDE Ide { get; } = ide ?? throw new ArgumentNullException(nameof(ide));

	private IGameProject Project => Ide.Project ?? throw new InvalidOperationException("The TombIDE project has not been initialized.");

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
	public TRVersion.Game GameVersion => Project.GameVersion;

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

	private static string? NullIfEmpty(string? value)
		=> string.IsNullOrWhiteSpace(value) ? null : value;
}
