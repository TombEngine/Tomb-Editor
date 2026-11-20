#nullable enable

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Failures;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.Toolkit.LocalPaths;

namespace TombIDE.ScriptingStudio.Workspace;

/// <summary>
/// Decorates an <see cref="IDocumentFileSystem"/> with Windows shell recycle-bin deletion so the
/// workspace document authority removes files and directories through the recycle bin instead of
/// deleting them permanently. The workspace library itself is host-neutral and deletes permanently.
/// </summary>
internal sealed class RecycleBinWorkspaceFileSystem : IDocumentFileSystem
{
	private readonly IDocumentFileSystem _inner;
	private readonly Action<string> _sendFileToRecycleBin;
	private readonly Action<string> _sendDirectoryToRecycleBin;

	public RecycleBinWorkspaceFileSystem(IDocumentFileSystem inner)
		: this(inner, SendFileToRecycleBin, SendDirectoryToRecycleBin)
	{ }

	internal RecycleBinWorkspaceFileSystem(
		IDocumentFileSystem inner,
		Action<string> sendFileToRecycleBin,
		Action<string> sendDirectoryToRecycleBin)
	{
		_inner = inner ?? throw new ArgumentNullException(nameof(inner));
		_sendFileToRecycleBin = sendFileToRecycleBin ?? throw new ArgumentNullException(nameof(sendFileToRecycleBin));
		_sendDirectoryToRecycleBin = sendDirectoryToRecycleBin ?? throw new ArgumentNullException(nameof(sendDirectoryToRecycleBin));
	}

	public Task<FileReadResult> ReadAsync(string path, CancellationToken cancellationToken)
		=> _inner.ReadAsync(path, cancellationToken);

	public Task<FileStamp> CaptureStampAsync(string path, CancellationToken cancellationToken)
		=> _inner.CaptureStampAsync(path, cancellationToken);

	public Task<FileReplacementResult> WriteFileAsync(
		string destinationPath,
		ReadOnlyMemory<byte> content,
		FileStamp expectedStamp,
		CancellationToken cancellationToken)
		=> _inner.WriteFileAsync(destinationPath, content, expectedStamp, cancellationToken);

	public Task<FileMoveResult> MoveAsync(
		string sourcePath,
		string destinationPath,
		FileStamp expectedSourceStamp,
		DocumentIdentityPolicy identity,
		CancellationToken cancellationToken)
		=> _inner.MoveAsync(sourcePath, destinationPath, expectedSourceStamp, identity, cancellationToken);

	public Task<FileMoveResult> MoveDirectoryAsync(
		string sourcePath,
		string destinationPath,
		DocumentIdentityPolicy identity,
		CancellationToken cancellationToken)
		=> _inner.MoveDirectoryAsync(sourcePath, destinationPath, identity, cancellationToken);

	public Task<FileDirectoryCreationResult> CreateDirectoryAsync(string path, CancellationToken cancellationToken)
		=> _inner.CreateDirectoryAsync(path, cancellationToken);

	public async Task<FileDeleteResult> DeleteAsync(
		string path,
		FileStamp expectedStamp,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(path);

		// The shell recycle bin exists only on Windows; elsewhere the inner file system deletes
		// permanently so the decorator stays usable in cross-platform test runs.
		if (!OperatingSystem.IsWindows())
			return await _inner.DeleteAsync(path, expectedStamp, cancellationToken).ConfigureAwait(false);

		try
		{
			cancellationToken.ThrowIfCancellationRequested();
			FileStamp actualStamp = await _inner.CaptureStampAsync(path, cancellationToken).ConfigureAwait(false);
			if (actualStamp != expectedStamp)
				return new FileDeleteResult(FileDeleteOutcome.ExternalFileConflict, actualStamp);

			if (File.Exists(path))
				_sendFileToRecycleBin(path);

			return new FileDeleteResult(FileDeleteOutcome.Deleted);
		}
		catch (OperationCanceledException)
		{
			return new FileDeleteResult(FileDeleteOutcome.Canceled);
		}
		catch (Exception exception)
		{
			return new FileDeleteResult(
				FileDeleteOutcome.DeleteFailed,
				Failure: new DocumentOperationFailure("DeleteFailed", exception.Message, exception));
		}
	}

	public Task<FileDeleteResult> DeleteDirectoryAsync(string path, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(path);

		if (!OperatingSystem.IsWindows())
			return _inner.DeleteDirectoryAsync(path, cancellationToken);

		try
		{
			cancellationToken.ThrowIfCancellationRequested();
			if (Directory.Exists(path))
				_sendDirectoryToRecycleBin(path);

			return Task.FromResult(new FileDeleteResult(FileDeleteOutcome.Deleted));
		}
		catch (OperationCanceledException)
		{
			return Task.FromResult(new FileDeleteResult(FileDeleteOutcome.Canceled));
		}
		catch (Exception exception)
		{
			return Task.FromResult(new FileDeleteResult(
				FileDeleteOutcome.DeleteFailed,
				Failure: new DocumentOperationFailure("DeleteFailed", exception.Message, exception)));
		}
	}

	// UIOption.OnlyErrorDialogs maps to FOF_SILENT | FOF_NOCONFIRMATION in the shell layer, so the
	// recycle-bin operation runs silently and shows no user interface.
	private static void SendFileToRecycleBin(string path)
		=> FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);

	private static void SendDirectoryToRecycleBin(string path)
		=> FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
}
