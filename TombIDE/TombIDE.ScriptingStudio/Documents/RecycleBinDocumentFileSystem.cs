using Microsoft.VisualBasic.FileIO;
using Nickelony.CodeKit.Documents.Failures;
using Nickelony.CodeKit.Documents.FileSystem;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Where a deleted file or folder goes: the recycle bin of the system, so the user can bring it back (plan T47f, parity inventory 6).
/// </summary>
/// <remarks>
/// A seam over the shell, so the logic of <see cref="RecycleBinDocumentFileSystem"/> is tested without touching the recycle bin of the user.
/// </remarks>
internal interface IRecycleBin
{
	/// <summary>
	/// Determines whether the volume of a path has a recycle bin, so <see cref="Move"/> keeps the item instead of erasing it.
	/// </summary>
	/// <param name="path">The full path of a file or folder.</param>
	/// <returns><see langword="true"/> when the item would go to the recycle bin; <see langword="false"/> for a network share or a removable drive, where the shell erases a deleted item for good without asking.</returns>
	bool CanRecycle(string path);

	/// <summary>
	/// Moves a file or a folder with its content into the recycle bin.
	/// </summary>
	/// <param name="path">The full path of an existing file or folder.</param>
	/// <exception cref="IOException">The item could not be moved (it is in use, the volume has no recycle bin, the user cancelled a system dialog).</exception>
	/// <exception cref="UnauthorizedAccessException">The user may not delete the item.</exception>
	void Move(string path);
}

/// <summary>
/// The recycle bin of Windows, through the same API as the WinForms studio (<c>Microsoft.VisualBasic.FileIO</c> with <c>SendToRecycleBin</c>).
/// </summary>
internal sealed class WindowsRecycleBin : IRecycleBin
{
	/// <inheritdoc/>
	public bool CanRecycle(string path)
	{
		try
		{
			string? root = Path.GetPathRoot(Path.GetFullPath(path));

			// A network share has no bin; the shell deletes there permanently and, with the flags of the studio, without a question.
			return !string.IsNullOrEmpty(root) && !root.StartsWith(@"\\", StringComparison.Ordinal) && new DriveInfo(root).DriveType == DriveType.Fixed;
		}
		catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
		{
			return false;
		}
	}

	/// <inheritdoc/>
	public void Move(string path)
	{
		if (File.Exists(path))
			FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
		else if (Directory.Exists(path))
			FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
		else
			throw new FileNotFoundException("The file or folder to delete does not exist.", path);
	}
}

/// <summary>
/// A document file system whose deletes go to the recycle bin instead of erasing the file, as the WinForms explorer deleted
/// (<c>RecycleOption.SendToRecycleBin</c>).
/// </summary>
/// <remarks>
/// <para>
/// The store deletes a document file (and a folder with its documents) through this decorator, so every delete of the studio is recoverable: the delete
/// command of the explorer, the delete of a workspace edit, an undo that removes a created file. A file that changed since the store read it is not
/// moved: the stamp is checked first, as the store's conflict guarantee requires, and the result is <see cref="FileDeleteOutcome.ExternalFileConflict"/>.
/// </para>
/// <para>
/// The shell call blocks, so it runs on a pool thread. A failure comes back as <see cref="FileDeleteOutcome.DeleteFailed"/> with the reason and the file
/// as it was, never as an exception.
/// </para>
/// </remarks>
internal sealed class RecycleBinDocumentFileSystem(IDocumentFileSystem inner, IRecycleBin recycleBin) : DocumentFileSystemDecorator(inner)
{
	/// <inheritdoc/>
	public override async Task<FileDeleteResult> DeleteAsync(string path, FileStamp expectedStamp, CancellationToken cancellationToken = default)
	{
		FileStamp actual = await Inner.CaptureStampAsync(path, cancellationToken).ConfigureAwait(false);

		if (actual != expectedStamp)
			return new FileDeleteResult(FileDeleteOutcome.ExternalFileConflict, actual);

		return await MoveAsync(path, cancellationToken).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public override Task<FileDeleteResult> DeleteDirectoryAsync(string path, CancellationToken cancellationToken = default)
		=> MoveAsync(path, cancellationToken);

	private async Task<FileDeleteResult> MoveAsync(string path, CancellationToken cancellationToken)
	{
		if (cancellationToken.IsCancellationRequested)
			return new FileDeleteResult(FileDeleteOutcome.Canceled);

		try
		{
			await Task.Run(() => recycleBin.Move(path), CancellationToken.None).ConfigureAwait(false);

			return new FileDeleteResult(FileDeleteOutcome.Deleted);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or OperationCanceledException)
		{
			return new FileDeleteResult(
				FileDeleteOutcome.DeleteFailed,
				Failure: new DocumentOperationFailure(DocumentOperationFailureCodes.DeleteFailed, exception.Message, exception));
		}
	}
}
