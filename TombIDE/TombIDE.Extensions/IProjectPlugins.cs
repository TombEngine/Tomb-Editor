using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombIDE.Extensions;

/// <summary>
/// The TRNG plugins of the open projects: what the Plugin Manager of TombIDE lists. An extension can write the credits of a level set from it, or compare the plugins with a list of the newest versions.
/// It only reads; the user installs and removes the plugins. It can be used on any thread.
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
