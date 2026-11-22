using Nickelony.CodeKit.Text;
using TombLib.Scripting.Lua.Documents;

namespace TombLib.Scripting.Tests;

[TestClass]
public class TombEngineFunctionNameExtractorTests
{
	private static readonly string s_script = Path.GetFullPath(@"C:\Project\Level.lua");

	private readonly TombEngineFunctionNameExtractor _extractor = new();

	private static Func<string, ITextSnapshot?> Files(params (string Path, string Text)[] files)
		=> path => files.Any(file => string.Equals(Path.GetFullPath(file.Path), path, StringComparison.OrdinalIgnoreCase))
			? new StringTextSnapshot(files.First(file => string.Equals(Path.GetFullPath(file.Path), path, StringComparison.OrdinalIgnoreCase)).Text)
			: null;

	private IReadOnlyList<string> Extract(string script, params (string Path, string Text)[] others)
		=> _extractor.GetFunctionNames(s_script, Files([(s_script, script), .. others]));

	[TestMethod]
	public void AssignedAndDeclaredFunctions_AreListedInOrderOfAppearance()
	{
		IReadOnlyList<string> names = Extract(
			"LevelFuncs.OpenDoor = function() end\r\n"
			+ "function LevelFuncs.CloseDoor(item)\r\n"
			+ "end\r\n"
			+ "LevelFuncs.Engine.Node.Spawn = function() end\r\n");

		CollectionAssert.AreEqual(new[] { "OpenDoor", "CloseDoor", "Engine.Node.Spawn" }, names.ToArray());
	}

	[TestMethod]
	public void EngineCallbacksAndInternalNames_AreNotListed()
	{
		IReadOnlyList<string> names = Extract(
			"LevelFuncs.OnStart = function() end\r\n"
			+ "LevelFuncs.OnLoop = function() end\r\n"
			+ "LevelFuncs.__hidden = function() end\r\n"
			+ "LevelFuncs.Visible = function() end\r\n");

		CollectionAssert.AreEqual(new[] { "Visible" }, names.ToArray());
	}

	[TestMethod]
	public void NameThatMerelyContainsACallbackName_IsListed()
		=> CollectionAssert.AreEqual(new[] { "OnEndBoss", "OnStartTimer" }, Extract("LevelFuncs.OnEndBoss = function() end\r\nLevelFuncs.OnStartTimer = function() end\r\n").ToArray());

	[TestMethod]
	public void DuplicateNames_AreListedOnce()
		=> CollectionAssert.AreEqual(new[] { "Twice" }, Extract("LevelFuncs.Twice = function() end\r\nLevelFuncs.Twice = function() end\r\n").ToArray());

	[TestMethod]
	public void CommentedOutCode_DeclaresNothing()
	{
		IReadOnlyList<string> names = Extract(
			"-- LevelFuncs.Old = function() end\r\n"
			+ "LevelFuncs.Kept = function() end -- LevelFuncs.Trailing = 1\r\n"
			+ "--[[\r\n"
			+ "LevelFuncs.InBlock = function() end\r\n"
			+ "]]\r\n"
			+ "local text = [[\r\n"
			+ "LevelFuncs.InString = function() end\r\n"
			+ "]]\r\n"
			+ "LevelFuncs.After = function() end\r\n");

		CollectionAssert.AreEqual(new[] { "Kept", "After" }, names.ToArray());
	}

	[TestMethod]
	public void ComparisonIsNotADeclaration()
		=> Assert.AreEqual(0, Extract("if LevelFuncs.Check == nil then end\r\n").Count);

	[TestMethod]
	public void RequiredFiles_AreReadAtTheLineOfTheRequire()
	{
		IReadOnlyList<string> names = Extract(
			"LevelFuncs.First = function() end\r\n"
			+ "require(\"Helpers.Doors\")\r\n"
			+ "require 'Extra'\r\n"
			+ "LevelFuncs.Last = function() end\r\n",
			(@"C:\Project\Helpers\Doors.lua", "LevelFuncs.Door = function() end\r\nrequire(\"Deep\")\r\n"),
			(@"C:\Project\Helpers\Deep.lua", "LevelFuncs.Deep = function() end\r\n"),
			(@"C:\Project\Extra.lua", "LevelFuncs.Extra = function() end\r\n"));

		CollectionAssert.AreEqual(new[] { "First", "Door", "Deep", "Extra", "Last" }, names.ToArray());
	}

	[TestMethod]
	public void CircularRequires_EndAndMissingFilesAreSkipped()
	{
		IReadOnlyList<string> names = Extract(
			"require(\"A\")\r\nrequire(\"Missing\")\r\nLevelFuncs.Main = function() end\r\n",
			(@"C:\Project\A.lua", "require(\"Level\")\r\nrequire(\"A\")\r\nLevelFuncs.FromA = function() end\r\n"));

		CollectionAssert.AreEqual(new[] { "FromA", "Main" }, names.ToArray());
	}

	[TestMethod]
	public void MissingScript_HasNoFunctions()
		=> Assert.AreEqual(0, _extractor.GetFunctionNames(s_script, _ => null).Count);

	[TestMethod]
	public void FilesOnDisk_AreReadWhenNoReaderIsGiven()
	{
		string folder = Path.Combine(Path.GetTempPath(), "FunctionNames-" + Guid.NewGuid().ToString("N"));

		Directory.CreateDirectory(folder);

		try
		{
			File.WriteAllText(Path.Combine(folder, "Level.lua"), "LevelFuncs.Disk = function() end\r\nrequire(\"Other\")\r\n");
			File.WriteAllText(Path.Combine(folder, "Other.lua"), "LevelFuncs.OtherDisk = function() end\r\n");

			CollectionAssert.AreEqual(new[] { "Disk", "OtherDisk" }, _extractor.GetFunctionNames(Path.Combine(folder, "Level.lua")).ToArray());
			Assert.AreEqual(0, _extractor.GetFunctionNames(Path.Combine(folder, "None.lua")).Count);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}
}
