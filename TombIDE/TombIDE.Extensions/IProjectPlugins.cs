using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// The TRNG plugins of the open projects: what the Plugin Manager of TombIDE lists, installs and removes. An extension can write the credits of a level set from it, bring a plugin to its newest version, or give
/// a new project the plugins that a team works with. It can be used on any thread.
/// Only TombIDE implements it, and a later version can add members.
/// </summary>
/// <remarks>These plugins are parts of the game, made for its engine. They have nothing to do with the extensions of TombIDE.</remarks>
public interface IProjectPlugins
{
	/// <summary>
	/// Raised when TombIDE has installed, removed or deployed plugins of a project, or has read its list again, on the UI thread in a turn after the change (<see cref="IProgram"/> says how handlers work).
	/// The list can be the same as before. What another program does to the folder is not told.
	/// </summary>
	event Func<ProjectPluginsNotice, Task> Changed;

	/// <summary>
	/// Reads the plugins of a project from its folder.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="cancellationToken">Cancels the reading.</param>
	/// <returns>The plugins, or <see langword="null"/> when the project is not open or its folder cannot be read.</returns>
	Task<ProjectPlugins?> ReadAsync(ProjectId project, CancellationToken cancellationToken = default);

	/// <summary>
	/// Tells whether a project could get the plugin of a zip file or a folder: whether its engine takes plugins, and whether there is one plugin in it. It asks the user nothing and changes nothing.
	/// </summary>
	/// <remarks>TombIDE has no list of plugins to choose from. An extension that knows some, such as those in a folder that a team shares, asks for each.</remarks>
	/// <param name="project">The project.</param>
	/// <param name="source">The full path of the zip file or the folder.</param>
	/// <param name="cancellationToken">Cancels the reading.</param>
	/// <returns>The outcome, with the plugin that an install would replace. It does not tell what keeps an install from being made at the moment, such as a game that runs.</returns>
	[Experimental(ExperimentalTypes.Projects)]
	Task<PluginOutcome> CheckInstallAsync(ProjectId project, string source, CancellationToken cancellationToken = default);

	/// <summary>
	/// Installs a plugin from a zip file or a folder, as the Plugin Manager does: the files go into the project, over those of an older version, the library goes to the engine, and the scripts get the entry of the
	/// plugin when they have an <c>[Options]</c> section for it. TombIDE asks the user first, and the question names the extension.
	/// </summary>
	/// <param name="project">The project. It comes to the front with the question.</param>
	/// <param name="source">The full path of the zip file or the folder.</param>
	/// <param name="cancellationToken">Cancels the work until the files go into the project.</param>
	/// <returns>
	/// The outcome, with the plugin as it is now. It is refused when the engine takes no plugins, when there is not one plugin in the source, while the game of the project runs,
	/// when the user did not want it, and when the source has another plugin by then than the question named.
	/// </returns>
	[Experimental(ExperimentalTypes.Projects)]
	Task<PluginOutcome> InstallAsync(ProjectId project, string source, CancellationToken cancellationToken = default);

	/// <summary>
	/// Removes a plugin from a project, as the Plugin Manager does: its folder and its library in the engine folder go to the recycle bin, and its entries in the scripts stay. TombIDE asks the user first, and the
	/// question names the extension.
	/// </summary>
	/// <param name="project">The project. It comes to the front with the question.</param>
	/// <param name="folder">The full path of the folder of the plugin (<see cref="ProjectPlugin.Folder"/>).</param>
	/// <param name="cancellationToken">Cancels the work before it is done.</param>
	/// <returns>The outcome, with the plugin as it was. It is refused when a file of the plugin is in use, while the game of the project runs, and when the user did not want it.</returns>
	[Experimental(ExperimentalTypes.Projects)]
	Task<PluginOutcome> RemoveAsync(ProjectId project, string folder, CancellationToken cancellationToken = default);
}

/// <summary>
/// What became of a change of the plugins of a project.
/// </summary>
/// <param name="Kind">How it ended.</param>
[Experimental(ExperimentalTypes.Projects)]
public sealed record PluginOutcome(OutcomeKind Kind) : Outcome(Kind)
{
	/// <summary>Gets the name that the scripts have for the plugin, also of one that is not installed, or <see langword="null"/> when no plugin was found.</summary>
	public string? ScriptName { get; init; }

	/// <summary>
	/// Gets the plugin of the project that it is about: the installed one, the removed one as it was, or the one that an install would have replaced. It is <see langword="null"/> when the project does not have it.
	/// </summary>
	public ProjectPlugin? Plugin { get; init; }

	/// <summary>Gets what the user should know although the change was made, in the language of the user, such as that the library could not go to the engine.</summary>
	public IReadOnlyList<string> Warnings { get; init; } = [];
}

/// <summary>
/// The TRNG plugins of a project.
/// </summary>
/// <param name="Items">The plugins in the order of their names; none for a project whose engine takes no plugins.</param>
public sealed record ProjectPlugins(IReadOnlyList<ProjectPlugin> Items)
{
	/// <summary>Gets the folder that has a folder for each plugin, or <see langword="null"/> for a project whose engine takes no plugins. It can be missing while there is no plugin.</summary>
	public string? Folder { get; init; }
}

/// <summary>
/// A TRNG plugin of a project.
/// </summary>
/// <param name="Name">The name that the user sees: the one that the plugin gives itself, or the file name of its library.</param>
/// <param name="ScriptName">The name that the scripts have for it, such as <c>plugin_lanterns</c>.</param>
/// <param name="LibraryFile">The full path of its library in the project.</param>
public sealed record ProjectPlugin(string Name, string ScriptName, string LibraryFile)
{
	/// <summary>Gets the full path of its folder, which has everything that came with it.</summary>
	public required string Folder { get; init; }

	/// <summary>Gets its description, or <see langword="null"/> when it has none.</summary>
	public string? Description { get; init; }

	/// <summary>Gets a value indicating whether the description is written in Markdown.</summary>
	public bool IsMarkdown { get; init; }

	/// <summary>Gets a value indicating whether the engine folder has this version of the library, so that the game uses it.</summary>
	public bool IsInEngineFolder { get; init; }
}

/// <summary>
/// Tells that the TRNG plugins of a project can be different.
/// </summary>
/// <param name="Project">The project.</param>
public sealed record ProjectPluginsNotice(ProjectId Project);
