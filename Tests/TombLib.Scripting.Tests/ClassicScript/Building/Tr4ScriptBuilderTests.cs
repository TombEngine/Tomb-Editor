using Nickelony.Toolkit.Subprocess;
using TombLib.Scripting.Building;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Building;
using TombLib.Scripting.Profiles;
using DiagnosticSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;

namespace TombLib.Scripting.Tests.ClassicScript.Building;

[TestClass]
public class Tr4ScriptBuilderTests
{
	private static ScriptBuildRequest CreateRequest(ScriptBuilderId id)
		=> new(new BuilderBinding(id, []));

	[TestMethod]
	public async Task Tr4_FreshScriptDat_SucceedsAndReportsTheLogLines()
	{
		using var directories = ExternalCompilerDirectories.Create();
		var runner = directories.CreateRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.TR4ScriptCompilerDirectory, "logs.txt"), "Compiling\r\nDone");
			File.WriteAllText(Path.Combine(directories.Paths.TR4ScriptCompilerDirectory, "Script.dat"), "tr4 data");
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});
		var lines = new List<ScriptBuildOutputLine>();

		ScriptBuildResult result = await new Tr4ScriptBuilder(directories.Workspace, directories.Paths, runner)
			.BuildAsync(CreateRequest(ClassicScriptIds.Tr4ScriptBuilder), new SynchronousProgress(lines), CancellationToken.None);

		Assert.IsTrue(result.Succeeded);
		Assert.AreEqual(0, result.Problems.Count);
		CollectionAssert.AreEqual(new[] { "Compiling", "Done" }, lines.Select(line => line.Text).ToArray());
		Assert.AreEqual("tr4 data", File.ReadAllText(Path.Combine(directories.EngineFolder, "Script.dat")));
	}

	[TestMethod]
	public async Task Tr4_NoScriptDat_FailsWithOneProblem()
	{
		using var directories = ExternalCompilerDirectories.Create();
		var runner = directories.CreateRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.TR4ScriptCompilerDirectory, "logs.txt"), "Error in the script");
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		ScriptBuildResult result = await new Tr4ScriptBuilder(directories.Workspace, directories.Paths, runner)
			.BuildAsync(CreateRequest(ClassicScriptIds.Tr4ScriptBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(DiagnosticSeverity.Error, result.Problems.Single().Severity);
	}

	[TestMethod]
	public async Task Tr4_StaleScriptDatInTheEngineFolder_DoesNotCountAsSuccess()
	{
		using var directories = ExternalCompilerDirectories.Create();
		string stale = Path.Combine(directories.EngineFolder, "Script.dat");
		File.WriteAllText(stale, "old data");
		File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddHours(-1));
		var runner = directories.CreateRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.TR4ScriptCompilerDirectory, "logs.txt"), "Error in the script");
			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		ScriptBuildResult result = await new Tr4ScriptBuilder(directories.Workspace, directories.Paths, runner)
			.BuildAsync(CreateRequest(ClassicScriptIds.Tr4ScriptBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
	}

	[TestMethod]
	public async Task Tr4_FailedRebuildRightAfterAGoodBuild_FailsAndKeepsTheEarlierScriptDat()
	{
		using var directories = ExternalCompilerDirectories.Create();
		bool produceScriptDat = true;
		var runner = directories.CreateRunner(_ =>
		{
			File.WriteAllText(Path.Combine(directories.Paths.TR4ScriptCompilerDirectory, "logs.txt"), produceScriptDat ? "Done" : "Error in the script");

			if (produceScriptDat)
				File.WriteAllText(Path.Combine(directories.Paths.TR4ScriptCompilerDirectory, "Script.dat"), "good data");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});
		var builder = new Tr4ScriptBuilder(directories.Workspace, directories.Paths, runner);

		ScriptBuildResult first = await builder.BuildAsync(CreateRequest(ClassicScriptIds.Tr4ScriptBuilder), new SynchronousProgress([]), CancellationToken.None);

		produceScriptDat = false;

		ScriptBuildResult second = await builder.BuildAsync(CreateRequest(ClassicScriptIds.Tr4ScriptBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsTrue(first.Succeeded);
		Assert.IsFalse(second.Succeeded);
		Assert.AreEqual(DiagnosticSeverity.Error, second.Problems.Single().Severity);
		Assert.AreEqual("good data", File.ReadAllText(Path.Combine(directories.EngineFolder, "Script.dat")));
	}

	[TestMethod]
	public async Task Tr4_CharacterOutsideWindows1252_LeavesOnlyTheExecutablesInTheCompilerFolder()
	{
		using var directories = ExternalCompilerDirectories.Create();
		File.WriteAllText(Path.Combine(directories.Paths.TR4ScriptCompilerDirectory, "SCRIPT.EXE"), "exe");
		File.WriteAllText(Path.Combine(directories.Paths.TR4ScriptCompilerDirectory, "DOS4GW.EXE"), "exe");
		File.WriteAllText(Path.Combine(directories.ScriptFolder, "A.txt"), "fine");
		File.WriteAllText(Path.Combine(directories.ScriptFolder, "B.txt"), "fine");
		string path = Path.Combine(directories.ScriptFolder, "English.txt");
		File.WriteAllText(path, "[Strings]\r\nabЖ\r\n", new System.Text.UTF8Encoding(false));
		var runner = directories.CreateRunner(_ => new ProcessRunResult { Outcome = ProcessRunOutcome.Exited });

		ScriptBuildResult result = await new Tr4ScriptBuilder(directories.Workspace, directories.Paths, runner)
			.BuildAsync(CreateRequest(ClassicScriptIds.Tr4ScriptBuilder), new SynchronousProgress([]), CancellationToken.None);

		string[] left = Directory.GetFileSystemEntries(directories.Paths.TR4ScriptCompilerDirectory).Select(Path.GetFileName).Order().ToArray()!;

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(path, result.Problems.Single().FilePath);
		CollectionAssert.AreEqual(new[] { "DOS4GW.EXE", "SCRIPT.EXE" }, left);
	}

	[TestMethod]
	public async Task Tr4_ScriptFolderThatIsTheProjectRoot_StagesTheScriptsWithoutTheStateFolder()
	{
		using var directories = ExternalCompilerDirectories.Create();
		Directory.CreateDirectory(Path.Combine(directories.ScriptFolder, ".tide"));
		File.WriteAllText(Path.Combine(directories.ScriptFolder, ".tide", "settings.json"), "{}");
		bool stateFolderStaged = true;
		var runner = directories.CreateRunner(_ =>
		{
			stateFolderStaged = Directory.Exists(Path.Combine(directories.Paths.TR4ScriptCompilerDirectory, ".tide"));
			File.WriteAllText(Path.Combine(directories.Paths.TR4ScriptCompilerDirectory, "logs.txt"), "log");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		await new Tr4ScriptBuilder(directories.Workspace, directories.Paths, runner)
			.BuildAsync(CreateRequest(ClassicScriptIds.Tr4ScriptBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(stateFolderStaged);
	}

	[TestMethod]
	public async Task Tr4_Windows1252File_ReachesTheStagingFolderWithItsAccents()
	{
		using var directories = ExternalCompilerDirectories.Create();
		File.WriteAllBytes(Path.Combine(directories.ScriptFolder, "English.txt"), TombLib.Scripting.IO.ScriptEncodings.Windows1252.GetBytes("[Strings]\r\ncafé\r\n"));
		byte[]? staged = null;
		var runner = directories.CreateRunner(_ =>
		{
			staged = File.ReadAllBytes(Path.Combine(directories.Paths.TR4ScriptCompilerDirectory, "English.txt"));
			File.WriteAllText(Path.Combine(directories.Paths.TR4ScriptCompilerDirectory, "logs.txt"), "log");

			return new ProcessRunResult { Outcome = ProcessRunOutcome.Exited };
		});

		await new Tr4ScriptBuilder(directories.Workspace, directories.Paths, runner)
			.BuildAsync(CreateRequest(ClassicScriptIds.Tr4ScriptBuilder), new SynchronousProgress([]), CancellationToken.None);

		CollectionAssert.AreEqual(TombLib.Scripting.IO.ScriptEncodings.Windows1252.GetBytes("[Strings]\r\ncafé"), staged!.Take(staged!.Length - 2).ToArray());
	}

	[TestMethod]
	public async Task Tr4_CharacterOutsideWindows1252_FailsTheBuildAtThatCharacter()
	{
		using var directories = ExternalCompilerDirectories.Create();
		string path = Path.Combine(directories.ScriptFolder, "English.txt");
		File.WriteAllText(path, "[Strings]\r\nabЖ\r\n", new System.Text.UTF8Encoding(false));
		var runner = directories.CreateRunner(_ => new ProcessRunResult { Outcome = ProcessRunOutcome.Exited });

		ScriptBuildResult result = await new Tr4ScriptBuilder(directories.Workspace, directories.Paths, runner)
			.BuildAsync(CreateRequest(ClassicScriptIds.Tr4ScriptBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.IsFalse(runner.RunCalled);
		Assert.AreEqual(path, result.Problems.Single().FilePath);
		Assert.AreEqual(new Nickelony.CodeKit.Text.TextPosition(1, 2), result.Problems.Single().Range!.Value.Start);
	}

	[TestMethod]
	public async Task Tr4_MissingLog_IsAFailedBuildNotAnException()
	{
		using var directories = ExternalCompilerDirectories.Create();
		var runner = directories.CreateRunner(_ => new ProcessRunResult { Outcome = ProcessRunOutcome.Exited });

		ScriptBuildResult result = await new Tr4ScriptBuilder(directories.Workspace, directories.Paths, runner)
			.BuildAsync(CreateRequest(ClassicScriptIds.Tr4ScriptBuilder), new SynchronousProgress([]), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(1, result.Problems.Count);
	}
}
