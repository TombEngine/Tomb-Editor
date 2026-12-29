using System.Text.Json.Nodes;
using Json.Schema;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;
using TombIDE.Core.Tests.Architecture;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Projects;

/// <summary>
/// The JSON <c>.trproj</c>: the format, the schema file, the source-generated serializer, the atomic save, and the format version rules.
/// </summary>
[TestClass]
public class TrprojJsonTests
{
	private static readonly ProjectFileReader s_reader = new(EngineCatalog.BuiltIn);
	private static readonly JsonSchema s_schema = JsonSchema.FromText(TrprojFormat.ReadSchema());
	private static readonly Dictionary<string, ProjectSummary> s_summaries = ExpectedResults.Load<Dictionary<string, ProjectSummary>>("trproj-v1.json");

	public static IEnumerable<object[]> ScenarioKeys
		=> s_summaries.Keys.Select(static key => new object[] { key });

	[TestMethod]
	public void AProjectIsWrittenAsIndentedJsonWithTheFormatVersionFirst()
	{
		var document = new ProjectDocument
		{
			Name = "Salt Marsh",
			Engine = EngineIds.Trng,
			ScriptFolder = "Script",
			PluginsFolder = "Plugins",
			Levels = [new("Moss Garden", "Levels/Moss Garden", "Moss Garden.prj2"), new("Harbor Vault", "D:/Maps/Harbor Vault", null)]
		};

		string[] lines =
		[
			"{",
			"  \"formatVersion\": 3,",
			"  \"name\": \"Salt Marsh\",",
			"  \"engine\": \"trng\",",
			"  \"levelsFolder\": \"Levels\",",
			"  \"scriptFolder\": \"Script\",",
			"  \"pluginsFolder\": \"Plugins\",",
			"  \"defaultLanguage\": \"English\",",
			"  \"languages\": [",
			"    \"English\"",
			"  ],",
			"  \"levels\": [",
			"    {",
			"      \"name\": \"Moss Garden\",",
			"      \"folder\": \"Levels/Moss Garden\",",
			"      \"startupFile\": \"Moss Garden.prj2\"",
			"    },",
			"    {",
			"      \"name\": \"Harbor Vault\",",
			"      \"folder\": \"D:/Maps/Harbor Vault\"",
			"    }",
			"  ]",
			"}"
		];

		string expected = string.Join("\n", lines);

		Assert.AreEqual(expected.ReplaceLineEndings("\n"), ProjectFileWriter.ToJson(document).ReplaceLineEndings("\n"));
	}

	[TestMethod]
	public void NothingIsWrittenForAValueThatIsNotSet()
	{
		string json = ProjectFileWriter.ToJson(new ProjectDocument { Name = "Plain", Engine = EngineIds.Ten });

		Assert.IsFalse(json.Contains("scriptFolder", StringComparison.Ordinal));
		Assert.IsFalse(json.Contains("pluginsFolder", StringComparison.Ordinal));
		Assert.IsFalse(json.Contains("null", StringComparison.Ordinal));
		Assert.IsTrue(IsValid(json));
	}

	[TestMethod]
	public async Task WhatExtensionsKeepComesBackAsItWas_AndAProjectWithoutItHasTheFileOfBefore()
	{
		using var workspace = new FixtureWorkspace();
		string path = workspace.PathOf("Name.trproj");
		var plain = new ProjectDocument { Name = "Plain", Engine = EngineIds.Ten };
		var broken = new ProjectExtensionData("test.checks", "Checks", 9, "by hand");
		ProjectDocument document = plain
			.WithExtensionData("test.build", ProjectExtensionData.FromBytes("test.build", "Build Step", 2, [0, 255, 7]))
			.WithExtensionData("test.checks", broken);

		await new ProjectFileWriter().WriteAsync(path, document);

		ProjectDocument read = s_reader.Read(path).Document;

		Assert.AreEqual(document, read);
		Assert.IsTrue(IsValid(await File.ReadAllTextAsync(path)));
		CollectionAssert.AreEqual(new byte[] { 0, 255, 7 }, read.ExtensionData.Single(static data => data.IsOf("TEST.Build")).GetBytes());
		Assert.IsNull(read.ExtensionData[1].GetBytes());

		ProjectDocument changed = read.WithExtensionData("Test.BUILD", ProjectExtensionData.FromBytes("Test.BUILD", "Build Step", 3, []));

		CollectionAssert.AreEqual(new[] { "Test.BUILD", "test.checks" }, changed.ExtensionData.Select(static data => data.Id).ToArray(), "The data keeps its place.");
		Assert.AreSame(broken, document.WithExtensionData("test.build", null).ExtensionData.Single());

		ProjectDocument emptied = changed.WithExtensionData("test.build", null).WithExtensionData("test.checks", null);

		Assert.AreEqual(plain, emptied);
		Assert.AreNotEqual(plain, changed);
		Assert.AreEqual(ProjectFileWriter.ToJson(plain), ProjectFileWriter.ToJson(emptied));
	}

	[TestMethod]
	[DynamicData(nameof(ScenarioKeys))]
	public async Task AProjectOfAFixtureIsWrittenReadBackEqualAndValidAgainstTheSchema(string key)
	{
		using var workspace = new FixtureWorkspace();
		FixtureProject fixture = Scenarios.Create(workspace, key);
		ProjectDocument document = Documents.From(fixture);
		string path = fixture.Absolute("Fixture Project.trproj");

		await new ProjectFileWriter().WriteAsync(path, document);

		string json = await File.ReadAllTextAsync(path);

		Assert.IsTrue(IsValid(json), key + ": " + json);

		ProjectFileContent read = s_reader.Read(path);

		Assert.AreEqual(document, read.Document);
		Assert.AreEqual(ProjectFileFormat.Json, read.Format);
		Assert.AreEqual(TrprojFormat.CurrentVersion, read.FormatVersion);
	}

	[TestMethod]
	public async Task TheFileIsUtf8WithoutAByteOrderMarkAndHasNoTemporaryFilesLeftBeside()
	{
		using var workspace = new FixtureWorkspace();
		string path = workspace.PathOf("Name.trproj");

		await new ProjectFileWriter().WriteAsync(path, new ProjectDocument { Name = "Caf\u00E9 Sol", Engine = EngineIds.Ten });

		byte[] bytes = await File.ReadAllBytesAsync(path);

		Assert.AreEqual((byte)'{', bytes[0]);
		Assert.AreEqual("Caf\u00E9 Sol", s_reader.Read(path).Document.Name);
		CollectionAssert.AreEqual(new[] { "Name.trproj" }, Directory.GetFileSystemEntries(workspace.Root).Select(Path.GetFileName).ToArray());
	}

	[TestMethod]
	public async Task WritingReplacesTheFileThatIsThere()
	{
		using var workspace = new FixtureWorkspace();
		string path = workspace.PathOf("Name.trproj");
		var writer = new ProjectFileWriter();

		await writer.WriteAsync(path, new ProjectDocument { Name = "First", Engine = EngineIds.Ten });
		await writer.WriteAsync(path, new ProjectDocument { Name = "Second", Engine = EngineIds.Trle });

		ProjectDocument read = s_reader.Read(path).Document;

		Assert.AreEqual("Second", read.Name);
		Assert.AreEqual(EngineIds.Trle, read.Engine);
		Assert.AreEqual(1, Directory.GetFileSystemEntries(workspace.Root).Length);
	}

	[TestMethod]
	public async Task AFailedWriteLeavesTheOldFileUntouchedAndSaysWhy()
	{
		using var workspace = new FixtureWorkspace();
		string path = workspace.PathOf("Name.trproj");
		var writer = new ProjectFileWriter();

		await writer.WriteAsync(path, new ProjectDocument { Name = "Old", Engine = EngineIds.Ten });

		string before = await File.ReadAllTextAsync(path);
		using var cancelled = new CancellationTokenSource();

		await cancelled.CancelAsync();

		_ = await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => writer.WriteAsync(path, new ProjectDocument { Name = "New", Engine = EngineIds.Ten }, cancelled.Token));

		Assert.AreEqual(before, await File.ReadAllTextAsync(path));
		Assert.AreEqual(1, Directory.GetFileSystemEntries(workspace.Root).Length, "No staged file is left behind");

		// The folder must exist: the writer does not create it, so a project whose folder is gone is reported, not recreated.
		ProjectFileException missing = await Assert.ThrowsExceptionAsync<ProjectFileException>(() => writer.WriteAsync(workspace.PathOf("Gone/Name.trproj"), new ProjectDocument { Name = "New", Engine = EngineIds.Ten }));

		Assert.AreEqual(ProjectFileProblem.WriteFailed, missing.Problem);
		Assert.IsFalse(Directory.Exists(workspace.PathOf("Gone")));
	}

	[TestMethod]
	public void ReadingNeverWritesToDisk()
	{
		using var workspace = new FixtureWorkspace();
		string path = workspace.PathOf("Name.trproj");

		File.WriteAllText(path, ProjectFileWriter.ToJson(new ProjectDocument { Name = "Read Only", Engine = EngineIds.Ten, Levels = [new("A", "Levels/A", null)] }));

		string[] before = Scenarios.Snapshot(workspace.Root);

		_ = s_reader.Read(path);

		CollectionAssert.AreEqual(before, Scenarios.Snapshot(workspace.Root));
		Assert.IsFalse(Directory.Exists(workspace.PathOf("Levels")));
	}

	[TestMethod]
	[DataRow(4)]
	[DataRow(10)]
	public void AFileOfANewerFormatVersionIsRejectedWithAClearError(int version)
	{
		using var workspace = new FixtureWorkspace();
		string path = WriteFile(workspace, "{ \"formatVersion\": " + version + ", \"name\": \"X\", \"engine\": \"ten\", \"somethingNew\": [1, 2, 3] }");

		ProjectFileException exception = Assert.ThrowsException<ProjectFileException>(() => s_reader.Read(path));

		Assert.AreEqual(ProjectFileProblem.UnsupportedFormatVersion, exception.Problem, "A newer file with members that are not known is a newer file, not an invalid one");
		Assert.AreEqual(version, exception.FormatVersion);
		Assert.AreEqual(path, exception.Path);
		StringAssert.Contains(exception.Message, "newer version");
		StringAssert.Contains(exception.Message, "format version " + version);
		StringAssert.Contains(exception.Message, "format version 3");
	}

	[TestMethod]
	[DataRow(1)]
	[DataRow(2)]
	[DataRow(0)]
	public void AJsonFileOfAFormatVersionThatWasNeverReleasedIsRejected(int version)
	{
		using var workspace = new FixtureWorkspace();
		string path = WriteFile(workspace, "{ \"formatVersion\": " + version + ", \"name\": \"X\", \"engine\": \"ten\" }");

		ProjectFileException exception = Assert.ThrowsException<ProjectFileException>(() => s_reader.Read(path));

		Assert.AreEqual(ProjectFileProblem.UnsupportedFormatVersion, exception.Problem);
		Assert.AreEqual(version, exception.FormatVersion);
		StringAssert.Contains(exception.Message, "never released");
	}

	[TestMethod]
	[DataRow("", "an empty file")]
	[DataRow("   \r\n  ", "blank")]
	[DataRow("{ \"name\": \"X\", \"engine\": \"ten\" }", "no format version")]
	[DataRow("{ \"formatVersion\": \"3\", \"name\": \"X\", \"engine\": \"ten\" }", "a format version that is text")]
	[DataRow("{ \"formatVersion\": 3.5, \"name\": \"X\", \"engine\": \"ten\" }", "a format version that is not a whole number")]
	[DataRow("[ 3 ]", "an array")]
	[DataRow("not json at all", "text")]
	[DataRow("{ \"formatVersion\": 3, \"name\": \"X\" }", "no engine")]
	[DataRow("{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"colour\": \"red\" }", "a member that the format does not have")]
	[DataRow("{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"launchFile\": \"PLAY.exe\", \"levels\": [] }", "a launch file, which format 3 does not have")]
	[DataRow("{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levels\": [ { \"name\": \"A\" } ] }", "a level without a folder")]
	[DataRow("{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"languages\": [] }", "no languages")]
	[DataRow("{ \"formatVersion\": 3, \"name\": \" \", \"engine\": \"ten\" }", "a blank name")]
	[DataRow("{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \" \" }", "a blank path")]
	[DataRow("{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": null }", "levels that are null")]
	[DataRow("{ \"formatVersion\": 3, \"name\": null, \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": [] }", "a name that is null")]
	[DataRow("{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ null ], \"levels\": [] }", "a language that is null")]
	[DataRow("{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [], \"levels\": [] }", "no languages in the list")]
	[DataRow("{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": [ null ] }", "a level that is null")]
	[DataRow("{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\" } trailing", "text after the document")]
	public void AFileThatIsNotAProjectFileIsRejectedAsInvalid(string text, string why)
	{
		using var workspace = new FixtureWorkspace();
		string path = WriteFile(workspace, text);

		ProjectFileException exception = Assert.ThrowsException<ProjectFileException>(() => s_reader.Read(path), why);

		Assert.AreEqual(ProjectFileProblem.InvalidContent, exception.Problem, why);
		StringAssert.Contains(exception.Message, "Name.trproj");
	}

	[TestMethod]
	public void AProjectOfAnEngineThatIsNotKnownIsRejected()
	{
		using var workspace = new FixtureWorkspace();
		string path = WriteFile(workspace, "{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"tomb1main\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": [] }");

		ProjectFileException exception = Assert.ThrowsException<ProjectFileException>(() => s_reader.Read(path));

		Assert.AreEqual(ProjectFileProblem.UnknownEngine, exception.Problem);
		StringAssert.Contains(exception.Message, "tomb1main");
	}

	[TestMethod]
	public void AMissingFileIsUnreadable()
	{
		using var workspace = new FixtureWorkspace();

		ProjectFileException exception = Assert.ThrowsException<ProjectFileException>(() => s_reader.Read(workspace.PathOf("Gone.trproj")));

		Assert.AreEqual(ProjectFileProblem.Unreadable, exception.Problem);
		Assert.IsInstanceOfType(exception.InnerException, typeof(IOException));
	}

	[TestMethod]
	public void TheSchemaAcceptsTheFilesOfEveryEngineAndRejectsTheOnesThatTheReaderRejects()
	{
		Assert.IsTrue(IsValid("{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": [] }"));

		string[] invalid =
		[
			"{ \"formatVersion\": 4, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": [] }",
			"{ \"formatVersion\": 3, \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": [] }",
			"{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"tomb1main\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": [] }",
			"{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": [], \"colour\": 1 }",
			"{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\\\\Sub\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": [] }",
			"{ \"formatVersion\": 3, \"name\": \" \", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": [] }",
			"{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [], \"levels\": [] }",
			"{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\", \"English\" ], \"levels\": [] }",
			"{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": [ { \"name\": \"A\" } ] }",
			"{ \"formatVersion\": 3, \"name\": \"X\", \"engine\": \"ten\", \"levelsFolder\": \"Levels\", \"defaultLanguage\": \"English\", \"languages\": [ \"English\" ], \"levels\": [ { \"name\": \"A\", \"folder\": \"L\", \"startupFile\": \"sub/a.prj2\" } ] }"
		];

		foreach (string json in invalid)
			Assert.IsFalse(IsValid(json), json);
	}

	[TestMethod]
	public void TheSchemaListsExactlyTheEnginesOfTheCatalog()
	{
		JsonNode schema = JsonNode.Parse(TrprojFormat.ReadSchema())!;
		string[] ids = [.. schema["properties"]!["engine"]!["enum"]!.AsArray().Select(static node => node!.GetValue<string>())];

		CollectionAssert.AreEqual(EngineCatalog.BuiltIn.Engines.Select(static engine => engine.Id).ToArray(), ids);
		Assert.AreEqual(TrprojFormat.CurrentVersion, schema["properties"]!["formatVersion"]!["const"]!.GetValue<int>());
	}

	[TestMethod]
	public void TheSchemaThatIsEmbeddedIsTheFileThatShipsNextToTheCode()
	{
		string file = Path.Combine(NewProjects.FolderOf(NewProjects.Core), "Projects", "Persistence", "trproj.schema.json");

		Assert.AreEqual(File.ReadAllText(file), TrprojFormat.ReadSchema());
	}

	[TestMethod]
	[DataRow("<?xml version=\"1.0\"?><Project/>", ProjectFileFormat.LegacyXml)]
	[DataRow("<Project/>", ProjectFileFormat.LegacyXml)]
	[DataRow("  \r\n\t <Project/>", ProjectFileFormat.LegacyXml)]
	[DataRow("{ \"formatVersion\": 3 }", ProjectFileFormat.Json)]
	[DataRow("  { }", ProjectFileFormat.Json)]
	[DataRow("", ProjectFileFormat.Json)]
	[DataRow("x <", ProjectFileFormat.Json)]
	public void TheFirstCharacterThatIsNotBlankTellsXmlFromJson(string text, ProjectFileFormat expected)
	{
		Assert.AreEqual(expected, TrprojFormat.DetectFormat(text));
		Assert.AreEqual(expected, TrprojFormat.DetectFormat((char)0xFEFF + text), "A byte order mark is skipped");
	}

	private static string WriteFile(FixtureWorkspace workspace, string text)
	{
		string path = workspace.PathOf("Name.trproj");

		File.WriteAllText(path, text);

		return path;
	}

	private static bool IsValid(string json)
		=> s_schema.Evaluate(JsonNode.Parse(json), new EvaluationOptions { OutputFormat = OutputFormat.List }).IsValid;
}
