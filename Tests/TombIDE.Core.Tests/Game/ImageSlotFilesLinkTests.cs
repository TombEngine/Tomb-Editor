using Nickelony.Toolkit.LocalPaths;
using TombIDE.Core.Game;
using TombIDE.Core.Tests.Support;

namespace TombIDE.Core.Tests.Game;

/// <summary>
/// The test of a file inside the engine folder (plan step 8.2b): a link on the way leads out of the folder, also one whose reparse data cannot be read.
/// </summary>
[TestClass]
public class ImageSlotFilesLinkTests
{
	private string _root = string.Empty;

	[TestInitialize]
	public void Initialize()
	{
		_root = Path.Combine(Path.GetTempPath(), "slot-files-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(Path.Combine(_root, "Engine", "data"));
		_ = Directory.CreateDirectory(Path.Combine(_root, "Outside"));
		File.WriteAllText(Path.Combine(_root, "Outside", "b.txt"), "b");
	}

	[TestCleanup]
	public void Cleanup()
	{
		Junctions.ClearDeny(Path.Combine(_root, "Engine", "Denied"));
		Junctions.Delete(Path.Combine(_root, "Engine", "Denied"));
		Junctions.Delete(Path.Combine(_root, "Engine", "Link"));

		if (Directory.Exists(_root))
			Directory.Delete(_root, recursive: true);
	}

	[TestMethod]
	public void AFileOfTheFolder_IsInside_AndAFileOutsideOrBehindAJunction_IsNot()
	{
		string engine = Path.Combine(_root, "Engine");

		if (!Junctions.TryCreate(Path.Combine(engine, "Link"), Path.Combine(_root, "Outside")))
			Assert.Inconclusive("This machine cannot make a junction.");

		Assert.IsTrue(ImageSlotFiles.IsInsideWithoutLinks(engine, Path.Combine(engine, "data", "a.png")));
		Assert.IsTrue(ImageSlotFiles.IsInsideWithoutLinks(engine, Path.Combine(engine, "New", "a.png")));
		Assert.IsFalse(ImageSlotFiles.IsInsideWithoutLinks(engine, Path.Combine(_root, "Outside", "b.txt")));
		Assert.IsFalse(ImageSlotFiles.IsInsideWithoutLinks(engine, Path.Combine(engine, "Link", "b.txt")));
		Assert.IsFalse(ImageSlotFiles.IsInsideWithoutLinks(engine, Path.Combine(engine, "Link", "New", "c.png")));
	}

	[TestMethod]
	public void AJunctionWhoseReparseDataCannotBeRead_IsStillALink()
	{
		// The probe of the library reads such a junction as no link, so the final-path test of the library is the second fence.
		string engine = Path.Combine(_root, "Engine");
		string link = Path.Combine(engine, "Denied");

		if (!Junctions.TryCreate(link, Path.Combine(_root, "Outside")))
			Assert.Inconclusive("This machine cannot make a junction.");

		if (!Junctions.TryDeny(link))
			Assert.Inconclusive("icacls was refused on the junction.");

		// Both fences refuse it: the probe (fixed in the library as 9.49: it reads the reparse tag) and the final-path test.
		Assert.IsTrue(FileSystemLinkProbe.IsLink(link, File.GetAttributes(link)), "The probe tells a junction whose reparse data cannot be read from a folder.");
		Assert.IsFalse(LocalPath.IsFolderOrDescendantThroughLinks(Path.Combine(link, "b.txt"), engine, LocalPathComparisonPolicy.CaseInsensitive), "The final-path test refuses it too.");

		Assert.IsFalse(ImageSlotFiles.IsInsideWithoutLinks(engine, Path.Combine(link, "b.txt")));
		Assert.IsFalse(ImageSlotFiles.IsInsideWithoutLinks(engine, Path.Combine(link, "New", "c.png")));
		Assert.IsTrue(ImageSlotFiles.IsInsideWithoutLinks(engine, Path.Combine(engine, "data", "a.png")), "The other files of the folder are unaffected.");
	}
}
