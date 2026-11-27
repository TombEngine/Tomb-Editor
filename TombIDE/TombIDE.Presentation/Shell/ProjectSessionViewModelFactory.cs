using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Collections.Generic;
using TombIDE.Core.Sessions;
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

	/// <summary>
	/// Creates the factory.
	/// </summary>
	/// <param name="studios">Makes the studio of a session.</param>
	/// <param name="preparation">Makes the files that a studio needs before it mounts.</param>
	/// <param name="pages">The factories of the pages that a session can show, in order; the first is the page that a session starts on.</param>
	/// <param name="dispatcher">Brings the changes of a session to the UI thread.</param>
	public ProjectSessionViewModelFactory(ISessionStudioFactory studios, IProjectPreparation preparation, IEnumerable<ISessionPageFactory> pages, IUiDispatcher dispatcher)
	{
		_studios = studios;
		_preparation = preparation;
		_pages = [.. pages];
		_dispatcher = dispatcher;
	}

	/// <inheritdoc/>
	public ProjectSessionViewModel Create(ProjectSession session)
		=> new(session, _studios.Create(session), _preparation, _pages, _dispatcher);
}
