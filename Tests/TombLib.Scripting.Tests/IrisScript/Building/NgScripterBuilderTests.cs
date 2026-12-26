using Nickelony.CodeKit.Text.Diagnostics;
using TombLib.Scripting.Building;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Tests.IrisScript.Building;

[TestClass]
public class NgScripterBuilderTests
{
	private sealed class CollectingProgress : IProgress<ScriptBuildOutputLine>
	{
		private readonly List<ScriptBuildOutputLine> _lines = [];

		public IReadOnlyList<ScriptBuildOutputLine> Lines
		{
			get
			{
				lock (_lines)
					return [.. _lines];
			}
		}

		public void Report(ScriptBuildOutputLine value)
		{
			lock (_lines)
				_lines.Add(value);
		}
	}

	private static ScriptBuildRequest CreateRequest()
		=> new(new BuilderBinding(IrisScriptIds.NgScripterBuilder, ["*.txt"]));

	[TestMethod]
	public async Task BuildAsync_ValidProject_PublishesTheOutputsIntoTheEngineFolder()
	{
		using var project = new NgProjectFixture();
		var progress = new CollectingProgress();
		var builder = new NgScripterBuilder(project.CreateWorkspace());

		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(), progress, CancellationToken.None);

		Assert.IsTrue(result.Succeeded, string.Join(Environment.NewLine, result.Problems.Select(problem => problem.Message)));
		Assert.IsTrue(File.Exists(Path.Combine(project.EngineFolder, "Script.dat")));
		Assert.IsTrue(File.Exists(Path.Combine(project.EngineFolder, "English.dat")));
		Assert.IsTrue(result.Duration > TimeSpan.Zero);
		Assert.IsTrue(progress.Lines.Any(line => line.Text.StartsWith("Published ", StringComparison.Ordinal) && line.Text.EndsWith("Script.dat", StringComparison.OrdinalIgnoreCase)));
	}

	[TestMethod]
	public async Task BuildAsync_ValidProject_StreamsTheCompilerLogWhileItRuns()
	{
		using var project = new NgProjectFixture();
		var progress = new CollectingProgress();

		await new NgScripterBuilder(project.CreateWorkspace()).BuildAsync(CreateRequest(), progress, CancellationToken.None);

		Assert.IsTrue(progress.Lines.Any(line => line.Text.Contains("START COMPILING", StringComparison.Ordinal)));
	}

	[TestMethod]
	public async Task BuildAsync_UnknownCommand_FailsWithAProblemOnItsLineAndKeepsThePreviousOutputs()
	{
		using var project = new NgProjectFixture();
		var builder = new NgScripterBuilder(project.CreateWorkspace());

		Assert.IsTrue((await builder.BuildAsync(CreateRequest(), new CollectingProgress(), CancellationToken.None)).Succeeded);

		byte[] previous = File.ReadAllBytes(Path.Combine(project.EngineFolder, "Script.dat"));

		project.WriteScript(NgProjectFixture.ValidScript.Replace("LoadCamera= 0,0,0,0,0,0,0\r\n", "NoSuchCommand= 1\r\nLoadCamera= 0,0,0,0,0,0,0\r\n", StringComparison.Ordinal));

		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(), new CollectingProgress(), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);

		ScriptProblem problem = result.Problems.First(candidate => candidate.Severity == DiagnosticSeverity.Error && candidate.Range is not null);

		Assert.AreEqual(NgScripterDiagnosticMapper.SourceName, problem.Source);
		Assert.AreEqual(project.ScriptPath, problem.FilePath, ignoreCase: true);

		string[] lines = File.ReadAllLines(project.ScriptPath);
		int problemLine = problem.Range!.Value.Start.Line;

		StringAssert.Contains(lines[problemLine], "NoSuchCommand");
		CollectionAssert.AreEqual(previous, File.ReadAllBytes(Path.Combine(project.EngineFolder, "Script.dat")));
	}

	[TestMethod]
	public async Task BuildAsync_ADiagnosticLine_CarriesItsSourceFileAndLine_AndAPublishedLineItsOutputFile()
	{
		using var project = new NgProjectFixture();
		var progress = new CollectingProgress();
		var builder = new NgScripterBuilder(project.CreateWorkspace());

		_ = await builder.BuildAsync(CreateRequest(), progress, CancellationToken.None);

		ScriptBuildOutputLine published = progress.Lines.First(line => line.Text.StartsWith("Published ", StringComparison.Ordinal) && line.Text.EndsWith("Script.dat", StringComparison.OrdinalIgnoreCase));

		Assert.AreEqual(Path.Combine(project.EngineFolder, "Script.dat"), published.OutputFile, ignoreCase: true, "A produced file is named by its own field, not scanned out of the text.");
		Assert.IsNull(published.SourceFile);

		project.WriteScript(NgProjectFixture.ValidScript.Replace("LoadCamera= 0,0,0,0,0,0,0\r\n", "NoSuchCommand= 1\r\nLoadCamera= 0,0,0,0,0,0,0\r\n", StringComparison.Ordinal));

		var failing = new CollectingProgress();

		_ = await builder.BuildAsync(CreateRequest(), failing, CancellationToken.None);

		ScriptBuildOutputLine error = failing.Lines.First(line => line.Severity == DiagnosticSeverity.Error && line.SourceFile is not null);
		int line = File.ReadAllLines(project.ScriptPath).ToList().FindIndex(static text => text.Contains("NoSuchCommand", StringComparison.Ordinal)) + 1;

		Assert.AreEqual(project.ScriptPath, error.SourceFile, ignoreCase: true, "The line is about the full path of the file, whatever the text says.");
		Assert.AreEqual(line, error.LineNumber);
		Assert.IsNull(error.OutputFile);
	}

	[TestMethod]
	public async Task BuildAsync_MissingScriptFolder_FailsWithAProjectLevelProblem()
	{
		using var project = new NgProjectFixture();
		Directory.Delete(project.ScriptFolder, recursive: true);

		ScriptBuildResult result = await new NgScripterBuilder(project.CreateWorkspace()).BuildAsync(CreateRequest(), new CollectingProgress(), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.IsTrue(result.Problems.Any(problem => problem.Range is null && problem.Severity == DiagnosticSeverity.Error));
	}

	[TestMethod]
	public async Task BuildAsync_CanceledBeforeItStarts_ThrowsAndWritesNothing()
	{
		using var project = new NgProjectFixture();
		using var cancellation = new CancellationTokenSource();
		await cancellation.CancelAsync();

		await Assert.ThrowsExceptionAsync<TaskCanceledException>(
			() => new NgScripterBuilder(project.CreateWorkspace()).BuildAsync(CreateRequest(), new CollectingProgress(), cancellation.Token));

		Assert.IsFalse(File.Exists(Path.Combine(project.EngineFolder, "Script.dat")));
	}
}
