using System.Collections.Generic;
using System.ComponentModel;

namespace TombIDE.Agent;

/// <summary>The arguments of <c>plugins.install</c>.</summary>
/// <param name="Source">The zip file or the folder.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record InstallPluginArguments(
	[property: Description("The full path of the zip file or the folder of the plugin: it holds one plugin library (plugin_*.dll) and the files that go with it.")] string Source,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>The arguments of <c>plugins.uninstall</c>.</summary>
/// <param name="Plugin">The plugin.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record UninstallPluginArguments(
	[property: Description("The plugin: its name, the name that the scripts use, the file name of its library, or the full path of its folder, as plugins.list lists them.")] string Plugin,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>A plugin of a project.</summary>
/// <param name="Name">The name.</param>
/// <param name="ScriptName">The name that the scripts use.</param>
/// <param name="Library">The file name of the library.</param>
/// <param name="Folder">The folder.</param>
/// <param name="IsDeployed">Whether the engine folder has this version of the library.</param>
/// <param name="Description">The description.</param>
internal sealed record PluginEntry(
	[property: Description("The name that the plugin gives itself, or the file name of its library.")] string Name,
	[property: Description("The name that the scripts use for the plugin (Plugin= entries): the file name of the library without its extension.")] string ScriptName,
	[property: Description("The file name of the library (plugin_*.dll).")] string Library,
	[property: Description("The full path of the folder of the plugin in the plugins folder.")] string Folder,
	[property: Description("Whether the engine folder has this version of the library; a plugin that is not deployed is not loaded by the game.")] bool IsDeployed,
	[property: Description("The description of the plugin, or nothing.")] string? Description);

/// <summary>The answer of <c>plugins.list</c>.</summary>
/// <param name="PluginsFolder">The plugins folder.</param>
/// <param name="Plugins">The plugins.</param>
internal sealed record PluginListResult(
	[property: Description("The full path of the plugins folder of the project.")] string PluginsFolder,
	[property: Description("The plugins, in alphabetical order of their names.")] IReadOnlyList<PluginEntry> Plugins);

/// <summary>The answer of <c>plugins.install</c> and <c>plugins.uninstall</c>.</summary>
/// <param name="Plugin">The plugin.</param>
/// <param name="DeployWarning">Why the plugins could not be deployed.</param>
/// <param name="ScriptProblem">Why the scripts were not changed.</param>
/// <param name="List">The plugins after the change.</param>
internal sealed record PluginChangeResult(
	[property: Description("The plugin that was installed or removed.")] PluginEntry Plugin,
	[property: Description("Why the libraries could not be deployed into the engine folder (a file in use while the game runs), or nothing. The change is made; the game does not load a plugin that is not deployed.")] string? DeployWarning,
	[property: Description("Why the scripts were not given the entry and the string of an installed plugin, or nothing.")] string? ScriptProblem,
	[property: Description("The plugins of the project after the change.")] PluginListResult List);
