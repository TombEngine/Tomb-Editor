using NLog;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core;
using TombIDE.Core.Engines;
using TombIDE.Core.Sessions;

namespace TombIDE.Presentation.Shell.Studio;

/// <summary>
/// Completes the files of an opened project with what the quirks of its engine make (<see cref="IEngineQuirks.CompleteOpenedProjectAsync"/>: the API stubs and the
/// <c>.luarc.json</c> of a Tomb Engine project that was made before the stubs were generated at install). It never replaces what is there, so a project that has its files
/// costs a look at the folder.
/// </summary>
public sealed class EngineProjectPreparation : IProjectPreparation
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IEngineQuirkProvider _quirks;
	private readonly IdeResources _resources;

	/// <summary>
	/// Creates the preparation.
	/// </summary>
	/// <param name="quirks">Gives the quirks of the engine of a project.</param>
	/// <param name="resources">The files of the IDE.</param>
	public EngineProjectPreparation(IEngineQuirkProvider quirks, IdeResources resources)
	{
		_quirks = quirks;
		_resources = resources;
	}

	/// <inheritdoc/>
	public async Task PrepareAsync(ProjectSession session, CancellationToken cancellationToken = default)
	{
		try
		{
			// The quirk writes about thirty files, so it runs on a pool thread behind the loading view.
			IReadOnlyList<string> written = await Task.Run(() => _quirks.For(session.Project.Engine).CompleteOpenedProjectAsync(session.Project, _resources, cancellationToken), cancellationToken);

			if (written.Count > 0)
				s_logger.Info("Completed {0} missing files of the project {1}.", written.Count, session.DisplayName);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			// The project opens without the API completion; nothing else depends on the files.
			s_logger.Warn(exception, "The files of the project {0} could not be completed.", session.DisplayName);
		}
	}
}
