using System;
using TombIDE.Core.Projects;

namespace TombIDE.Core.EngineUpdate;

/// <summary>
/// Reads the version of the engine that a project has installed. The update service asks it, so that the tests decide the version without a real executable.
/// </summary>
public interface IInstalledVersionSource
{
	/// <summary>
	/// Reads the installed version.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The version; <see cref="Engines.InstalledVersionReader.Unknown"/> when it cannot be read.</returns>
	Version ReadInstalled(Project project);
}

/// <summary>
/// Reads the installed version from the files of the engine, the way the engine says (<see cref="Project.ReadInstalledVersion"/>).
/// </summary>
public sealed class InstalledVersionSource : IInstalledVersionSource
{
	/// <inheritdoc/>
	public Version ReadInstalled(Project project)
		=> project.ReadInstalledVersion();
}
