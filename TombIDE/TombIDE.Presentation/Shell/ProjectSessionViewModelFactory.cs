using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Collections.Generic;
using TombIDE.Core.Launching;
using TombIDE.Core.Processes;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Localization;
using TombIDE.Presentation.Shell.Actions;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Presentation.Shell.Studio;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// Makes the view model of a session.
/// </summary>
public interface IProjectSessionViewModelFactory
{
	/// <summary>
	/// Creates the view model of a session that was opened.
	/// </summary>
	/// <param name="session">The session of Core.</param>
	/// <returns>The view model, with the studio and the pages of the session.</returns>
	ProjectSessionViewModel Create(ProjectSession session);
}

/// <summary>
/// Makes the view model of a session from the studio factory and the page factories that the application registered.
/// </summary>
public sealed class ProjectSessionViewModelFactory : IProjectSessionViewModelFactory
{
	private readonly ISessionStudioFactory _studios;
	private readonly IProjectPreparation _preparation;
	private readonly IReadOnlyList<ISessionPageFactory> _pages;
	private readonly IUiDispatcher _dispatcher;
	private readonly IGameLauncher _launcher;
	private readonly IProgramStarter _starter;
	private readonly IShellPrompts _prompts;
	private readonly IShellStatus _status;
	private readonly ILocalizer _text;

	/// <summary>
	/// Creates the factory.
	/// </summary>
	/// <param name="studios">Makes the studio of a session.</param>
	/// <param name="preparation">Makes the files that a studio needs before it mounts.</param>
	/// <param name="pages">The factories of the pages that a session can show, in order; the first is the page that a session starts on.</param>
	/// <param name="dispatcher">Brings the changes of a session to the UI thread.</param>
	/// <param name="launcher">The launch gate and the start of the game.</param>
	/// <param name="starter">Starts the file explorer.</param>
	/// <param name="prompts">Tells the user what the launch gate refused.</param>
	/// <param name="status">Where the actions of a project report what they did.</param>
	/// <param name="text">The texts.</param>
	public ProjectSessionViewModelFactory(
		ISessionStudioFactory studios,
		IProjectPreparation preparation,
		IEnumerable<ISessionPageFactory> pages,
		IUiDispatcher dispatcher,
		IGameLauncher launcher,
		IProgramStarter starter,
		IShellPrompts prompts,
		IShellStatus status,
		ILocalizer text)
	{
		_studios = studios;
		_preparation = preparation;
		_pages = [.. pages];
		_dispatcher = dispatcher;
		_launcher = launcher;
		_starter = starter;
		_prompts = prompts;
		_status = status;
		_text = text;
	}

	/// <inheritdoc/>
	public ProjectSessionViewModel Create(ProjectSession session)
		=> new(session, _studios.Create(session), _preparation, _pages, _dispatcher, model => new ProjectActions(model, _launcher, _starter, _prompts, _status, _text));
}
