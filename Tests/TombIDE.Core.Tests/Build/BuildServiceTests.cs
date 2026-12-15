using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Subprocess;
using System.ComponentModel;
using TombIDE.Core.Build;
using TombIDE.Core.Tests.Support;

namespace TombIDE.Core.Tests.Build;

/// <summary>
/// The build service (plan step 3.5) with a fake process runner: the batch list that Tomb Editor is given, the events in order, the result for each exit code, the warnings of a level,
/// cancellation, and a program that is missing. No program is started.
/// </summary>
[TestClass]
public class BuildServiceTests
{
	private string _folder = string.Empty;
	private string _editor = string.Empty;
	private string _temporary = string.Empty;
	private FakeProcessRunner _runner = null!;
	private BuildService _service = null!;

	[TestInitialize]
	public void CreateFolder()
	{
		_folder = Path.Combine(Path.GetTempPath(), "tide-build-" + Guid.NewGuid().ToString("N"));
		_editor = Path.Combine(_folder, "TombEditor.exe");
		_temporary = Path.Combine(_folder, "temp");

		_ = Directory.CreateDirectory(_temporary);
		File.WriteAllText(_editor, "not a program");

		_runner = new FakeProcessRunner();
		_service = new BuildService(new BuildServiceOptions(_editor, _temporary), _runner);
	}

	[TestCleanup]
	public void DeleteFolder()
	{
		if (Directory.Exists(_folder))
			Directory.Delete(_folder, recursive: true);
	}

	private static BuildRequest RequestOf(params string[] files)
		=> new(files);

	[TestMethod]
	public async Task EveryLevelThatIsBuilt_IsASuccess_AndTheEventsComeInTheOrderOfTheReport()
	{
		_ = _runner
			.Writes("[10:00:00 INFO] Tomb Editor is starting")
			.Writes("TEB\tSTART\t1\t2")
			.Writes("TEB\tLEVEL\t1\t2\tC:\\L\\a.prj2")
			.Writes("TEB\tPROGRESS\t1\t50\thalf")
			.Writes("TEB\tWARN\t1\tcareful")
			.Writes("TEB\tRESULT\t1\tOK\t\tC:\\G\\a.tr4\t")
			.Writes("TEB\tLEVEL\t2\t2\tC:\\L\\b.prj2")
			.Writes("TEB\tRESULT\t2\tOK\t\tC:\\G\\b.tr4\t")
			.Writes("TEB\tEND\t2\t0\t0\t0");

		var events = new List<BuildEvent>();

		BuildResult result = await _service.BuildAsync(RequestOf(@"C:\L\a.prj2", @"C:\L\b.prj2"), new ImmediateProgress<BuildEvent>(events.Add));

		Assert.AreEqual(BuildOutcome.Succeeded, result.Outcome);
		Assert.IsTrue(result.IsSuccess);
		Assert.AreEqual(0, result.ExitCode);
		Assert.IsNull(result.Message);
		Assert.AreEqual(2, result.Levels.Count);
		Assert.AreEqual(@"C:\G\a.tr4", result.Levels[0].OutputPath);
		Assert.AreEqual(@"C:\L\a.prj2", result.Levels[0].Prj2Path);
		CollectionAssert.AreEqual(new[] { "careful" }, result.Levels[0].Warnings.ToArray());
		Assert.AreEqual(0, result.Levels[1].Warnings.Count);
		Assert.AreEqual(2, result.Built.Count());

		Assert.AreEqual(9, events.Count);
		Assert.IsInstanceOfType(events[0], typeof(BuildText));
		Assert.AreEqual(new BuildStarted(2), events[1]);
		Assert.AreEqual(new BuildProgress(1, 50, "half"), events[3]);
		Assert.IsInstanceOfType(events[^1], typeof(BuildEnded));
	}

	[TestMethod]
	public async Task ALevelThatFails_GivesLevelsFailed_AndTheOthersAreStillThere()
	{
		_runner.ExitCode = 3;
		_ = _runner
			.Writes("TEB\tSTART\t1\t2")
			.Writes("TEB\tLEVEL\t1\t2\tC:\\L\\a.prj2")
			.Writes("TEB\tRESULT\t1\tFAILED\tNO_WAD\t\tNo wad.")
			.Writes("TEB\tLEVEL\t2\t2\tC:\\L\\b.prj2")
			.Writes("TEB\tRESULT\t2\tOK\t\tC:\\G\\b.tr4\t")
			.Writes("TEB\tEND\t1\t1\t0\t3");

		BuildResult result = await _service.BuildAsync(RequestOf(@"C:\L\a.prj2", @"C:\L\b.prj2"));

		Assert.AreEqual(BuildOutcome.LevelsFailed, result.Outcome);
		Assert.IsFalse(result.IsSuccess);
		Assert.AreEqual(1, result.Failed.Count());
		Assert.AreEqual("NO_WAD", result.Failed.Single().Reason);
		Assert.AreEqual("No wad.", result.Failed.Single().Message);
		Assert.AreEqual(@"C:\G\b.tr4", result.Built.Single().OutputPath);
	}

	[TestMethod]
	[DataRow(2, BuildOutcome.InvalidArguments)]
	[DataRow(4, BuildOutcome.Canceled)]
	[DataRow(5, BuildOutcome.StartupFailed)]
	[DataRow(1, BuildOutcome.UnexpectedError)]
	[DataRow(-1073741819, BuildOutcome.Crashed)]
	[DataRow(42, BuildOutcome.Crashed)]
	public async Task EveryExitCodeHasItsMeaning(int exitCode, BuildOutcome expected)
	{
		_runner.ExitCode = exitCode;

		BuildResult result = await _service.BuildAsync(RequestOf(@"C:\L\a.prj2"));

		Assert.AreEqual(expected, result.Outcome);
		Assert.AreEqual(exitCode, result.ExitCode);
	}

	[TestMethod]
	public async Task AnExitCodeOfZeroWithoutTheEndOfTheReportIsACrash()
	{
		_ = _runner.Writes("TEB\tSTART\t1\t1");

		BuildResult result = await _service.BuildAsync(RequestOf(@"C:\L\a.prj2"));

		Assert.AreEqual(BuildOutcome.Crashed, result.Outcome);
		StringAssert.Contains(result.Message, "did not finish its report");
	}

	[TestMethod]
	public async Task AnErrorLineGivesTheMessageOfTheResult()
	{
		_runner.ExitCode = 2;
		_ = _runner.Writes("TEB\tERROR\tINVALID_ARGUMENTS\tThe batch list has no .prj2 file.").Writes("TEB\tEND\t0\t0\t0\t2");

		BuildResult result = await _service.BuildAsync(RequestOf(@"C:\L\notes.txt"));

		Assert.AreEqual(BuildOutcome.InvalidArguments, result.Outcome);
		Assert.AreEqual("The batch list has no .prj2 file.", result.Message);
	}

	[TestMethod]
	public async Task TombEditorIsStartedWithTheBatchListAsItsOnlyArgument_AndTheListNamesTheLevelsAndTheFolder()
	{
		_ = _runner.Writes("TEB\tEND\t0\t0\t0\t0");

		string first = Path.Combine(_folder, "Levels", "a.prj2");
		string second = Path.Combine(_folder, "Levels", "b.prj2");

		_ = await _service.BuildAsync(new BuildRequest([first, second], Path.Combine(_folder, "out")));

		Assert.AreEqual(_editor, _runner.Request?.FileName);
		Assert.AreEqual(1, _runner.Request?.ArgumentList.Count);

		string argument = _runner.Request?.ArgumentList[0] ?? string.Empty;

		Assert.AreEqual(_temporary, Path.GetDirectoryName(argument));
		StringAssert.EndsWith(argument, ".xml");

		string xml = _runner.ArgumentFileContent ?? string.Empty;

		StringAssert.Contains(xml, "<string>" + first + "</string>");
		StringAssert.Contains(xml, "<string>" + second + "</string>");
		StringAssert.Contains(xml, Path.Combine(_folder, "out"));
	}

	[TestMethod]
	public async Task TheBatchListIsDeletedAfterTheBuild_AndEveryBuildHasAFileOfItsOwn()
	{
		_ = _runner.Writes("TEB\tEND\t0\t0\t0\t0");

		_ = await _service.BuildAsync(RequestOf(@"C:\L\a.prj2"));
		string firstList = _runner.Request?.ArgumentList[0] ?? string.Empty;

		_ = await _service.BuildAsync(RequestOf(@"C:\L\a.prj2"));
		string secondList = _runner.Request?.ArgumentList[0] ?? string.Empty;

		Assert.AreNotEqual(firstList, secondList);
		Assert.IsFalse(File.Exists(firstList));
		Assert.IsFalse(File.Exists(secondList));
		Assert.AreEqual(0, Directory.GetFiles(_temporary).Length);
	}

	[TestMethod]
	public async Task ACancellation_KillsTheBuildAndKeepsWhatWasFinished_WithoutThrowing()
	{
		_runner.WaitForCancellation = true;
		_ = _runner
			.Writes("TEB\tSTART\t1\t2")
			.Writes("TEB\tLEVEL\t1\t2\tC:\\L\\a.prj2")
			.Writes("TEB\tRESULT\t1\tOK\t\tC:\\G\\a.tr4\t")
			.Writes("TEB\tLEVEL\t2\t2\tC:\\L\\b.prj2");

		using var source = new CancellationTokenSource();
		var events = new List<BuildEvent>();

		Task<BuildResult> build = _service.BuildAsync(
			RequestOf(@"C:\L\a.prj2", @"C:\L\b.prj2"),
			new ImmediateProgress<BuildEvent>(buildEvent =>
			{
				events.Add(buildEvent);

				if (buildEvent is LevelBuildStarted { Index: 2 })
					source.Cancel();
			}),
			source.Token);

		BuildResult result = await build;

		Assert.AreEqual(BuildOutcome.Canceled, result.Outcome);
		Assert.IsNull(result.ExitCode);
		Assert.AreEqual(1, result.Levels.Count);
		Assert.AreEqual(@"C:\G\a.tr4", result.Levels[0].OutputPath);
		Assert.AreEqual(0, Directory.GetFiles(_temporary).Length, "The list of the canceled build is deleted");
	}

	[TestMethod]
	public async Task ARunThatTheRunnerEndsAsCanceledBeforeItStartedIsACanceledBuild()
	{
		_runner.EndsWith = ProcessRunOutcome.CanceledBeforeStart;

		BuildResult result = await _service.BuildAsync(RequestOf(@"C:\L.prj2"), null, CancellationToken.None);

		Assert.AreEqual(BuildOutcome.Canceled, result.Outcome);
	}

	[TestMethod]
	[DataRow(ProcessRunOutcome.TimedOut)]
	[DataRow(ProcessRunOutcome.NoProcessHandle)]
	[DataRow(ProcessRunOutcome.Unknown)]
	public async Task AnOutcomeThatNoBuildExpectsIsAnUnexpectedErrorAndNotACancellation(ProcessRunOutcome outcome)
	{
		_runner.EndsWith = outcome;

		BuildResult result = await _service.BuildAsync(RequestOf(@"C:\L.prj2"), null, CancellationToken.None);

		Assert.AreEqual(BuildOutcome.UnexpectedError, result.Outcome);
		StringAssert.Contains(result.Message, outcome.ToString());
	}

	[TestMethod]
	public async Task ACancellationBeforeTheStart_StartsNothing()
	{
		using var source = new CancellationTokenSource();

		source.Cancel();

		BuildResult result = await _service.BuildAsync(RequestOf(@"C:\L\a.prj2"), null, source.Token);

		Assert.AreEqual(BuildOutcome.Canceled, result.Outcome);
		Assert.AreEqual(0, _runner.Runs);
	}

	[TestMethod]
	public async Task ARequestWithoutLevels_IsNothingToBuild_AndStartsNothing()
	{
		BuildResult result = await _service.BuildAsync(RequestOf());

		Assert.AreEqual(BuildOutcome.NothingToBuild, result.Outcome);
		Assert.AreEqual(0, _runner.Runs);
	}

	[TestMethod]
	public async Task ATombEditorThatIsNotThere_IsUnavailable_AndStartsNothing()
	{
		var service = new BuildService(new BuildServiceOptions(Path.Combine(_folder, "missing", "TombEditor.exe"), _temporary), _runner);

		BuildResult result = await service.BuildAsync(RequestOf(@"C:\L\a.prj2"));

		Assert.AreEqual(BuildOutcome.EditorUnavailable, result.Outcome);
		StringAssert.Contains(result.Message, "missing");
		Assert.AreEqual(0, _runner.Runs);
	}

	[TestMethod]
	public async Task AProgramThatCannotBeStarted_IsUnavailable()
	{
		_runner.StartFailure = new Win32Exception("Access is denied.");

		BuildResult result = await _service.BuildAsync(RequestOf(@"C:\L\a.prj2"));

		Assert.AreEqual(BuildOutcome.EditorUnavailable, result.Outcome);
		StringAssert.Contains(result.Message, "Access is denied.");
		Assert.AreEqual(0, Directory.GetFiles(_temporary).Length);
	}

	[TestMethod]
	public async Task AFolderForTheListThatCannotBeWritten_IsUnavailable()
	{
		var service = new BuildService(new BuildServiceOptions(_editor, Path.Combine(_folder, "no", "such", "folder")), _runner);

		BuildResult result = await service.BuildAsync(RequestOf(@"C:\L\a.prj2"));

		Assert.AreEqual(BuildOutcome.EditorUnavailable, result.Outcome);
		Assert.AreEqual(0, _runner.Runs);
	}

	[TestMethod]
	public async Task TheLinesOfBothStreamsMayArriveTogether()
	{
		_runner.Concurrent = true;

		for (int i = 0; i < 200; i++)
			_ = _runner.Writes("TEB\tINFO\t0\tnote " + i, isError: i % 2 == 0);

		var count = 0;
		BuildResult result = await _service.BuildAsync(RequestOf(@"C:\L\a.prj2"), new ImmediateProgress<BuildEvent>(_ => count++));

		Assert.AreEqual(200, count);
		Assert.AreEqual(BuildOutcome.Crashed, result.Outcome);
	}
}
