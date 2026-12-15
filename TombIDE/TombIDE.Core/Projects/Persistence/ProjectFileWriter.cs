using Nickelony.Toolkit.AtomicFiles;
using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Projects.Persistence;

/// <summary>
/// Writes a project as a <c>.trproj</c> file of the current format. The file is replaced atomically: after a failure, a crash or a power loss it still holds the old
/// content or the complete new content, never a part of it.
/// </summary>
public sealed class ProjectFileWriter
{
	private readonly AtomicFileWriter _writer = new();

	/// <summary>
	/// Turns a document into the text of a project file.
	/// </summary>
	/// <param name="document">The document.</param>
	/// <returns>The JSON text.</returns>
	public static string ToJson(ProjectDocument document)
		=> JsonSerializer.Serialize(TrprojFile.From(document), TrprojJsonContext.Default.TrprojFile);

	/// <summary>
	/// Writes a document to a file. The folder of the file must exist.
	/// </summary>
	/// <param name="path">The path of the project file. A file that is there is replaced.</param>
	/// <param name="document">The document.</param>
	/// <param name="cancellationToken">A token that cancels the write before the file is replaced.</param>
	/// <exception cref="ProjectFileException">
	/// The file could not be written. The old file, if there was one, is unchanged for <see cref="ProjectFileProblem.WriteFailed"/>; for
	/// <see cref="ProjectFileProblem.WriteStateUnknown"/> the file has to be read to tell what it holds.
	/// </exception>
	public async Task WriteAsync(string path, ProjectDocument document, CancellationToken cancellationToken = default)
	{
		byte[] content = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(ToJson(document) + Environment.NewLine);
		AtomicWriteResult result = await _writer.WriteAsync(path, content, AtomicWriteOptions.Default, cancellationToken).ConfigureAwait(false);

		if (result.Outcome == AtomicWriteOutcome.Written)
			return;

		if (result.Outcome == AtomicWriteOutcome.Canceled)
			throw new OperationCanceledException(cancellationToken);

		string staged = result.StagedFilePath is null ? string.Empty : " The new content is in " + result.StagedFilePath + ".";

		// Only a failed or rejected write is known not to have taken effect. A publish that raised an error without saying whether it went through (and an outcome that
		// says nothing) may have replaced the file.
		ProjectFileProblem problem = result.Outcome is AtomicWriteOutcome.Failed or AtomicWriteOutcome.Rejected
			? ProjectFileProblem.WriteFailed
			: ProjectFileProblem.WriteStateUnknown;

		throw new ProjectFileException(
			problem,
			path,
			"The project file " + Path.GetFileName(path) + " could not be written (" + result.Outcome + ")." + staged,
			innerException: result.Exception);
	}
}
