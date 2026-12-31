using System.Text.Json;
using System.Text.Json.Nodes;
using Json.Schema;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Fixtures;

namespace TombIDE.Core.Tests.Projects;

/// <summary>
/// The JSON Schema that ships with Core and the reader must agree on every file: what the reader accepts the schema accepts, and what the schema accepts the reader
/// accepts. The table is the contract; each row also says what the answer is.
/// </summary>
[TestClass]
public class SchemaReaderParityTests
{
	private static readonly ProjectFileReader s_reader = new(EngineCatalog.BuiltIn);
	private static readonly JsonSchema s_schema = JsonSchema.FromText(TrprojFormat.ReadSchema());

	public static IEnumerable<object[]> Cases
		=> s_cases.Select(static row => new object[] { row.Description, row.Json, row.IsValid });

	// Each row is a file. Json() writes a valid file; a parameter that is null leaves the member out, any other value is the JSON text of the member. Quotes are single so that
	// the rows are short; they become double quotes.
	private static readonly (string Description, string Json, bool IsValid)[] s_cases =
	[
		// Valid files.
		("the smallest valid file", Json(), true),
		("every optional member", Json(extra: "'scriptFolder': 'Script', 'pluginsFolder': 'Plugins'", levels: "[ { 'name': 'A', 'folder': 'Levels/A', 'startupFile': 'A.prj2' } ]"), true),
		("a script folder that is null", Json(extra: "'scriptFolder': null"), true),
		("a plugins folder that is null", Json(extra: "'pluginsFolder': null"), true),
		("a startup file that is null", Json(levels: "[ { 'name': 'A', 'folder': 'L', 'startupFile': null } ]"), true),
		("a level folder outside of the project", Json(levels: "[ { 'name': 'A', 'folder': 'D:/Elsewhere/A' }, { 'name': 'B', 'folder': '//server/share/B' } ]"), true),
		("paths that climb out of the project folder", Json(levelsFolder: "'../Levels'"), true),
		("the project folder as the levels folder", Json(levelsFolder: "'.'"), true),
		("two languages", Json(languages: "[ 'English', 'German' ]"), true),
		("a default language that is not in the list", Json(defaultLanguage: "'French'"), true),
		("a name with letters of other scripts", Json(name: "'\\u00C9t\\u00E9 \\u65E5\\u672C'"), true),
		("a language that only differs in case", Json(languages: "[ 'English', 'english' ]"), true),
		("every engine", Json(engine: "'tomb3'"), true),
		("a level without a startup file", Json(levels: "[ { 'name': 'A', 'folder': 'L' } ]"), true),

		("extension data that is null", Json(extra: "'extensionData': null"), true),
		("extension data of two extensions", Json(extra: "'extensionData': [ { 'id': 'a.b', 'name': 'A', 'version': 1, 'data': 'AQI=' }, { 'id': 'c.d', 'name': '', 'version': -5, 'data': '' } ]"), true),
		("a version of extension data that is written with a fraction", Json(extra: "'extensionData': [ { 'id': 'a.b', 'name': 'A', 'version': 1.0, 'data': '' } ]"), true),
		("extension data that somebody changed by hand", Json(extra: "'extensionData': [ { 'id': 'a.b', 'name': 'A', 'version': 1, 'data': '?' } ]"), true),

		// The data of extensions.
		("extension data without a version", Json(extra: "'extensionData': [ { 'id': 'a.b', 'name': 'A', 'data': '' } ]"), false),
		("extension data with a version that is not a whole number", Json(extra: "'extensionData': [ { 'id': 'a.b', 'name': 'A', 'version': 1.5, 'data': '' } ]"), false),
		("extension data with a version that is too large", Json(extra: "'extensionData': [ { 'id': 'a.b', 'name': 'A', 'version': 2147483648, 'data': '' } ]"), false),
		("extension data with an id that is null", Json(extra: "'extensionData': [ { 'id': null, 'name': 'A', 'version': 1, 'data': '' } ]"), false),
		("extension data with a member that is not known", Json(extra: "'extensionData': [ { 'id': 'a.b', 'name': 'A', 'version': 1, 'data': '', 'size': 0 } ]"), false),
		("extension data that is an object", Json(extra: "'extensionData': {}"), false),

		// The format version.
		("no format version", Json(formatVersion: null), false),
		("a newer format version", Json(formatVersion: "4"), false),
		("the format version of the XML files", Json(formatVersion: "1"), false),
		("the format version that was never released", Json(formatVersion: "2"), false),
		("a format version that is text", Json(formatVersion: "'3'"), false),
		("a format version that is not a whole number", Json(formatVersion: "3.5"), false),
		("a format version that is null", Json(formatVersion: "null"), false),
		("a format version that is written with a fraction", Json(formatVersion: "3.0"), true),

		// Required members.
		("no name", Json(name: null), false),
		("no engine", Json(engine: null), false),
		("no levels folder", Json(levelsFolder: null), false),
		("no default language", Json(defaultLanguage: null), false),
		("no languages", Json(languages: null), false),
		("no levels", Json(levels: null), false),
		("a name that is null", Json(name: "null"), false),
		("an engine that is null", Json(engine: "null"), false),
		("a levels folder that is null", Json(levelsFolder: "null"), false),
		("a default language that is null", Json(defaultLanguage: "null"), false),
		("languages that are null", Json(languages: "null"), false),
		("levels that are null", Json(levels: "null"), false),

		// Types.
		("a name that is a number", Json(name: "5"), false),
		("an engine that is a list", Json(engine: "[]"), false),
		("languages that are text", Json(languages: "'English'"), false),
		("levels that are an object", Json(levels: "{}"), false),
		("a levels folder that is a number", Json(levelsFolder: "1"), false),
		("a script folder that is a number", Json(extra: "'scriptFolder': 1"), false),

		// The engine.
		("an engine that is not known", Json(engine: "'tomb1main'"), false),
		("an engine in capitals", Json(engine: "'TEN'"), false),
		("an engine that is empty", Json(engine: "''"), false),

		// Members that the format does not have.
		("a member that is not known", Json(extra: "'colour': 'red'"), false),
		("the launch file of an older draft", Json(extra: "'launchFile': 'PLAY.exe'"), false),
		("a member that only differs in case", Json(extra: "'Colour': 1"), false),
		("a level with a member that is not known", Json(levels: "[ { 'name': 'A', 'folder': 'L', 'colour': 1 } ]"), false),

		// Names and text.
		("a name that is empty", Json(name: "''"), false),
		("a name of blanks", Json(name: "'   '"), false),
		("a name of a tab", Json(name: "'\\t'"), false),
		("a name of a no-break space", Json(name: "'\\u00A0'"), false),
		("a name of an ideographic space", Json(name: "'\\u3000'"), false),
		("a default language that is blank", Json(defaultLanguage: "' '"), false),
		("a language that is blank", Json(languages: "[ 'English', ' ' ]"), false),
		("a language that is null", Json(languages: "[ null ]"), false),
		("no languages in the list", Json(languages: "[]"), false),
		("a language twice", Json(languages: "[ 'English', 'English' ]"), false),

		// Paths.
		("a levels folder that is empty", Json(levelsFolder: "''"), false),
		("a levels folder that is blank", Json(levelsFolder: "' '"), false),
		("a levels folder with a backslash", Json(levelsFolder: @"'Levels\\Sub'"), false),
		("a script folder that is blank", Json(extra: "'scriptFolder': ' '"), false),
		("a script folder with a backslash", Json(extra: @"'scriptFolder': 'Custom\\Script'"), false),
		("a plugins folder that is empty", Json(extra: "'pluginsFolder': ''"), false),
		("a plugins folder with a backslash", Json(extra: @"'pluginsFolder': 'Plugins\\Extra'"), false),
		("an absolute path with backslashes", Json(levelsFolder: @"'D:\\Levels'"), false),

		// Levels.
		("a level without a name", Json(levels: "[ { 'folder': 'L' } ]"), false),
		("a level without a folder", Json(levels: "[ { 'name': 'A' } ]"), false),
		("a level that is null", Json(levels: "[ null ]"), false),
		("a level that is a text", Json(levels: "[ 'A' ]"), false),
		("a level name that is blank", Json(levels: "[ { 'name': ' ', 'folder': 'L' } ]"), false),
		("a level name that is null", Json(levels: "[ { 'name': null, 'folder': 'L' } ]"), false),
		("a level folder that is blank", Json(levels: "[ { 'name': 'A', 'folder': ' ' } ]"), false),
		("a level folder that is null", Json(levels: "[ { 'name': 'A', 'folder': null } ]"), false),
		("a level folder with a backslash", Json(levels: @"[ { 'name': 'A', 'folder': 'Levels\\A' } ]"), false),
		("a startup file that is empty", Json(levels: "[ { 'name': 'A', 'folder': 'L', 'startupFile': '' } ]"), false),
		("a startup file that is blank", Json(levels: "[ { 'name': 'A', 'folder': 'L', 'startupFile': ' ' } ]"), false),
		("a startup file with a slash", Json(levels: "[ { 'name': 'A', 'folder': 'L', 'startupFile': 'sub/a.prj2' } ]"), false),
		("a startup file with a backslash", Json(levels: @"[ { 'name': 'A', 'folder': 'L', 'startupFile': 'sub\\a.prj2' } ]"), false),
		("a startup file that is a number", Json(levels: "[ { 'name': 'A', 'folder': 'L', 'startupFile': 1 } ]"), false),

		// What is not a document of the format at all.
		("a list", "[ 3 ]", false),
		("text", "\"3\"", false),
		("nothing", string.Empty, false),
		("an empty object", "{}", false),
		("a trailing comma", Json().Replace("\"levels\": []", "\"levels\": [],", StringComparison.Ordinal), false),
		("text after the document", Json() + " trailing", false)
	];

	[TestMethod]
	[DynamicData(nameof(Cases))]
	public void TheSchemaAndTheReaderGiveTheSameAnswer(string description, string json, bool expected)
	{
		using var workspace = new FixtureWorkspace();
		string path = workspace.PathOf("Name.trproj");

		File.WriteAllText(path, json);

		bool schemaAccepts = SchemaAccepts(json);
		bool readerAccepts = ReaderAccepts(path);

		Assert.AreEqual(expected, readerAccepts, "The reader: " + description);
		Assert.AreEqual(expected, schemaAccepts, "The schema: " + description);
	}

	[TestMethod]
	public void EveryRowOfTheTableIsAFileOnItsOwn()
	{
		// A table in which two rows are the same file checks less than it says.
		Assert.AreEqual(s_cases.Length, s_cases.Select(static row => row.Json).Distinct(StringComparer.Ordinal).Count());
		Assert.IsTrue(s_cases.Count(static row => row.IsValid) >= 10);
		Assert.IsTrue(s_cases.Count(static row => !row.IsValid) >= 60);
	}

	private static string Json(
		string? formatVersion = "3",
		string? name = "'X'",
		string? engine = "'ten'",
		string? levelsFolder = "'Levels'",
		string? defaultLanguage = "'English'",
		string? languages = "[ 'English' ]",
		string? levels = "[]",
		string extra = "")
	{
		var members = new List<string>();

		void Add(string key, string? value)
		{
			if (value is not null)
				members.Add("'" + key + "': " + value);
		}

		Add("formatVersion", formatVersion);
		Add("name", name);
		Add("engine", engine);
		Add("levelsFolder", levelsFolder);
		Add("defaultLanguage", defaultLanguage);
		Add("languages", languages);
		Add("levels", levels);

		if (extra.Length > 0)
			members.Add(extra);

		return ("{ " + string.Join(", ", members) + " }").Replace("'", "\"", StringComparison.Ordinal);
	}

	private static bool SchemaAccepts(string json)
	{
		JsonNode? node;

		try
		{
			node = JsonNode.Parse(json);
		}
		catch (JsonException)
		{
			return false;
		}

		return s_schema.Evaluate(node, new EvaluationOptions { OutputFormat = OutputFormat.List }).IsValid;
	}

	private static bool ReaderAccepts(string path)
	{
		try
		{
			_ = s_reader.Read(path);

			return true;
		}
		catch (ProjectFileException)
		{
			return false;
		}
	}
}
