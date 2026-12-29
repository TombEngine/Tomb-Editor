using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Problems;
using Nickelony.CodeKit.Text.Diagnostics;
using System.IO;
using TombIDE.ScriptingStudio.Features.Output;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Navigation;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Building;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The Problems list and the Compiler Output: what feeds them, what the rows show, and what a click does.
/// </summary>
[TestClass]
public class ProblemsAndOutputTests
{
	[TestMethod]
	public void TheProblemsOfASource_AreListedSortedAndCounted_AndTheStatusBarFollows() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var problems = studio.Services.GetRequiredService<ProblemsService>();
		var counts = studio.Services.GetRequiredService<TombIDE.ScriptingStudio.StatusBar.ProblemCounts>();
		var viewModel = studio.Services.GetRequiredService<ProblemsViewModel>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");
		string notes = Path.Combine(studio.Root, "Notes.txt");

		problems.SetProblems("Build", [
			new ScriptProblem(script, new(new(4, 2), new(4, 8)), DiagnosticSeverity.Warning, "careful", "Build"),
			new ScriptProblem(notes, new(new(1, 0), new(1, 3)), DiagnosticSeverity.Error, "broken", "Build", "E1"),
			new ScriptProblem(null, null, DiagnosticSeverity.Error, "no place", "Build")]);

		await WpfTestHost.WaitUntilAsync(() => viewModel.Rows.Count == 3, "the rows are refreshed");

		Assert.AreEqual(2, counts.Errors);
		Assert.AreEqual(1, counts.Warnings);

		// Errors first, then by file and row; a row that belongs to no line has the row 0.
		Assert.IsTrue(viewModel.Rows.Take(2).All(static row => row.Entry.Severity == DiagnosticSeverity.Error));
		ProblemRow warning = viewModel.Rows.Single(static row => row.Message == "careful");

		Assert.AreEqual(5, warning.Row);
		Assert.AreEqual(Path.Combine("Script.txt"), warning.File);
		Assert.AreEqual(0, viewModel.Rows.Single(static row => row.Message == "no place").Row);
		Assert.AreEqual(2, viewModel.ErrorCount);
		Assert.AreEqual(1, viewModel.WarningCount);

		// A source that reports nothing removes its list.
		problems.SetProblems("Build", []);

		// The analysis of the harness project reports its own project problems (the engine folder is missing) at a time of its own, so the list is checked for the source that was emptied.
		await WpfTestHost.WaitUntilAsync(() => viewModel.Rows.All(static row => row.Entry.Source != "Build"), "the Build list is gone");
		await WpfTestHost.WaitUntilAsync(() => counts.Errors == problems.Tracker.TotalCounts.Errors, "the status bar follows the tracker");
		Assert.AreEqual(0, viewModel.Rows.Count(static row => row.Entry.Source == "Build"));
	});

	[TestMethod]
	public void AProblemThatTheBuildAndTheAnalysisBothReport_IsOneProblemInTheStatusBarAndTheContextOfTheAgent() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var problems = studio.Services.GetRequiredService<ProblemsService>();
		var counts = studio.Services.GetRequiredService<TombIDE.ScriptingStudio.StatusBar.ProblemCounts>();
		var viewModel = studio.Services.GetRequiredService<ProblemsViewModel>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		int before = counts.Errors;
		int tracked = problems.Tracker.TotalCounts.Errors;

		problems.SetProblems("Build", [new ScriptProblem(script, new(new(2, 0), new(2, 4)), DiagnosticSeverity.Error, "twice", "Build")]);
		problems.SetProblems("Analysis", [new ScriptProblem(script, new(new(2, 0), new(2, 4)), DiagnosticSeverity.Error, "twice", "Analysis")]);

		Assert.AreEqual(tracked + 2, problems.Tracker.TotalCounts.Errors, "The tracker holds both copies.");
		Assert.AreEqual(before + 1, counts.Errors, "The status bar counts the problem once, as the list does.");

		await WpfTestHost.WaitUntilAsync(() => viewModel.Rows.Count(static row => row.Message == "twice") == 1, "the list shows it once");

		using var source = new TombIDE.ScriptingStudio.Agent.ProblemsContextDiagnostics(problems);

		var diagnostics = source.GetDiagnostics(Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(script), Nickelony.CodeKit.Text.TextLineMap.Build("aaaa"));

		Assert.AreEqual(1, diagnostics.Count(static diagnostic => diagnostic.Message == "twice"), "The agent reads the problem once.");
	});

	[TestMethod]
	public void OpeningARow_GoesToItsPlaceThroughTheNavigationService() => WpfTestHost.RunAsync(async () =>
	{
		var navigation = new RecordingNavigation();

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddScoped<INavigationService>(_ => navigation));

		var problems = studio.Services.GetRequiredService<ProblemsService>();
		var viewModel = studio.Services.GetRequiredService<ProblemsViewModel>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		problems.SetProblems("Build", [new ScriptProblem(script, new(new(1, 0), new(1, 4)), DiagnosticSeverity.Error, "bad", "Build")]);
		await WpfTestHost.WaitUntilAsync(() => viewModel.Rows.Count == 1, "the row is there");

		await viewModel.OpenCommand.ExecuteAsync(viewModel.Rows[0]);

		NavigationTarget target = navigation.Targets.Single();

		Assert.AreEqual(1, target.Range!.Value.Start.Line);
		StringAssert.EndsWith(target.Document.LocalPath!, "Script.txt");
	});

	[TestMethod]
	public void ARowThatIsOpenedWhileAnotherOneStillOpens_IsOpenedToo() => WpfTestHost.RunAsync(async () =>
	{
		var navigation = new RecordingNavigation { Gate = new TaskCompletionSource<bool>() };

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddScoped<INavigationService>(_ => navigation));

		var problems = studio.Services.GetRequiredService<ProblemsService>();
		var viewModel = studio.Services.GetRequiredService<ProblemsViewModel>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		problems.SetProblems("Build",
		[
			new ScriptProblem(script, new(new(1, 0), new(1, 4)), DiagnosticSeverity.Error, "first", "Build"),
			new ScriptProblem(script, new(new(2, 0), new(2, 4)), DiagnosticSeverity.Error, "second", "Build")
		]);
		await WpfTestHost.WaitUntilAsync(() => viewModel.Rows.Count == 2, "the rows are there");

		foreach (ProblemRow row in viewModel.Rows.OrderBy(static row => row.Row))
		{
			Assert.IsTrue(viewModel.OpenCommand.CanExecute(row), "A list asks this before it opens the row.");
			viewModel.OpenCommand.Execute(row);
		}

		CollectionAssert.AreEqual(new[] { 1, 2 }, navigation.Targets.Select(static target => target.Range!.Value.Start.Line).ToArray());

		navigation.Gate.SetResult(true);
	});

	[TestMethod]
	public void TheOutput_KeepsTheLines_FindsTheFileLinks_AndIsCapped() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var output = studio.Services.GetRequiredService<OutputService>();
		string script = Path.Combine(studio.ScriptFolder, "Script.txt");

		output.Append("plain line");
		output.Append($"{script}(3): error: bad", DiagnosticSeverity.Error);

		Assert.IsNull(output.Lines[0].Target);
		Assert.IsTrue(output.Lines[1].Target!.Position!.Value.Line is 2 or 3, "The link of the line names the place of line 3.");
		Assert.AreEqual("plain line\r\n" + $"{script}(3): error: bad", output.GetText());

		for (int i = 0; i < OutputService.MaxLines + 10; i++)
			output.Append("line " + i);

		Assert.IsTrue(output.Lines.Count is <= OutputService.MaxLines and > OutputService.MaxLines - OutputService.TrimSlack - 1, "The cap is a safety limit: the oldest lines go in blocks.");
		Assert.AreEqual("line " + (OutputService.MaxLines + 9), output.Lines[^1].Text);

		output.Clear();
		Assert.AreEqual(0, output.Lines.Count);
	});

	[TestMethod]
	public void AProblemInAnUnopenedInclude_IsInTheProjectProblems() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(
			seed: static studio =>
			{
				_ = Directory.CreateDirectory(Path.Combine(studio.Root, "Engine"));
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n\r\n#INCLUDE \"Inc.txt\"\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nA\r\n");
				File.WriteAllText(Path.Combine(studio.ScriptFolder, "Inc.txt"), "[Options]\r\nNotACommand=1\r\n");
			},
			configure: static services => services.AddSingleton(TestProfiles.CatalogOf(TestProfiles.IrisScriptAndLua)));

		var problems = studio.Services.GetRequiredService<ProblemsService>();

		await WpfTestHost.WaitUntilAsync(
			() => problems.Tracker.Groups.SelectMany(static group => group.Entries.Concat(group.Children.SelectMany(static child => child.Entries))).Any(static entry => entry.DocumentUri.LocalPath!.EndsWith("Inc.txt", StringComparison.OrdinalIgnoreCase)),
			"the problem of the include that is not open is listed",
			30000);
	});

	private sealed class RecordingNavigation : INavigationService
	{
		public List<NavigationTarget> Targets { get; } = [];

		/// <summary>
		/// Gets what a jump waits for; <see langword="null"/> does not wait.
		/// </summary>
		public TaskCompletionSource<bool>? Gate { get; init; }

		public Task<bool> GoToAsync(NavigationTarget target, NavigationOptions? options = null, CancellationToken cancellationToken = default)
		{
			Targets.Add(target);

			return Gate?.Task ?? Task.FromResult(true);
		}
	}
}
