using NLog;
using System;
using System.Threading.Tasks;
using TombIDE.Core.Sessions;
using TombIDE.Presentation.Localization;
using TombIDE.Presentation.Shell;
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
public sealed class SessionStudioFactory(StudioContainers containers, IApplicationHost application, IShellStatus status, ILocalizer text) : ISessionStudioFactory
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public ISessionStudio? Create(ProjectSession session)
	{
		StudioContainer? container = null;

		try
		{
			container = containers.Create();

			IScriptingStudioHost host = container.Hosts.Create(new ProjectSessionScriptingSource(session));

			return new ScriptingSessionStudio(session, container, host, application, status, text);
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
