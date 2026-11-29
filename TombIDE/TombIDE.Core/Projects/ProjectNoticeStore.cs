using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.WorkspaceState;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.State;

namespace TombIDE.Core.Projects;

/// <summary>
/// The names of the notices that a user can ask not to see again in a project (<see cref="IProjectNoticeStore"/>).
/// </summary>
public static class ProjectNotices
{
	/// <summary>The notice of the Level Manager that a newer version of the engine is offered; it is hidden for the version that it offered.</summary>
	public const string EngineUpdate = "engine-update";
}

/// <summary>
/// Remembers, for one project, the notices that the user asked not to see again (owner decision 2026-11-29): the name of the notice and the key that it was hidden for, which is the version
/// that the engine update notice offered. The notice shows again when it has another key, such as a newer version. The answer belongs to the project and to this machine, so it is kept in the
/// state folder of the project, <c>.tide\state\notices.json</c>.
/// </summary>
public interface IProjectNoticeStore
{
	/// <summary>
	/// Reads the key that a notice was hidden for.
	/// </summary>
	/// <param name="projectRoot">The folder of the project.</param>
	/// <param name="notice">The name of the notice (<see cref="ProjectNotices"/>).</param>
	/// <param name="cancellationToken">A token that cancels the read.</param>
	/// <returns>The key; <see langword="null"/> when the notice was not hidden, or when the state cannot be read (it is logged).</returns>
	Task<string?> GetHiddenAsync(string projectRoot, string notice, CancellationToken cancellationToken = default);

	/// <summary>
	/// Hides a notice for a key.
	/// </summary>
	/// <param name="projectRoot">The folder of the project.</param>
	/// <param name="notice">The name of the notice (<see cref="ProjectNotices"/>).</param>
	/// <param name="key">What the notice was about when it was hidden, such as the version that it offered.</param>
	/// <param name="cancellationToken">A token that cancels the write.</param>
	/// <returns><see langword="true"/> when the answer is saved; <see langword="false"/> when it could not be written (a read-only project, a full disk), which is logged.</returns>
	Task<bool> HideAsync(string projectRoot, string notice, string key, CancellationToken cancellationToken = default);
}

/// <summary>
/// The notices of a project that were hidden, as the file <c>.tide\state\notices.json</c> holds them. The names of the members are the names of the file.
/// </summary>
internal sealed class ProjectNoticeFile
{
	/// <summary>Gets or sets the key that each notice was hidden for, by the name of the notice.</summary>
	public Dictionary<string, string> Hidden { get; set; } = [];
}

/// <summary>
/// The source-generated JSON form of <see cref="ProjectNoticeFile"/>.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ProjectNoticeFile))]
internal sealed partial class ProjectNoticeJsonContext : JsonSerializerContext
{ }

/// <summary>
/// <see cref="IProjectNoticeStore"/> over the <see cref="WorkspaceStateStore"/> of the Toolkit, the store that the Scripting Studio keeps its own state of the project in (it opens the same
/// folder with the same marks: <c>.tide</c> is hidden and <c>state</c> is ignored by version control, once, by the write that creates it).
/// </summary>
public sealed class ProjectNoticeStore : IProjectNoticeStore
{
	/// <summary>The name of the file in the <c>state</c> folder of the project.</summary>
	public const string FileName = "notices.json";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public async Task<string?> GetHiddenAsync(string projectRoot, string notice, CancellationToken cancellationToken = default)
	{
		WorkspaceStateReadResult<ProjectNoticeFile> result = await Open(projectRoot).ReadAsync(FileName, ProjectNoticeJsonContext.Default.ProjectNoticeFile, cancellationToken).ConfigureAwait(false);

		switch (result.Outcome)
		{
			case WorkspaceStateReadOutcome.Read when result.Value is { } file:
				return file.Hidden.TryGetValue(notice, out string? key) ? key : null;

			case WorkspaceStateReadOutcome.Missing:
				return null;

			default:
				// A file that cannot be read shows the notice, which is the safe answer; the next write replaces it.
				s_logger.Warn(result.Exception, "The hidden notices of {0} cannot be read ({1}).", projectRoot, result.Outcome);

				return null;
		}
	}

	/// <inheritdoc/>
	public async Task<bool> HideAsync(string projectRoot, string notice, string key, CancellationToken cancellationToken = default)
	{
		try
		{
			WorkspaceStateStore store = Open(projectRoot);

			// The other notices that the file holds stay.
			WorkspaceStateWriteResult result = await store.UpdateAsync(
				FileName,
				ProjectNoticeJsonContext.Default.ProjectNoticeFile,
				current =>
				{
					ProjectNoticeFile file = current ?? new ProjectNoticeFile();

					file.Hidden[notice] = key;

					return file;
				},
				cancellationToken).ConfigureAwait(false);

			// A file that does not decode is left as it is by an update; it holds nothing that can be kept, so the answer replaces it.
			if (result.Outcome == WorkspaceStateWriteOutcome.Failed && result.Exception is JsonException)
			{
				var replacement = new ProjectNoticeFile { Hidden = { [notice] = key } };

				result = await store.WriteAsync(FileName, replacement, ProjectNoticeJsonContext.Default.ProjectNoticeFile, cancellationToken).ConfigureAwait(false);
			}

			if (result.Outcome is WorkspaceStateWriteOutcome.Written or WorkspaceStateWriteOutcome.Unchanged)
				return true;

			s_logger.Warn(result.Exception, "The hidden notice {0} of {1} could not be saved ({2}).", notice, projectRoot, result.Outcome);

			return false;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The hidden notice {0} of {1} could not be saved.", notice, projectRoot);

			return false;
		}
	}

	private static WorkspaceStateStore Open(string projectRoot)
	{
		string root = LocalPath.Normalize(projectRoot);

		return new WorkspaceStateStore(
			root,
			Path.Combine(ProjectStateFolder.GetPath(root), ProjectStateFolder.StateFolderName),
			LocalPathComparisonPolicy.CaseInsensitive,
			new WorkspaceStateStoreOptions
			{
				HideFolder = true,
				IgnoreFileContent = ProjectStateFolder.IgnoreFileContent,
				ContainerFolderName = ProjectStateFolder.Name
			});
	}
}
