using NLog;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Creates a level (plan step 3.4a): its folder in the levels folder, a <c>.prj2</c> file made from the template of the engine, the level file, and an entry in the project. The
/// scripts are not touched: when the user asks for it, the result has the request for the Scripting Studio to register the level (see <see cref="LevelScriptSection"/>).
/// </summary>
public sealed class LevelCreator : ILevelCreator
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IProjectDocumentWriter _documents;

	// Two creations take turns, so that a creation that fails cannot remove the folder of another one that made it first.
	private readonly SemaphoreSlim _creating = new(1, 1);

	/// <summary>
	/// Creates the service with a write gate of its own. The dependency injection container gives every service the same gate instead.
	/// </summary>
	public LevelCreator()
		: this(new ProjectDocumentWriter(EngineCatalog.BuiltIn))
	{ }

	/// <summary>
	/// Creates the service.
	/// </summary>
	/// <param name="documents">The writer that every change of a project file goes through.</param>
	public LevelCreator(IProjectDocumentWriter documents)
		=> _documents = documents;

	/// <inheritdoc/>
	public Task<LevelCreationResult> CreateAsync(Project project, NewLevelRequest request, CancellationToken cancellationToken = default)
		=> CreateAsync(() => project, request, cancellationToken);

	/// <inheritdoc/>
	public async Task<LevelCreationResult> CreateAsync(Func<Project> currentProject, NewLevelRequest request, CancellationToken cancellationToken = default)
	{
		await _creating.WaitAsync(cancellationToken).ConfigureAwait(false);

		try
		{
			return await CreateCoreAsync(currentProject, request, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			_ = _creating.Release();
		}
	}

	private async Task<LevelCreationResult> CreateCoreAsync(Func<Project> currentProject, NewLevelRequest request, CancellationToken cancellationToken)
	{
		Project project = currentProject();
		(string name, string dataFileName) = LevelRecords.RequireNames(project, request.Name, request.DataFileName);
		string folder = Path.Combine(project.LevelsDirectory, name);

		if (!FolderOperations.IsMissingOrEmpty(folder))
			throw new LevelOperationException(LevelProblem.FolderNotEmpty, folder, "A folder called " + name + " is in the levels folder and has files in it.");

		cancellationToken.ThrowIfCancellationRequested();

		bool folderExisted = Directory.Exists(folder);

		try
		{
			_ = Directory.CreateDirectory(folder);

			await Task.Run(() => Prj2Template.Write(Path.Combine(folder, dataFileName + Prj2Files.Extension), project, dataFileName), cancellationToken).ConfigureAwait(false);

			LevelFile.Write(Path.Combine(folder, LevelFile.DefaultFileName), name, null);

			var entry = new LevelEntry(name, StoredPath.From(folder, project.Root), null);
			ProjectDocument document = await _documents.UpdateAsync(currentProject, current => LevelRecords.AddEntry(current, project.Root, entry), cancellationToken).ConfigureAwait(false);

			Project changed = currentProject().WithDocument(document);
			LevelScriptSection section = LevelScriptSection.For(project.Engine);
			ScriptRegistration? registration = request.GenerateScript ? section.Register(name, dataFileName, request.AmbientSoundId, request.EnableHorizon) : null;

			return new LevelCreationResult(changed, LevelRecords.ToLevel(changed, entry), registration);
		}
		catch (Exception exception)
		{
			// What the creation made is removed; a folder that was there and empty is left empty.
			if (folderExisted)
				FolderOperations.TryDeleteContents(folder);
			else
				FolderOperations.TryDeleteFolder(folder);

			if (exception is OperationCanceledException or LevelOperationException)
				throw;

			s_logger.Error(exception, "Creating the level {0} failed; what it created was removed.", name);

			throw new LevelOperationException(LevelProblem.Failed, folder, "The level could not be created: " + exception.Message, exception);
		}
	}
}
