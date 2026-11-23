using Nickelony.Toolkit.FileEnumeration;
using Nickelony.Toolkit.FileOperations;
using System;
using System.Collections.Generic;
using System.IO;
using TombIDE.ScriptingStudio.Documents;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The disk the File Explorer operates on: the local disk, except that a delete goes to the recycle bin of the system, as WinForms deleted
/// (<c>RecycleOption.SendToRecycleBin</c>), so the user can bring the file back from Windows.
/// </summary>
/// <remarks>
/// <para>
/// A delete that the undo of a creation runs (<c>onlyIfEmpty</c>, an empty file or folder that the explorer made itself) is not sent to the bin: there is nothing
/// to keep. Every other delete is. The recycle bin cannot restore an item for the studio, so a delete is a barrier in the undo history of the explorer, and the
/// recovery is the bin of Windows (the question before a delete says so). The decorator is the inner file system of the document file system, so a file that a
/// tab shows is deleted through the store (its tab closes) and every other file reaches this class.
/// </para>
/// <para>
/// A volume without a bin (a network share, a removable drive) must never reach <see cref="IRecycleBin.Move"/>, which the shell would erase for good without a
/// word; <see cref="ExplorerPrompts"/> asks before such a delete, and a refused question never calls this class.
/// </para>
/// </remarks>
internal sealed class RecycleBinFileTreeFileSystem(IWritableFileTreeFileSystem inner, IRecycleBin recycleBin) : IWritableFileTreeFileSystem
{
	/// <inheritdoc/>
	public IReadOnlyList<FileTreeEntry> ReadDirectory(string path)
		=> inner.ReadDirectory(path);

	/// <inheritdoc/>
	public FileAttributes GetAttributes(string path)
		=> inner.GetAttributes(path);

	/// <inheritdoc/>
	public bool DirectoryExists(string path)
		=> inner.DirectoryExists(path);

	/// <inheritdoc/>
	public string GetPathOnDisk(string folderPath, string name)
		=> inner.GetPathOnDisk(folderPath, name);

	/// <inheritdoc/>
	public string? ReadText(string filePath)
		=> inner.ReadText(filePath);

	/// <inheritdoc/>
	public bool FileExists(string path)
		=> inner.FileExists(path);

	/// <inheritdoc/>
	public long GetFileLength(string path)
		=> inner.GetFileLength(path);

	/// <inheritdoc/>
	public DateTime GetLastWriteTimeUtc(string path)
		=> inner.GetLastWriteTimeUtc(path);

	/// <inheritdoc/>
	public void CreateDirectory(string path)
		=> inner.CreateDirectory(path);

	/// <inheritdoc/>
	public void CreateFile(string path)
		=> inner.CreateFile(path);

	/// <inheritdoc/>
	public void Move(string sourcePath, string destinationPath, bool overwrite)
		=> inner.Move(sourcePath, destinationPath, overwrite);

	/// <inheritdoc/>
	public void Copy(string sourcePath, string destinationPath, bool overwrite)
		=> inner.Copy(sourcePath, destinationPath, overwrite);

	/// <inheritdoc/>
	public void Delete(string path, bool onlyIfEmpty)
	{
		if (onlyIfEmpty)
			inner.Delete(path, onlyIfEmpty);
		else
			recycleBin.Move(path);
	}
}
