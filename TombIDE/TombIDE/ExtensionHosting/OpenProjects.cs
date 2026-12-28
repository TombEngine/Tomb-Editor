using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.Extensions;
using TombIDE.Presentation.Shell;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Tells the extensions about the open projects.
/// </summary>
/// <param name="shell">Holds the open projects.</param>
public sealed class OpenProjects(ShellViewModel shell) : IOpenProjects
{
	/// <inheritdoc/>
	public GameProject? Front => shell.ActiveSession is { } session ? Describe(session.Session) : null;

	private static GameProject Describe(ProjectSession session)
	{
		Project project = session.Project;

		return new GameProject
		{
			Id = new ProjectId(session.Id),
			FileName = project.FilePath,
			Name = project.Name,
			EngineId = project.Engine.Id,
			Folder = project.Root,
			EngineFolder = project.EngineRoot,
			LevelsFolder = project.LevelsDirectory,
			ScriptFolder = project.ScriptDirectory
		};
	}
}
