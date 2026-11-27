using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.Wpf.Studio;

/// <summary>
/// Gives the Scripting Studio the project of a session (plan step 8.1): the hosting contract over a <see cref="ProjectSession"/> and the engine data of its <see cref="Project"/>. It is
/// the new IDE's one place where the contract table of the studio meets the project model, and it names no engine: the profile of the script layout and the folders come from the data of the
/// engine record.
/// </summary>
/// <remarks>
/// Every member reads the project of the session as it is when it is asked, so a level that was created, imported or renamed is in <see cref="Levels"/> at once. The studio builds its
/// workspace from the folders when it starts, so a change of a folder of the project is seen by the studio the next time it starts.
/// </remarks>
/// <param name="session">The session whose project the studio works on.</param>
public sealed class ProjectSessionScriptingSource(ProjectSession session) : IScriptingStudioProjectSource
{
	private Project Project => session.Project;

	/// <inheritdoc/>
	public string ProjectRoot => Project.Root;

	/// <inheritdoc/>
	public string DisplayName => Project.Name;

	/// <inheritdoc/>
	public string ScriptFolder => Project.ScriptDirectory;

	/// <inheritdoc/>
	public string EngineFolder => Project.EngineRoot;

	/// <inheritdoc/>
	public string? EngineExecutable => Project.FindEngineExecutable();

	/// <inheritdoc/>
	public string EngineId => Project.Engine.Id;

	/// <inheritdoc/>
	public string ScriptProfileId => Project.Engine.ScriptProfile;

	/// <inheritdoc/>
	public Version? EngineVersion => ReadEngineVersion();

	/// <inheritdoc/>
	public string? MainScriptFile => Project.FindMainScript();

	/// <inheritdoc/>
	public IReadOnlyList<string> GameLanguageNames => [.. Project.Document.Languages];

	/// <inheritdoc/>
	public string? DefaultLanguageFile => Project.FindDefaultLanguageFile();

	/// <inheritdoc/>
	public string? PluginsFolder => Project.PluginsDirectory;

	/// <inheritdoc/>
	public IReadOnlyList<ScriptingLevelInfo> Levels
		=> [.. Project.ListLevels().Where(static level => Directory.Exists(level.Directory)).Select(static level => new ScriptingLevelInfo(level.Name, level.Directory))];

	// An engine that has no version file, or whose file cannot be read now, has an unknown version, which only drops the rules of the studio that depend on it.
	private Version? ReadEngineVersion()
	{
		try
		{
			Version version = Project.ReadInstalledVersion();

			return version.Major == 0 && version.Minor == 0 ? null : version;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException)
		{
			return null;
		}
	}
}
