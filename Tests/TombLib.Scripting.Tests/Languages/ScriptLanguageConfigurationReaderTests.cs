using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;

namespace TombLib.Scripting.Tests.Languages;

[TestClass]
public class ScriptLanguageConfigurationReaderTests
{
	private string _programDirectory = string.Empty;

	[TestInitialize]
	public void CreateProgramDirectory()
	{
		_programDirectory = Path.Combine(Path.GetTempPath(), "TombLibScriptingTests", Guid.NewGuid().ToString("N"));

		Directory.CreateDirectory(Path.Combine(_programDirectory, "Configs", "Fake"));
	}

	[TestCleanup]
	public void DeleteProgramDirectory()
	{
		if (Directory.Exists(_programDirectory))
			Directory.Delete(_programDirectory, recursive: true);
	}

	private string WriteConfiguration(string json)
	{
		string path = Path.Combine(_programDirectory, "Configs", "Fake", "language-configuration.json");

		File.WriteAllText(path, json);

		return path;
	}

	private ScriptLanguageConfigurationResult Read()
		=> ScriptLanguageConfigurationReader.Read(new FakeScriptLanguage().Assets, new ScriptResourceLocator(_programDirectory));

	[TestMethod]
	public void Read_FindsTheFileThatTheAssetsNameInTheConfigsArea()
	{
		WriteConfiguration("""{ "comments": { "lineComment": "#" } }""");

		ScriptLanguageConfigurationResult result = Read();

		Assert.IsTrue(result.IsLoaded);
		Assert.IsNull(result.Issue);
		Assert.AreEqual("#", result.Configuration.Comments.LineCommentDelimiter);
	}

	[TestMethod]
	public void Read_ReadsPairsCommentsAndIndentationRulesOfTheFormatOfVisualStudioCode()
	{
		WriteConfiguration("""
			{
			  // The format allows comments and trailing commas.
			  "comments": { "lineComment": "--", "blockComment": ["--[[", "]]"], },
			  "brackets": [["(", ")"]],
			  "autoClosingPairs": [{ "open": "\"", "close": "\"", "notIn": ["string", "comment"] }],
			  "indentationRules": { "increaseIndentPattern": "then$" }
			}
			""");

		var configuration = Read().Configuration;

		Assert.AreEqual("--", configuration.Comments.LineCommentDelimiter);
		Assert.AreEqual("--[[", configuration.Comments.BlockComments?.Open);
		Assert.AreEqual(1, configuration.Brackets.Count);
		Assert.AreEqual(1, configuration.AutoClosingPairs.Count);
		Assert.IsNotNull(configuration.IndentationRules?.IncreaseIndentPattern);
	}

	[TestMethod]
	public void Read_ReturnsTheDefaultConfigurationAndTheReasonWhenTheFileIsMissing()
	{
		ScriptLanguageConfigurationResult result = Read();

		Assert.IsFalse(result.IsLoaded);
		Assert.AreSame(Nickelony.CodeKit.Editor.Languages.LanguageConfiguration.Default, result.Configuration);
		StringAssert.Contains(result.Issue, "does not exist");
		StringAssert.Contains(result.Issue, "language-configuration.json");
	}

	[TestMethod]
	public void Read_ReturnsTheDefaultConfigurationAndTheReasonWhenTheFileIsNotJson()
	{
		WriteConfiguration("this is not json");

		ScriptLanguageConfigurationResult result = Read();

		Assert.IsFalse(result.IsLoaded);
		Assert.AreEqual(default, result.Configuration.Comments);
		StringAssert.Contains(result.Issue, "not valid");
	}

	[DataTestMethod]
	[DataRow("""{ "comments": 3 }""", "comments")]
	[DataRow("""{ "brackets": 3 }""", "brackets")]
	[DataRow("""{ "indentationRules": { "increaseIndentPattern": "(" } }""", "increaseIndentPattern")]
	public void Read_ReturnsTheDefaultConfigurationAndNamesTheMemberThatIsInvalid(string json, string member)
	{
		WriteConfiguration(json);

		ScriptLanguageConfigurationResult result = Read();

		Assert.IsFalse(result.IsLoaded);
		StringAssert.Contains(result.Issue, member);
	}

	[TestMethod]
	public void ReadFile_ReturnsTheReasonWhenThePathIsAFolder()
	{
		// A folder where the file should be: the result says why, and nothing escapes.
		string path = Path.Combine(_programDirectory, "Configs", "Fake", "folder.json");

		Directory.CreateDirectory(path);

		ScriptLanguageConfigurationResult result = ScriptLanguageConfigurationReader.ReadFile(path);

		Assert.IsFalse(result.IsLoaded);
		Assert.IsNotNull(result.Issue);
	}

	[TestMethod]
	public void Read_ParsesAFileOnce_AndSharesItBetweenEditors()
	{
		WriteConfiguration("""{ "comments": { "lineComment": "#" } }""");

		ScriptLanguageConfigurationResult first = Read();
		ScriptLanguageConfigurationResult second = Read();

		Assert.AreSame(first.Configuration, second.Configuration, "a window with many tabs of one language parses the file once");
	}

	[TestMethod]
	public void Read_ReadsAFileAgainWhenItChanged()
	{
		string path = WriteConfiguration("""{ "comments": { "lineComment": "#" } }""");

		Assert.AreEqual("#", Read().Configuration.Comments.LineCommentDelimiter);

		WriteConfiguration("""{ "comments": { "lineComment": "//" } }""");
		File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(5));

		Assert.AreEqual("//", Read().Configuration.Comments.LineCommentDelimiter);
	}

	[TestMethod]
	public void Read_DoesNotKeepAFileThatCouldNotBeUsed()
	{
		WriteConfiguration("{ not json");

		Assert.IsFalse(Read().IsLoaded);

		WriteConfiguration("""{ "comments": { "lineComment": "#" } }""");

		Assert.IsTrue(Read().IsLoaded, "the repaired file is read, not the earlier fault");
	}
}
