using System.ComponentModel;

namespace TombIDE.Agent;

/// <summary>
/// Whether the agent can reach Tomb Editor after <c>levels.openInTombEditor</c>.
/// </summary>
internal enum LevelEditorAccess
{
	/// <summary>An editor with the level open serves its agent bridge.</summary>
	Ready,

	/// <summary>The agents of Tomb Editor are turned off, or their settings cannot be read.</summary>
	AgentsOff,

	/// <summary>No editor listed the level as its open file within the wait.</summary>
	NotReady
}

/// <summary>The arguments of <c>levels.openInTombEditor</c>.</summary>
/// <param name="Level">The level.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
/// <param name="NewWindow">Whether the level opens in a window of its own.</param>
internal sealed record OpenInTombEditorArguments(
	[property: Description(LevelCommands.LevelArgument)] string Level,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null,
	[property: Description("Opens the level in a window of its own, so that the level of an editor that runs already stays open. Give it to work on several levels at once.")] bool NewWindow = false);

/// <summary>The answer of <c>levels.openInTombEditor</c>.</summary>
/// <param name="File">The file that the level opens.</param>
/// <param name="AlreadyOpen">Whether an editor had it open.</param>
/// <param name="Started">Whether the program was started.</param>
/// <param name="Access">Whether the agent can reach the editor.</param>
/// <param name="Instance">The instance that has the file open.</param>
/// <param name="NextStep">What to do next.</param>
internal sealed record OpenInTombEditorResult(
	[property: Description("The full path of the .prj2 file that the level opens.")] string File,
	[property: Description("Whether an editor that agents can reach had the file open already; nothing was started then.")] bool AlreadyOpen,
	[property: Description("Whether Tomb Editor was started with the file. An editor that runs already takes the file over instead of a second window, unless newWindow is given or its settings allow several windows.")] bool Started,
	[property: Description("Whether the bridge of that editor can be used: Ready (see instance), AgentsOff (the agents of Tomb Editor are turned off, which only the user changes) or NotReady (no editor had the level open in time).")] LevelEditorAccess Access,
	[property: Description("The id of the running editor with the level, for select_instance of the tombeditor server, or nothing when access is not Ready.")] string? Instance,
	[property: Description("What to do next, in words.")] string NextStep);
