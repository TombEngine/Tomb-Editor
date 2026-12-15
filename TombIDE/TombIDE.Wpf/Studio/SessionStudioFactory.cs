using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.CommandCenter;
using TombIDE.Presentation.Shell.Studio;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.Wpf.Studio;

/// <summary>
/// Makes the Scripting Studio of each session (plan step 8.1): a studio host of its own over the session's project, in a service container of its own, with its own documents, its own language
/// servers and its own requests. The studios of all open projects share the settings and the named layouts of the user and nothing else (<see cref="StudioContainers"/>).
/// </summary>
/// <param name="containers">Makes the container of the studio of a project.</param>
/// <param name="application">The application that File &gt; Exit of a studio closes.</param>
/// <param name="status">Where the studios report their silent changes.</param>
/// <param name="text">The texts.</param>
/// <param name="commandCenter">The Command Center, whose Quick Pick the palette commands of every studio open.</param>
/// <param name="messenger">The messenger of the IDE, through which a studio tells the shell about the content that it changed.</param>
public sealed class SessionStudioFactory(StudioContainers containers, IApplicationHost application, IShellStatus status, Localizer text, CommandCenterViewModel commandCenter, IMessenger messenger) : ISessionStudioFactory
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public ISessionStudio? Create(ProjectSession session)
	{
		StudioContainer? container = null;

		try
		{
			// The studio belongs to the thread that makes it (its editors and documents do): the requests of the session run on the dispatcher of that thread. A thread without one cannot host a studio.
			Dispatcher dispatcher = Dispatcher.FromThread(Thread.CurrentThread) ?? throw new InvalidOperationException("The Scripting Studio is made on a thread that has no dispatcher.");

			container = containers.Create();

			IScriptingStudioHost host = container.Hosts.Create(new ProjectSessionScriptingSource(session));

			return new ScriptingSessionStudio(session, container, host, application, status, text, dispatcher, commandCenter.Open, messenger);
		}
		catch (Exception exception)
		{
			// The project opens without a studio (the Script mode shows its placeholder); a studio that cannot be made never keeps a project from opening.
			s_logger.Error(exception, "The Scripting Studio of the project {0} could not be made.", session.DisplayName);

			// The container ends in the background: this runs on the UI thread, which a disposal that resumes on it must not be blocked on.
			if (container is not null)
				_ = DisposeQuietlyAsync(container, session.DisplayName);

			return null;
		}
	}

	private static async Task DisposeQuietlyAsync(StudioContainer container, string projectName)
	{
		try
		{
			await container.DisposeAsync();
		}
		catch (Exception exception)
		{
			s_logger.Warn(exception, "The services of the Scripting Studio of the project {0}, which could not be made, did not end cleanly.", projectName);
		}
	}
}
