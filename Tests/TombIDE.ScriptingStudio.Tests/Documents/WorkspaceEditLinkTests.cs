using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.Toolkit.LocalPaths;
using System.IO;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// A file operation of a workspace edit acts on the entry that it names, and never on what a junction or a symbolic link leads to: a delete, a rename or an overwrite of a link is
/// refused whole, and a file that lies behind a link in its folder is still reached through the folder.
/// </summary>
[TestClass]
public class WorkspaceEditLinkTests
{
	// A studio whose script folder holds the folder Sub (with the files keep.lua and other.lua) and the junction Link that leads to it.
	private static async Task WithJunctionAsync(Func<StudioHarness, string, string, Task> body)
	{
		string root = Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"));
		string sub = Path.Combine(root, "Script", "Sub");
		string link = Path.Combine(root, "Script", "Link");

		try
		{
			_ = Directory.CreateDirectory(sub);
			File.WriteAllText(Path.Combine(sub, "keep.lua"), "keep" + Environment.NewLine);
			File.WriteAllText(Path.Combine(sub, "other.lua"), "other" + Environment.NewLine);
			JunctionHelper.Create(link, sub);

			await using StudioHarness studio = await StudioHarness.StartAsync(existingRoot: root);

			try
			{
				await body(studio, link, sub);
			}
			finally
			{
				// The link goes, as a link only, before the harness removes the project folder (a recursive delete of a folder cannot take a junction out of it); the folder that it
				// leads to is part of the project folder.
				JunctionHelper.Delete(link);
			}
		}
		finally
		{
			JunctionHelper.Delete(link);

			if (Directory.Exists(root))
				Directory.Delete(root, recursive: true);
		}
	}

	private static DocumentUri UriOf(string path)
		=> DocumentUri.FromLocalPath(path);

	private static void AssertSubIsIntact(string sub)
	{
		Assert.IsTrue(Directory.Exists(sub), "The folder that the junction leads to survived.");
		Assert.AreEqual("keep" + Environment.NewLine, File.ReadAllText(Path.Combine(sub, "keep.lua")));
		Assert.AreEqual("other" + Environment.NewLine, File.ReadAllText(Path.Combine(sub, "other.lua")));
	}

	[TestMethod]
	public void ARecursiveDeleteOfAJunction_IsRefused_AndTheFolderBehindItSurvives() => WpfTestHost.RunAsync(() => WithJunctionAsync(async (studio, link, sub) =>
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		DocumentEditResult result = await documents.ApplyEditAsync(new WorkspaceEdit([new DeleteFile(UriOf(link)) { Recursive = true }]));

		Assert.IsFalse(result.Succeeded);
		StringAssert.Contains(result.Failure, link, StringComparison.Ordinal);
		AssertSubIsIntact(sub);
		Assert.IsTrue(Directory.Exists(link), "The junction is still there, and it is not dangling.");
		Assert.IsTrue(File.Exists(Path.Combine(link, "keep.lua")));
	}));

	[TestMethod]
	public void ARenameOfAJunction_IsRefused_AndTheFolderBehindItIsNotMoved() => WpfTestHost.RunAsync(() => WithJunctionAsync(async (studio, link, sub) =>
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string renamed = Path.Combine(studio.ScriptFolder, "Link2");

		DocumentEditResult result = await documents.ApplyEditAsync(new WorkspaceEdit([new RenameFile(UriOf(link), UriOf(renamed))]));

		Assert.IsFalse(result.Succeeded);
		StringAssert.Contains(result.Failure, link, StringComparison.Ordinal);
		AssertSubIsIntact(sub);
		Assert.IsTrue(Directory.Exists(link));
		Assert.IsFalse(Directory.Exists(renamed), "Nothing was renamed.");
	}));

	[TestMethod]
	public void ARenameOntoAJunction_IsRefused_AndNothingOfTheEditIsApplied() => WpfTestHost.RunAsync(() => WithJunctionAsync(async (studio, link, sub) =>
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		string moved = Path.Combine(studio.ScriptFolder, "Moved.lua");

		// The first step is fine on its own, the second names an existing junction as its target: the whole edit is refused.
		DocumentEditResult result = await documents.ApplyEditAsync(new WorkspaceEdit(
		[
			new RenameFile(UriOf(Path.Combine(sub, "keep.lua")), UriOf(moved)),
			new RenameFile(UriOf(Path.Combine(sub, "other.lua")), UriOf(link)) { Overwrite = true }
		]));

		Assert.IsFalse(result.Succeeded);
		StringAssert.Contains(result.Failure, link, StringComparison.Ordinal);
		AssertSubIsIntact(sub);
		Assert.IsFalse(File.Exists(moved), "The first step of the refused edit was not applied.");
	}));

	[TestMethod]
	public void ADeleteOfAFileThroughAJunction_StillDeletesThatFile() => WpfTestHost.RunAsync(() => WithJunctionAsync(async (studio, link, sub) =>
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		// The folder is spelled through the junction; the name of the file is not a link, so the file goes and its neighbor stays.
		DocumentEditResult result = await documents.ApplyEditAsync(new WorkspaceEdit([new DeleteFile(UriOf(Path.Combine(link, "keep.lua")))]));

		Assert.IsTrue(result.Succeeded, result.Failure);
		Assert.IsFalse(File.Exists(Path.Combine(sub, "keep.lua")));
		Assert.IsTrue(File.Exists(Path.Combine(sub, "other.lua")));
		Assert.IsTrue(Directory.Exists(link));
	}));

	[TestMethod]
	public void AFileSymbolicLink_IsNeverFollowedByADelete_ARenameOrAnOverwrite()
	{
		string root = Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"));
		string script = Path.Combine(root, "Script");
		string target = Path.Combine(script, "b.lua");
		string link = Path.Combine(script, "a.lua");
		string? inconclusive = null;

		try
		{
			_ = Directory.CreateDirectory(script);
			File.WriteAllText(target, "target" + Environment.NewLine);

			try
			{
				_ = File.CreateSymbolicLink(link, target);
			}
			catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
			{
				inconclusive = "This machine cannot make a symbolic link: " + exception.Message;
			}

			if (inconclusive is null)
				WpfTestHost.RunAsync(() => CheckFileLinkAsync(root, script, target, link));
		}
		finally
		{
			// Only the link itself goes; the file that it leads to is part of the project folder that is removed below.
			if (File.Exists(link) && new FileInfo(link).Attributes.HasFlag(FileAttributes.ReparsePoint))
				File.Delete(link);

			if (Directory.Exists(root))
				Directory.Delete(root, recursive: true);
		}

		// The result of a test that cannot run is outside of the host of the thread: it must reach the runner as it is.
		if (inconclusive is not null)
			Assert.Inconclusive(inconclusive);
	}

	private static async Task CheckFileLinkAsync(string root, string script, string target, string link)
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(existingRoot: root);

		var documents = studio.Services.GetRequiredService<DocumentSession>();

		DocumentEditResult delete = await documents.ApplyEditAsync(new WorkspaceEdit([new DeleteFile(UriOf(link))]));
		DocumentEditResult rename = await documents.ApplyEditAsync(new WorkspaceEdit([new RenameFile(UriOf(link), UriOf(Path.Combine(script, "c.lua")))]));
		DocumentEditResult overwrite = await documents.ApplyEditAsync(new WorkspaceEdit([new CreateFile(UriOf(link)) { Overwrite = true }]));

		Assert.IsFalse(delete.Succeeded);
		Assert.IsFalse(rename.Succeeded);
		Assert.IsFalse(overwrite.Succeeded);
		Assert.AreEqual("target" + Environment.NewLine, File.ReadAllText(target), "The file behind the link was neither deleted, moved nor overwritten.");
		Assert.IsFalse(File.Exists(Path.Combine(script, "c.lua")));
		Assert.IsTrue(new FileInfo(link).Attributes.HasFlag(FileAttributes.ReparsePoint), "The link is still a link.");
	}
}
