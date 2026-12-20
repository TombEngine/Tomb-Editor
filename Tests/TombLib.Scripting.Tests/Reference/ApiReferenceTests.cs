using TombLib.Scripting.Reference;

namespace TombLib.Scripting.Tests.Reference;

[TestClass]
public class ApiReferenceTests
{
	private const string SoundModule =
		"-- TEN 1.7 API\r\n"
		+ "---@meta\r\n"
		+ "\r\n"
		+ "---Play an audio track.\r\n"
		+ "---@param filename string # Filename of a track.\r\n"
		+ "function Sound.PlayAudioTrack(filename) end\r\n"
		+ "\r\n"
		+ "---Stop sound effect.\r\n"
		+ "---@param soundID integer # Sound ID to stop.\r\n"
		+ "function Sound.StopSound(soundID) end\r\n";

	private string _root = string.Empty;

	[TestInitialize]
	public void CreateRoot()
	{
		_root = Path.Combine(Path.GetTempPath(), "TombLibScriptingTests", Guid.NewGuid().ToString("N"));

		Directory.CreateDirectory(_root);
	}

	[TestCleanup]
	public void DeleteRoot()
	{
		if (Directory.Exists(_root))
			Directory.Delete(_root, recursive: true);
	}

	private string Write(string relativePath, string text)
	{
		string path = Path.Combine(_root, relativePath);

		Directory.CreateDirectory(Path.GetDirectoryName(path) ?? _root);
		File.WriteAllText(path, text);

		return path;
	}

	[TestMethod]
	public void TheModules_AreTheFilesOfTheFolders_WithoutTheEntriesWhoseNameStartsWithADot()
	{
		Write(Path.Combine(".API", "Sound.lua"), SoundModule);
		Write(Path.Combine(".API", "Objects.lua"), "-- TEN 1.7 API");
		Write(Path.Combine(".API", ".tide-api.json"), "{}");
		Write(Path.Combine(".API", ".hidden", "Inside.lua"), "--");
		Write(Path.Combine(".API", "Sub", "Extra.lua"), "--");

		ApiReference reference = ApiReference.FromFolders([Path.Combine(_root, ".API"), Path.Combine(_root, "Missing")]);

		CollectionAssert.AreEqual(new[] { "Objects", "Sound", "Sub/Extra" }, reference.Modules.Select(static module => module.Name).ToArray());
	}

	[TestMethod]
	public void ANameThatTwoFoldersShare_IsWrittenWithTheNameOfItsFolder()
	{
		Write(Path.Combine("A", "Util.lua"), "--");
		Write(Path.Combine("B", "Util.lua"), "--");

		ApiReference reference = ApiReference.FromFolders([Path.Combine(_root, "A"), Path.Combine(_root, "B")]);

		CollectionAssert.AreEquivalent(new[] { "A/Util", "B/Util" }, reference.Modules.Select(static module => module.Name).ToArray());
	}

	[TestMethod]
	public void Find_TakesTheNameOrTheFileName_InAnyCase()
	{
		Write(Path.Combine(".API", "Sound.lua"), SoundModule);

		ApiReference reference = ApiReference.FromFolders([Path.Combine(_root, ".API")]);

		Assert.AreEqual("Sound", reference.Find("sound")?.Name);
		Assert.AreEqual("Sound", reference.Find("SOUND.lua")?.Name);
		Assert.IsNull(reference.Find("Flow"));
	}

	[TestMethod]
	public void Read_AnswersAPage_AndWhereTheNextOneStarts()
	{
		ApiModule module = new("Sound", Write("Sound.lua", SoundModule));

		ApiPage first = ApiReference.Read(module, 0, 4);
		ApiPage last = ApiReference.Read(module, 8, 4);

		Assert.AreEqual("-- TEN 1.7 API\n---@meta\n\n---Play an audio track.", first.Text);
		Assert.AreEqual(4, first.NextLine);
		Assert.AreEqual(11, first.TotalLines);
		Assert.AreEqual(3, last.LineCount);
		Assert.IsNull(last.NextLine, "The page reaches the end of the module.");
	}

	[TestMethod]
	public void Search_AnswersWholeDeclarations_WithTheirDocumentation_InAnyCase()
	{
		Write(Path.Combine(".API", "Sound.lua"), SoundModule);

		ApiSearchResult result = ApiReference.FromFolders([Path.Combine(_root, ".API")]).Search("stopsound", module: null, maxMatches: 10);

		Assert.AreEqual(1, result.Blocks.Count);
		Assert.AreEqual(7, result.Blocks[0].Line);
		Assert.AreEqual("---Stop sound effect.\n---@param soundID integer # Sound ID to stop.\nfunction Sound.StopSound(soundID) end", result.Blocks[0].Text);
		Assert.IsFalse(result.HasMore);
	}

	[TestMethod]
	public void Search_StopsAtTheLimit_AndSaysThatThereIsMore()
	{
		Write(Path.Combine(".API", "Sound.lua"), SoundModule);

		ApiSearchResult result = ApiReference.FromFolders([Path.Combine(_root, ".API")]).Search("function", module: null, maxMatches: 1);

		Assert.AreEqual(1, result.Blocks.Count);
		Assert.IsTrue(result.HasMore);
	}

	[TestMethod]
	public void ALongDeclaration_IsCutAtTheLimit_AndSaysHowManyLinesAreLeft()
	{
		string fields = string.Join("\n", Enumerable.Range(0, ApiReference.MaxBlockLines + 5).Select(static index => $"---@field Field{index} integer"));

		Write(Path.Combine(".API", "Objects.lua"), "---@class Moveable\n" + fields + "\nMoveable = {}\n");

		ApiBlock block = ApiReference.FromFolders([Path.Combine(_root, ".API")]).Search("Moveable", module: null, maxMatches: 1).Blocks[0];

		Assert.AreEqual(ApiReference.MaxBlockLines + 1, block.Text.Split('\n').Length);
		StringAssert.Contains(block.Text, "7 more line(s)");
	}
}
