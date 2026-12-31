using System;
using System.IO;
using System.Linq;
using System.Text;
using TombLib.Scripting.IrisScript.Compilers;

namespace TombLib.Scripting.Tests;

/// <summary>
/// The set-up of NG Center before a build: the path of the virtual game engine is written into a scratch copy of <c>center_settings.bin</c> at the
/// two offsets that earlier TombIDE releases wrote, the install folders that NG Center cannot work in are refused, and a second run changes nothing.
/// </summary>
[TestClass]
public class NgCenterSetupTests
{
	private const int FileLength = NgCenterSetup.SecondPathOffset + NgCenterSetup.SecondPathFieldLength;

	private string _root = string.Empty;

	[TestInitialize]
	public void CreateScratch()
		=> _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "NgCenterSetupTests_" + Guid.NewGuid().ToString("N"))).FullName;

	[TestCleanup]
	public void DeleteScratch()
	{
		if (Directory.Exists(_root))
		{
			foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
				File.SetAttributes(file, FileAttributes.Normal);

			Directory.Delete(_root, recursive: true);
		}
	}

	// A copy of the file that ships: the path of the machine that made it at both offsets, and bytes of its own everywhere else, which must stay.
	private (IrisScriptCompilerPaths Paths, string File) CreateInstall(string name = "Install")
	{
		var paths = new IrisScriptCompilerPaths(Path.Combine(_root, name));
		string file = Path.Combine(paths.InternalNGCDirectory, NgCenterSetup.SettingsFileName);

		_ = Directory.CreateDirectory(paths.InternalNGCDirectory);

		byte[] original = [.. Enumerable.Range(0, FileLength).Select(static index => (byte)(index % 251))];

		Encoding.ASCII.GetBytes(@"D:\Programs\NG_Center_TEST\Fake_Game").CopyTo(original, NgCenterSetup.FirstPathOffset);
		Encoding.ASCII.GetBytes(@"D:\Programs\NG_Center_TEST\Fake_Game").CopyTo(original, NgCenterSetup.SecondPathOffset);
		File.WriteAllBytes(file, original);

		return (paths, file);
	}

	private static byte[] Expected(string path, int fieldLength)
	{
		byte[] field = [.. Enumerable.Repeat((byte)0x20, fieldLength)];

		Encoding.ASCII.GetBytes(path).CopyTo(field, 0);

		return field;
	}

	[TestMethod]
	public void ThePathOfTheVirtualGameEngine_IsWrittenAtBothOffsets_AndNothingElseChanges()
	{
		(IrisScriptCompilerPaths paths, string file) = CreateInstall();
		byte[] before = File.ReadAllBytes(file);

		NgCenterSetup.Apply(paths);

		byte[] after = File.ReadAllBytes(file);

		Assert.AreEqual(before.Length, after.Length);
		CollectionAssert.AreEqual(Expected(paths.VGEDirectory, NgCenterSetup.FirstPathFieldLength), after[NgCenterSetup.FirstPathOffset..(NgCenterSetup.FirstPathOffset + NgCenterSetup.FirstPathFieldLength)]);
		CollectionAssert.AreEqual(Expected(paths.VGEDirectory, NgCenterSetup.SecondPathFieldLength), after[NgCenterSetup.SecondPathOffset..(NgCenterSetup.SecondPathOffset + NgCenterSetup.SecondPathFieldLength)]);
		CollectionAssert.AreEqual(before[..NgCenterSetup.FirstPathOffset], after[..NgCenterSetup.FirstPathOffset], "The four bytes before the first path.");
		CollectionAssert.AreEqual(
			before[(NgCenterSetup.FirstPathOffset + NgCenterSetup.FirstPathFieldLength)..NgCenterSetup.SecondPathOffset],
			after[(NgCenterSetup.FirstPathOffset + NgCenterSetup.FirstPathFieldLength)..NgCenterSetup.SecondPathOffset],
			"The bytes between the two paths.");
	}

	[TestMethod]
	public void ASecondRunChangesNothing_AndNeedsNoWriteAccess()
	{
		(IrisScriptCompilerPaths paths, string file) = CreateInstall();

		NgCenterSetup.Apply(paths);

		byte[] first = File.ReadAllBytes(file);

		File.SetAttributes(file, FileAttributes.ReadOnly);
		NgCenterSetup.Apply(paths);

		CollectionAssert.AreEqual(first, File.ReadAllBytes(file));
	}

	[TestMethod]
	public void ASettingsFileThatIsNotThere_IsABuildErrorNamingTheFile_NotAStubThatNgCenterCannotRead()
	{
		var paths = new IrisScriptCompilerPaths(Path.Combine(_root, "Fresh"));
		string file = Path.Combine(paths.InternalNGCDirectory, NgCenterSetup.SettingsFileName);

		_ = Directory.CreateDirectory(paths.InternalNGCDirectory);

		NgCenterSetupException exception = Assert.ThrowsException<NgCenterSetupException>(() => NgCenterSetup.Apply(paths));

		Assert.AreEqual(NgCenterSetupProblem.SettingsMissing, exception.Problem);
		Assert.AreEqual(file, exception.Detail);
		StringAssert.Contains(exception.Message, file);
		Assert.IsFalse(File.Exists(file), "Nothing is made up.");
	}

	[TestMethod]
	public void AFolderThatCannotBeWrittenTo_IsABuildErrorNamingTheFolder()
	{
		(IrisScriptCompilerPaths paths, string file) = CreateInstall();

		File.SetAttributes(file, FileAttributes.ReadOnly);

		NgCenterSetupException exception = Assert.ThrowsException<NgCenterSetupException>(() => NgCenterSetup.Apply(paths));

		Assert.AreEqual(NgCenterSetupProblem.NotWritable, exception.Problem);
		Assert.AreEqual(paths.InternalNGCDirectory, exception.Detail);
		StringAssert.Contains(exception.Message, paths.InternalNGCDirectory);
		StringAssert.Contains(exception.Message, "Program Files");
		Assert.IsInstanceOfType(exception.InnerException, typeof(UnauthorizedAccessException));
	}

	[TestMethod]
	public void TheProblemsCarryWhatAHostNeedsToSayThemInItsOwnLanguage()
	{
		(IrisScriptCompilerPaths paths, _) = CreateInstall(new string('a', 120) + "\\" + new string('b', 120));

		NgCenterSetupException tooLong = Assert.ThrowsException<NgCenterSetupException>(() => NgCenterSetup.Apply(paths));

		Assert.AreEqual(NgCenterSetupProblem.PathTooLong, tooLong.Problem);
		Assert.AreEqual(paths.ProgramDirectory, tooLong.Detail);
		Assert.AreEqual(NgCenterSetup.MaxPathLength - (paths.VGEDirectory.Length - paths.ProgramDirectory.Length), tooLong.Limit);

		(IrisScriptCompilerPaths nonAscii, _) = CreateInstall("Caf\u00e9");

		Assert.AreEqual(NgCenterSetupProblem.NonAsciiPath, Assert.ThrowsException<NgCenterSetupException>(() => NgCenterSetup.Apply(nonAscii)).Problem);
	}

	[TestMethod]
	[DataRow("Caf\u00e9")]
	[DataRow("Smile\u263a")]
	public void ANonAsciiPath_IsRefused_AndTheFileIsLeftAsItWas(string folderName)
	{
		(IrisScriptCompilerPaths paths, string file) = CreateInstall(folderName);
		byte[] before = File.ReadAllBytes(file);

		NgCenterSetupException exception = Assert.ThrowsException<NgCenterSetupException>(() => NgCenterSetup.Apply(paths));

		StringAssert.Contains(exception.Message, "non-ASCII");
		CollectionAssert.AreEqual(before, File.ReadAllBytes(file));
	}

	[TestMethod]
	public void APathThatIsTooLongForNgCenter_IsRefused_AndTheFileIsLeftAsItWas()
	{
		(IrisScriptCompilerPaths paths, string file) = CreateInstall(new string('a', 120) + "\\" + new string('b', 120));
		byte[] before = File.ReadAllBytes(file);

		Assert.IsTrue(paths.VGEDirectory.Length > NgCenterSetup.MaxPathLength);

		NgCenterSetupException exception = Assert.ThrowsException<NgCenterSetupException>(() => NgCenterSetup.Apply(paths));

		StringAssert.Contains(exception.Message, "too long");
		CollectionAssert.AreEqual(before, File.ReadAllBytes(file));
	}

	[TestMethod]
	public void APathOfExactlyTheLongestLength_IsAccepted()
	{
		string baseFolder = Path.Combine(_root, "L");
		int pad = NgCenterSetup.MaxPathLength - new IrisScriptCompilerPaths(baseFolder).VGEDirectory.Length;

		// One long name below the root brings the path of the engine to 255 characters.
		(IrisScriptCompilerPaths paths, _) = CreateInstall("L" + new string('x', pad));

		Assert.AreEqual(NgCenterSetup.MaxPathLength, paths.VGEDirectory.Length);

		NgCenterSetup.Apply(paths);
	}
}
