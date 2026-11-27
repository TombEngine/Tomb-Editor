using TombIDE.Core.Engines;

namespace TombIDE.Core.Tests.EngineUpdate;

/// <summary>
/// The matching of an update path against the entries of a package (plan step 3.6): a folder, a file, and every file of an extension, always below the <c>Engine</c> folder of the package.
/// </summary>
[TestClass]
public class UpdatePathTests
{
	[TestMethod]
	public void AFolderMatchesItselfAndEverythingBelowIt_ButNotItsNeighbours()
	{
		var path = new UpdatePath("Bin", "Engine/Bin/");

		Assert.IsTrue(path.Matches("Engine/Bin/"));
		Assert.IsTrue(path.Matches("Engine/Bin/x64/TombEngine.exe"));
		Assert.IsTrue(path.Matches("engine/bin/x86/lib.dll"), "Case does not matter");
		Assert.IsFalse(path.Matches("Engine/Binary/x.dll"));
		Assert.IsFalse(path.Matches("Engine/Scripts/Bin/x.lua"));
		Assert.IsFalse(path.Matches("Bin/x.dll"), "The entries of a package are below Engine");
	}

	[TestMethod]
	public void AFileMatchesOnlyThatFile_NotAFileOfTheSameNameInAnotherFolder()
	{
		var path = new UpdatePath("Scripts/Settings.lua", "Engine/Scripts/Settings.lua");

		Assert.IsTrue(path.Matches("Engine/Scripts/Settings.lua"));
		Assert.IsFalse(path.Matches("Engine/Scripts/Engine/PhotoMode/Settings.lua"));
		Assert.IsFalse(path.Matches("Engine/Scripts/Settings.lua.bak"));
	}

	[TestMethod]
	public void AnExtensionMatchesEveryFileOfItBelowTheEngineFolder_NotAFolderThatEndsLikeIt()
	{
		var path = new UpdatePath("*.exe", "Engine/TRX.exe");

		Assert.IsTrue(path.Matches("Engine/TRX.exe"));
		Assert.IsTrue(path.Matches("Engine/tools/Helper.EXE"));
		Assert.IsFalse(path.Matches("Engine/tools.exe/"));
		Assert.IsFalse(path.Matches("Engine/TRX.dll"));
		Assert.IsFalse(path.Matches("Other.exe"));
	}

	[TestMethod]
	public void ThePathsOfTheBuiltInEnginesMatchTheEntriesOfTheirPackages()
	{
		UpdateRules ten = EngineCatalog.BuiltIn.Get(EngineIds.Ten).Update!;

		Assert.IsTrue(ten.Paths.Any(path => path.Matches("Engine/Shaders/Bin/")));
		Assert.IsTrue(ten.Paths.Any(path => path.Matches("Engine/Scripts/Engine/Core.lua")));
		Assert.IsFalse(ten.Paths.Any(path => path.Matches("Engine/Scripts/Gameflow.lua")), "The scripts of the author are never replaced");
		Assert.IsFalse(ten.Paths.Any(path => path.Matches("Engine/Audio/x.wav")));
		CollectionAssert.AreEqual(new[] { "Shared/TEN External DLLs.zip" }, ten.ReplacingLayers.ToArray());
		CollectionAssert.AreEqual(new[] { "Shared/TEN Resources.zip" }, ten.MissingResourceLayers.ToArray());
	}
}
