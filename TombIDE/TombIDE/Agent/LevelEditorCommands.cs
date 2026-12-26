using Nickelony.Toolkit.Commands;
using NLog;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Processes;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;
using TombLib.Workbench.Commands;

namespace TombIDE.Agent;

/// <summary>
/// The command of an agent that opens a level in Tomb Editor and names the running editor, so that the agent goes on in the level with the server of Tomb Editor.
/// </summary>
/// <remarks>
/// <para>
/// The level is opened as Open Level of the Level Manager does (<see cref="LevelEditorLauncher"/>). The editor lists itself with its open file in the list of the running agent bridges
/// (<see cref="AgentInstanceRegistry"/>), which is how the command finds it; it talks to no bridge itself.
/// </para>
/// <para>
/// The agents of Tomb Editor have a switch of their own, which this command reads and never changes: with the switch off the level is opened for the user, and the answer says that the agent cannot
/// follow.
/// </para>
/// </remarks>
internal sealed class LevelEditorCommands(ShellViewModel shell, LevelEditorLauncher launcher, AgentInstanceLookup instances) : ICommandContributor
{
	// The start of the editor and the load of a large level, on a slow disk; a user who is asked about unsaved work may take longer, and the agent then asks again.
	private static readonly TimeSpan s_openTimeout = TimeSpan.FromSeconds(60);

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public string Contributor => "agent.levelEditor";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		yield return CommandDescriptor
			.Create<OpenInTombEditorArguments, OpenInTombEditorResult>(AgentCommandIds.OpenLevelInTombEditor, CommandKind.Action, OpenAsync)
			.WithTitle("Open Level in Tomb Editor")
			.WithCategory("Levels")
			.WithDescription("Opens a level of a project in Tomb Editor, as Open Level of the Level Manager does, waits up to a minute until the editor has it open, and answers with the id of that editor. Give the id to select_instance of the tombeditor server to edit the level. An editor that runs already takes the level over in place of its own and asks the user first about unsaved work; newWindow opens the level in a window of its own instead. An editor that has the level open already is only named. The agents of Tomb Editor must be turned on by the user; when they are off, the level opens and the answer says so.");
	}

	private async Task<OpenInTombEditorResult> OpenAsync(OpenInTombEditorArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session, allowWhileBuilding: true);

		ProjectLevel level = LevelCommands.FindLevel(session.Session.Project, arguments.Level);
		LevelEditorStart start = launcher.Prepare(level);

		if (start.File is not { } file)
			throw new CommandUnavailableException($"The level '{level.Name}' cannot be opened ({start.Health}). levels.list tells what its folder has.");

		bool agentsAreOn = instances.ReadSwitch(AgentTools.TombEditorId) == AgentSwitchState.On;

		if (agentsAreOn && instances.Find(AgentTools.TombEditorId, file) is { } open)
			return Ready(file, open, started: false);

		if (start.Program is null)
			throw new CommandUnavailableException($"Tomb Editor ({LevelEditorLauncher.ProgramName}) is not beside TombIDE.");

		try
		{
			_ = launcher.Start(start, arguments.NewWindow);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "An agent could not open {0} in the level editor.", file);

			throw new CommandUnavailableException($"Tomb Editor could not be started: {exception.Message}", exception);
		}

		s_logger.Info("An agent opened the level {0} of {1} in the level editor.", level.Name, session.Name);

		if (!agentsAreOn)
		{
			return new OpenInTombEditorResult(file, AlreadyOpen: false, Started: true, LevelEditorAccess.AgentsOff, Instance: null,
				"Tomb Editor was started with the level, and agents cannot reach it: its agents are turned off. Ask the user to turn Tomb Editor on (Agents page of its options), then run the command again.");
		}

		context.Report(null, "Waiting for Tomb Editor to open the level");

		AgentInstance? instance = await instances.WaitAsync(AgentTools.TombEditorId, file, s_openTimeout, cancellationToken).ConfigureAwait(true);

		return instance is not null
			? Ready(file, instance, started: true)
			: new OpenInTombEditorResult(file, AlreadyOpen: false, Started: true, LevelEditorAccess.NotReady, Instance: null,
				"Tomb Editor was started with the level but does not have it open yet. It may ask the user about unsaved work or a message of the level. Run the command again when the user has answered, or look with list_instances of the tombeditor server.");
	}

	private static OpenInTombEditorResult Ready(string file, AgentInstance instance, bool started)
		=> new(file, AlreadyOpen: !started, started, LevelEditorAccess.Ready, instance.Bridge,
			$"Call select_instance of the tombeditor server with the instance {instance.Bridge}, then edit the level with its tools.");
}
