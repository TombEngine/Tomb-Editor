using TombLib.Scripting.Building;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.Profiles;
using DiagnosticSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;

namespace TombLib.Scripting.Tests.IrisScript.Building;

[TestClass]
public class Tr4ScriptBuilderTests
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
		=> new(new BuilderBinding(IrisScriptIds.Tr4ScriptBuilder, []));

	[TestMethod]
	public async Task Tr4_ValidProject_CompilesInProcessAndPublishesTheScriptAndEveryLanguageFile()
	{
		using var project = new NgProjectFixture();
		var progress = new CollectingProgress();

		ScriptBuildResult result = await new Tr4ScriptBuilder(project.CreateWorkspace()).BuildAsync(CreateRequest(), progress, CancellationToken.None);

		Assert.IsTrue(result.Succeeded, string.Join(Environment.NewLine, result.Problems.Select(problem => problem.Message)));
		Assert.IsTrue(File.Exists(Path.Combine(project.EngineFolder, "Script.dat")));
		Assert.IsTrue(File.Exists(Path.Combine(project.EngineFolder, "English.dat")));
		Assert.IsTrue(progress.Lines.Any(line => line.Text.StartsWith("Published ", StringComparison.Ordinal)));
	}

	[TestMethod]
	public async Task Tr4_ANgCommand_IsRefusedByTheDialect_AndThePreviousOutputsStay()
	{
		using var project = new NgProjectFixture();
		var builder = new Tr4ScriptBuilder(project.CreateWorkspace());

		Assert.IsTrue((await builder.BuildAsync(CreateRequest(), new CollectingProgress(), CancellationToken.None)).Succeeded);

		byte[] previous = File.ReadAllBytes(Path.Combine(project.EngineFolder, "Script.dat"));

		project.WriteScript(NgProjectFixture.ValidScript.Replace("LoadCamera= 0,0,0,0,0,0,0\r\n", "NoSuchCommand= 1\r\nLoadCamera= 0,0,0,0,0,0,0\r\n", StringComparison.Ordinal));

		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(), new CollectingProgress(), CancellationToken.None);

		Assert.IsFalse(result.Succeeded);
		Assert.AreEqual(DiagnosticSeverity.Error, result.Problems.First(problem => problem.Severity == DiagnosticSeverity.Error).Severity);
		CollectionAssert.AreEqual(previous, File.ReadAllBytes(Path.Combine(project.EngineFolder, "Script.dat")), "A failed build leaves the previous outputs.");
	}

	[TestMethod]
	public async Task Tr4_AMainLanguageOption_IsIgnored_BecauseTheDialectPublishesEveryLanguage()
	{
		using var project = new NgProjectFixture();
		var builder = new Tr4ScriptBuilder(project.CreateWorkspace(), new IrisScriptOptions(MainLanguage: "French"));

		ScriptBuildResult result = await builder.BuildAsync(CreateRequest(), new CollectingProgress(), CancellationToken.None);

		Assert.IsTrue(result.Succeeded, string.Join(Environment.NewLine, result.Problems.Select(problem => problem.Message)));
	}
}
