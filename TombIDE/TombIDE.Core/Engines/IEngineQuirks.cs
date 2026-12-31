using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Engines;

/// <summary>
/// The behaviors of an engine that are code and cannot be described by an <see cref="EngineDefinition"/>. A service asks the <see cref="IEngineQuirkProvider"/> for
/// the quirks of the engine of its project and calls them without knowing which engine it is.
/// </summary>
public interface IEngineQuirks
{
	/// <summary>
	/// Finds out whether the <c>Assets</c> folder of the IDE, which a new project of the engine starts with, is missing.
	/// </summary>
	/// <param name="resources">The files of the IDE.</param>
	/// <returns>The folder that is not there, or <see langword="null"/> when the engine needs no assets or they are there.</returns>
	string? FindMissingAssets(IdeResources resources)
		=> null;

	/// <summary>
	/// Finishes the files of a new project after the archives are extracted and before the project file is written.
	/// </summary>
	/// <param name="context">The new project.</param>
	/// <param name="cancellationToken">A token that cancels the work.</param>
	/// <returns>A task that ends when the project is finished.</returns>
	Task AfterInstallAsync(InstallContext context, CancellationToken cancellationToken = default);

	/// <summary>
	/// Completes the files of a project that is opened, with what a project of an earlier release lacks. Nothing that exists is replaced.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="resources">The files of the IDE.</param>
	/// <param name="cancellationToken">A token that stops the work before it starts.</param>
	/// <returns>The files that were written; an empty list when nothing was missing.</returns>
	Task<IReadOnlyList<string>> CompleteOpenedProjectAsync(Project project, IdeResources resources, CancellationToken cancellationToken = default);

	/// <summary>
	/// Finishes a project whose engine was updated, after the files of the update are in place. A failure here does not undo the update: the update service reports it as a warning.
	/// </summary>
	/// <param name="context">The updated project.</param>
	/// <param name="cancellationToken">A token that stops the work before it starts.</param>
	/// <returns>The warnings for the user (something that was left as it was); an empty list when there are none.</returns>
	Task<IReadOnlyList<string>> AfterUpdateAsync(UpdateContext context, CancellationToken cancellationToken = default);
}

/// <summary>
/// A new project, as far as the quirks of its engine need to know it.
/// </summary>
/// <param name="Engine">The engine of the project.</param>
/// <param name="ProjectRoot">The project folder.</param>
/// <param name="EngineRoot">The folder of the engine files.</param>
/// <param name="ScriptDirectory">The script folder of the project.</param>
/// <param name="Resources">The files of the IDE.</param>
public sealed record InstallContext(EngineDefinition Engine, string ProjectRoot, string EngineRoot, string ScriptDirectory, IdeResources Resources);

/// <summary>
/// A project whose engine was updated, as far as the quirks of its engine need to know it.
/// </summary>
/// <param name="Project">The project.</param>
/// <param name="NewVersion">The version of the engine that the update installed.</param>
/// <param name="Resources">The files of the IDE.</param>
public sealed record UpdateContext(Project Project, Version NewVersion, IdeResources Resources);

/// <summary>
/// Gives the quirks of an engine.
/// </summary>
public interface IEngineQuirkProvider
{
	/// <summary>
	/// Gets the quirks of an engine.
	/// </summary>
	/// <param name="engine">The engine.</param>
	/// <returns>The quirks of the engine, or quirks that do nothing for an engine that has none.</returns>
	IEngineQuirks For(EngineDefinition engine);
}
