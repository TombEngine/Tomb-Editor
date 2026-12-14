using Nickelony.Toolkit.Localization;
using NLog;
using System.Threading.Tasks;
using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.Shell.Actions;

/// <summary>
/// What a project can do from the title bar and from the keyboard (Shift+Alt+R and F4): launch its game through the launch gate, and show its folder. The actions belong to one project; the shell
/// runs those of the project in front.
/// </summary>
public sealed class ProjectActions
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly IGameLauncher _launcher;
	private readonly IProgramStarter _starter;
	private readonly IShellPrompts _prompts;
	private readonly IShellStatus _status;
	private readonly Localizer _text;

	/// <summary>
	/// Creates the actions of a session.
	/// </summary>
	/// <param name="session">The project that the actions are for.</param>
	/// <param name="launcher">The launch gate and the start of the game.</param>
	/// <param name="starter">Starts the file explorer.</param>
	/// <param name="prompts">Tells the user what the launch gate refused.</param>
	/// <param name="status">Where the outcome is reported.</param>
	/// <param name="text">The texts.</param>
	public ProjectActions(ProjectSessionViewModel session, IGameLauncher launcher, IProgramStarter starter, IShellPrompts prompts, IShellStatus status, Localizer text)
	{
		_session = session;
		_launcher = launcher;
		_starter = starter;
		_prompts = prompts;
		_status = status;
		_text = text;
	}

	/// <summary>Gets a value indicating whether the actions can run: not while the project is still loading ([SHELL-STARTUP-LOAD]).</summary>
	public bool CanRun => !_session.IsStarting;

	/// <summary>
	/// Launches the game of the project. The gate decides: a project without a launcher and an engine that needs a compiled script that does not exist yet are told so (the second
	/// takes the user to the Scripting Studio), and a game that runs already is not started twice.
	/// </summary>
	/// <returns>The decision that was acted on.</returns>
	public async Task<GameLaunchDecision> LaunchGameAsync()
	{
		GameLaunchDecision decision;

		// The game reads the files of the project: what a page kept back for a moment (a change of the splash settings) is written first.
		await _session.FlushPendingWorkAsync();

		try
		{
			decision = _launcher.Launch(_session.Session.Project);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The game of {0} could not be started.", _session.Name);

			await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Launch.Failed", _session.Name, exception.Message));

			return new GameLaunchDecision(GameLaunchStatus.NoLauncher, null, [], null, []);
		}

		switch (decision.Status)
		{
			case GameLaunchStatus.Ready:
				_status.Report(_text.Format("TombIDE.Shell.Launch.Started", _session.Name));
				break;

			case GameLaunchStatus.AlreadyRunning:
				_status.Report(_text.Format("TombIDE.Shell.Launch.AlreadyRunning", _session.Name));
				break;

			case GameLaunchStatus.NeedsCompiledScript:
				_ = _session.NavigateTo(ShellPageIds.Script);

				await _prompts.ShowInformationAsync(_text["TombIDE.Shell.Title"], _text["TombIDE.Shell.Launch.NeedsCompiledScript"]);
				break;

			default:
				await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.Launch.NoLauncher", _session.Name));
				break;
		}

		return decision;
	}

	/// <summary>
	/// Shows the project folder in the file explorer.
	/// </summary>
	public async Task OpenProjectFolderAsync()
	{
		try
		{
			_starter.OpenFolder(_session.Root);
		}
		catch (ProcessStartException exception)
		{
			s_logger.Warn(exception, "The folder of {0} could not be opened.", _session.Name);

			await _prompts.ShowErrorAsync(_text["TombIDE.Shell.Title"], _text.Format("TombIDE.Shell.OpenFolder.Failed", _session.Root, exception.Message));
		}
	}
}
