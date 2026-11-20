#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Failures;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.Toolkit.LocalPaths;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Workspace;

namespace TombEditor.Tests.ScriptingStudio;

[TestClass]
[TestCategory("TextEditorBaseModernization")]
public sealed class RecycleBinWorkspaceFileSystemTests
{
	private static readonly FileStamp s_stamp = new(true, 4, DateTime.UnixEpoch, "hash");

	[TestMethod]
	public async Task DeleteAsync_ExistingFile_SendsToRecycleBinAfterStampCheck()
	{
		string path = Path.Combine(Path.GetTempPath(), $"idekit-workspace-{Guid.NewGuid():N}.txt");
		File.WriteAllText(path, "data");
		var recycled = new List<string>();
		var fileSystem = new RecycleBinWorkspaceFileSystem(
			new StubFileSystem { CurrentStamp = s_stamp },
			recycled.Add,
			_ => { });

		try
		{
			FileDeleteResult result = await fileSystem.DeleteAsync(path, s_stamp, CancellationToken.None);

			Assert.AreEqual(FileDeleteOutcome.Deleted, result.Outcome);
			CollectionAssert.AreEqual(new[] { path }, recycled);
			Assert.IsTrue(File.Exists(path), "The shell callback is a test stub and must not delete the file.");
		}
		finally
		{
			File.Delete(path);
		}
	}

	[TestMethod]
	public async Task DeleteAsync_StampMismatch_ReportsConflictWithoutShellCall()
	{
		string path = Path.Combine(Path.GetTempPath(), $"idekit-workspace-{Guid.NewGuid():N}.txt");
		File.WriteAllText(path, "data");
		FileStamp observedStamp = new(true, 9, DateTime.UnixEpoch.AddMinutes(1), "changed");
		var recycled = new List<string>();
		var fileSystem = new RecycleBinWorkspaceFileSystem(
			new StubFileSystem { CurrentStamp = observedStamp },
			recycled.Add,
			_ => { });

		try
		{
			FileDeleteResult result = await fileSystem.DeleteAsync(path, s_stamp, CancellationToken.None);

			Assert.AreEqual(FileDeleteOutcome.ExternalFileConflict, result.Outcome);
			Assert.AreEqual(observedStamp, result.ObservedOnDiskStamp);
			Assert.AreEqual(0, recycled.Count);
			Assert.IsTrue(File.Exists(path));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[TestMethod]
	public async Task DeleteAsync_MissingFile_IsNoOp()
	{
		string path = Path.Combine(Path.GetTempPath(), $"idekit-workspace-{Guid.NewGuid():N}.txt");
		var recycled = new List<string>();
		var fileSystem = new RecycleBinWorkspaceFileSystem(
			new StubFileSystem { CurrentStamp = s_stamp },
			recycled.Add,
			_ => { });

		FileDeleteResult result = await fileSystem.DeleteAsync(path, s_stamp, CancellationToken.None);

		Assert.AreEqual(FileDeleteOutcome.Deleted, result.Outcome);
		Assert.AreEqual(0, recycled.Count);
	}

	[TestMethod]
	public async Task DeleteAsync_ShellFailure_ReportsDeleteFailed()
	{
		string path = Path.Combine(Path.GetTempPath(), $"idekit-workspace-{Guid.NewGuid():N}.txt");
		File.WriteAllText(path, "data");
		var fileSystem = new RecycleBinWorkspaceFileSystem(
			new StubFileSystem { CurrentStamp = s_stamp },
			_ => throw new IOException("The shell operation failed."),
			_ => { });

		try
		{
			FileDeleteResult result = await fileSystem.DeleteAsync(path, s_stamp, CancellationToken.None);

			Assert.AreEqual(FileDeleteOutcome.DeleteFailed, result.Outcome);
			Assert.AreEqual(DocumentOperationFailureCodes.DeleteFailed, result.Failure!.Code);
			Assert.IsTrue(File.Exists(path));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[TestMethod]
	public async Task DeleteAsync_CancelledToken_ReportsCanceledWithoutShellCall()
	{
		string path = Path.Combine(Path.GetTempPath(), $"idekit-workspace-{Guid.NewGuid():N}.txt");
		File.WriteAllText(path, "data");
		var recycled = new List<string>();
		var fileSystem = new RecycleBinWorkspaceFileSystem(
			new StubFileSystem { CurrentStamp = s_stamp },
			recycled.Add,
			_ => { });
		using var cancellation = new CancellationTokenSource();
		cancellation.Cancel();

		try
		{
			FileDeleteResult result = await fileSystem.DeleteAsync(path, s_stamp, cancellation.Token);

			Assert.AreEqual(FileDeleteOutcome.Canceled, result.Outcome);
			Assert.AreEqual(0, recycled.Count);
		}
		finally
		{
			File.Delete(path);
		}
	}

	[TestMethod]
	public async Task DeleteDirectoryAsync_ExistingDirectory_SendsToRecycleBin()
	{
		string path = Path.Combine(Path.GetTempPath(), $"idekit-workspace-{Guid.NewGuid():N}");
		Directory.CreateDirectory(path);
		var recycled = new List<string>();
		var fileSystem = new RecycleBinWorkspaceFileSystem(
			new StubFileSystem(),
			_ => { },
			recycled.Add);

		try
		{
			FileDeleteResult result = await fileSystem.DeleteDirectoryAsync(path, CancellationToken.None);

			Assert.AreEqual(FileDeleteOutcome.Deleted, result.Outcome);
			CollectionAssert.AreEqual(new[] { path }, recycled);
			Assert.IsTrue(Directory.Exists(path), "The shell callback is a test stub and must not delete the directory.");
		}
		finally
		{
			Directory.Delete(path, recursive: true);
		}
	}

	[TestMethod]
	public async Task DeleteDirectoryAsync_MissingDirectory_IsNoOp()
	{
		string path = Path.Combine(Path.GetTempPath(), $"idekit-workspace-{Guid.NewGuid():N}");
		var recycled = new List<string>();
		var fileSystem = new RecycleBinWorkspaceFileSystem(
			new StubFileSystem(),
			_ => { },
			recycled.Add);

		FileDeleteResult result = await fileSystem.DeleteDirectoryAsync(path, CancellationToken.None);

		Assert.AreEqual(FileDeleteOutcome.Deleted, result.Outcome);
		Assert.AreEqual(0, recycled.Count);
	}

	[TestMethod]
	public void HostComposition_ResolvesRecycleBinFileSystemDecorator()
	{
		var services = new ServiceCollection();
		services.AddScriptingStudioHostComposition();

		using ServiceProvider serviceProvider = services.BuildServiceProvider();
		using IServiceScope scope = serviceProvider.CreateScope();

		IDocumentFileSystem fileSystem = scope.ServiceProvider.GetRequiredService<IDocumentFileSystem>();

		Assert.IsInstanceOfType(fileSystem, typeof(RecycleBinWorkspaceFileSystem));
	}

	private sealed class StubFileSystem : IDocumentFileSystem
	{
		public FileStamp CurrentStamp { get; set; } = FileStamp.Missing;

		public Task<FileReadResult> ReadAsync(string path, CancellationToken cancellationToken)
			=> throw new NotSupportedException();

		public Task<FileStamp> CaptureStampAsync(string path, CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();
			return Task.FromResult(CurrentStamp);
		}

		public Task<FileReplacementResult> WriteFileAsync(
			string destinationPath,
			ReadOnlyMemory<byte> content,
			FileStamp expectedStamp,
			CancellationToken cancellationToken)
			=> throw new NotSupportedException();

		public Task<FileMoveResult> MoveAsync(
			string sourcePath,
			string destinationPath,
			FileStamp expectedSourceStamp,
			DocumentIdentityPolicy identity,
			CancellationToken cancellationToken)
			=> throw new NotSupportedException();

		public Task<FileMoveResult> MoveDirectoryAsync(
			string sourcePath,
			string destinationPath,
			DocumentIdentityPolicy identity,
			CancellationToken cancellationToken)
			=> throw new NotSupportedException();

		public Task<FileDeleteResult> DeleteAsync(
			string path,
			FileStamp expectedStamp,
			CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();
			return Task.FromResult(new FileDeleteResult(FileDeleteOutcome.Deleted));
		}

		public Task<FileDeleteResult> DeleteDirectoryAsync(string path, CancellationToken cancellationToken)
		{
			cancellationToken.ThrowIfCancellationRequested();
			return Task.FromResult(new FileDeleteResult(FileDeleteOutcome.Deleted));
		}

		public Task<FileDirectoryCreationResult> CreateDirectoryAsync(string path, CancellationToken cancellationToken)
			=> throw new NotSupportedException();
	}
}
