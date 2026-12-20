namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The ids of the commands that an agent can reach. The editor commands keep the ids of <c>Nickelony.CodeKit.Editor.Commands</c>, so an agent that knows them
/// from another editor finds the same names; the build and the search are the studio's own.
/// </summary>
/// <remarks>
/// The commands that control the bridge itself start with <c>agent.</c> (<see cref="TombLib.Workbench.AgentBridge.AgentAllowRule.ReservedPrefix"/>) and no rule can allow them.
/// </remarks>
public static class AgentCommandIds
{
	/// <summary>Reads the active document and what is open.</summary>
	public const string GetContext = "editor.getContext";

	/// <summary>Opens a file.</summary>
	public const string OpenDocument = "editor.openDocument";

	/// <summary>Moves the caret.</summary>
	public const string GoTo = "editor.goTo";

	/// <summary>Selects a range of the active document.</summary>
	public const string Select = "editor.select";

	/// <summary>Scrolls a line of the active document into view.</summary>
	public const string RevealLine = "editor.revealLine";

	/// <summary>Reads the problems of one document.</summary>
	public const string GetDiagnostics = "editor.getDiagnostics";

	/// <summary>Reads the problems of the project.</summary>
	public const string GetWorkspaceDiagnostics = "editor.getWorkspaceDiagnostics";

	/// <summary>Proposes a change for the user to review.</summary>
	public const string ProposeChange = "editor.proposeChange";

	/// <summary>Builds the script.</summary>
	public const string Build = "build.start";

	/// <summary>Searches the files of the script folder.</summary>
	public const string FindInFiles = "search.query";

	/// <summary>Copies the setup text of every tool of the suite for an agent to the clipboard (a command of the user, never of an agent).</summary>
	public const string CopySetup = "agent.copySetup";

	/// <summary>Turns the agent bridge of TombIDE on or off in the agent settings of the suite (a command of the user, never of an agent).</summary>
	public const string Toggle = "agent.toggle";
}
