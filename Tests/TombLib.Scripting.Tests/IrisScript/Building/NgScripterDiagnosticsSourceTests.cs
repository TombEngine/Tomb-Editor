using IrisScript;
using IrisScript.Hosting;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using System.Text;
using TombLib.Scripting.Building;
using TombLib.Scripting.IO;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.Languages;
using DiagnosticSeverity = Nickelony.CodeKit.Text.Diagnostics.DiagnosticSeverity;
using NgDiagnosticsProvider = IrisScript.Hosting.IDiagnosticsProvider;

namespace TombLib.Scripting.Tests.IrisScript.Building;

[TestClass]
public class NgScripterDiagnosticsSourceTests
{
	private static readonly ProjectDiagnosticsSourceOptions s_noSettle = new() { DebounceDelay = TimeSpan.Zero };

	private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

	[TestMethod]
	public void DefaultSourceOptions_SettleFor200Milliseconds()
		=> Assert.AreEqual(TimeSpan.FromMilliseconds(200.0), NgScripterDiagnosticsSource.DefaultSourceOptions.DebounceDelay);

	// The script of the fixture with an unknown command inside the [Level] section, which makes the compiler stop there.
	private static string WithUnknownCommand(string script)
		=> script.Replace("LoadCamera= 0,0,0,0,0,0,0\r\n", "NoSuchCommand= 1\r\nLoadCamera= 0,0,0,0,0,0,0\r\n", StringComparison.Ordinal);

	private sealed class Harness : IDisposable
	{
		private readonly DedicatedThreadDispatcher _dispatcher = new("NgScripterDiagnosticsSourceTests");
		private readonly object _lock = new();
		private readonly List<DiagnosticsChangedEventArgs> _updates = [];
		private TaskCompletionSource _updated = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public Harness(NgProjectFixture project, Func<IReadOnlyDictionary<string, string>>? getOpenBuffers = null, NgDiagnosticsProvider? provider = null, Func<IReadOnlyDictionary<string, string>>? getOpenTexts = null)
		{
			Project = project;
			Source = _dispatcher.Invoke(() => provider is null
				? new NgScripterDiagnosticsSource(project.CreateWorkspace(), null, getOpenBuffers ?? (() => new Dictionary<string, string>()), _dispatcher, sourceOptions: s_noSettle, getOpenTexts: getOpenTexts)
				: new NgScripterDiagnosticsSource(() => NgScripterOptionsBuilder.Create(project.CreateWorkspace()), getOpenBuffers ?? (() => new Dictionary<string, string>()), provider, _dispatcher, sourceOptions: s_noSettle));

			Source.DiagnosticsChanged += (_, e) =>
			{
				lock (_lock)
					_updates.Add(e);

				_updated.TrySetResult();
			};
		}

		public NgProjectFixture Project { get; }

		public NgScripterDiagnosticsSource Source { get; }

		public IReadOnlyList<DiagnosticsChangedEventArgs> Updates
		{
			get
			{
				lock (_lock)
					return [.. _updates];
			}
		}

		// Runs one analysis: reports a change and waits until the source has published, then lets queued posts finish.
		public async Task AnalyzeAsync()
		{
			_updated = new(TaskCreationOptions.RunContinuationsAsynchronously);
			_dispatcher.Invoke(Source.HandleProjectChanged);

			await _updated.Task.WaitAsync(s_timeout);
			await _dispatcher.InvokeAsync(() => { });
		}

		public async Task AnalyzeUntilQuietAsync()
		{
			// A project without a located diagnostic raises no per-document update; wait for the run through the project problems.
			var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			void OnChanged(object? sender, EventArgs e) => changed.TrySetResult();

			Source.ProjectProblemsChanged += OnChanged;
			ReportChange();

			try
			{
				await changed.Task.WaitAsync(s_timeout);
			}
			finally
			{
				Source.ProjectProblemsChanged -= OnChanged;
			}
		}

		public Task<ProjectCheckResult> CheckAsync(CancellationToken cancellationToken = default)
			=> _dispatcher.Invoke(() => Source.CheckAsync(cancellationToken));

		public void ReportChange()
			=> _dispatcher.Invoke(Source.HandleProjectChanged);

		// Runs an action on the dispatcher thread without waiting for it.
		public void Dispatch(Action action)
			=> _dispatcher.Post(action);

		// Lets the posts that follow a finished analysis run on the dispatcher thread.
		public async Task SettleAsync()
		{
			for (int i = 0; i < 3; i++)
			{
				await Task.Delay(50);
				await _dispatcher.InvokeAsync(() => { });
			}
		}

		public void Dispose()
		{
			_dispatcher.Invoke(Source.Dispose);
			_dispatcher.Dispose();
		}
	}

	[TestMethod]
	public async Task Check_ReadsTheOpenTexts_AndNamesTheFilesOfTheScript()
	{
		using var project = new NgProjectFixture();
		Dictionary<string, string> buffers = [];
		using var harness = new Harness(project, () => buffers);

		project.WriteScriptFile("Unused.txt", "nothing");

		ProjectCheckResult clean = await harness.CheckAsync();

		Assert.IsFalse(clean.IsStopped);
		Assert.IsFalse(clean.Problems.Any(problem => problem.Severity == DiagnosticSeverity.Error), string.Join("; ", clean.Problems));
		CollectionAssert.AreEquivalent(new[] { "script.txt", "english.txt" }, clean.Files.Select(file => Path.GetFileName(file).ToLowerInvariant()).ToArray());

		buffers[project.ScriptPath] = WithUnknownCommand(NgProjectFixture.ValidScript);

		ProjectCheckResult broken = await harness.CheckAsync();
		ScriptProblem error = broken.Problems.Single(problem => problem.Severity == DiagnosticSeverity.Error);

		Assert.IsTrue(broken.IsStopped);
		Assert.AreEqual(5, error.Range?.Start.Line);
		Assert.AreEqual(0, harness.Updates.Count, "What the source publishes by itself is another matter.");
	}

	[TestMethod]
	public async Task Checks_AndAnAnalysisOfTheTyping_DoNotEndEachOther()
	{
		using var project = new NgProjectFixture();

		project.WriteScript(WithUnknownCommand(NgProjectFixture.ValidScript));

		using var harness = new Harness(project);
		Task analysis = harness.AnalyzeAsync();
		ProjectCheckResult[] checks = await Task.WhenAll(harness.CheckAsync(), harness.CheckAsync()).WaitAsync(s_timeout);

		await analysis;
		Assert.IsTrue(checks.All(check => check.IsStopped));

		using var cancellation = new CancellationTokenSource();

		cancellation.Cancel();
		await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
		{
			try
			{
				await harness.CheckAsync(cancellation.Token);
			}
			catch (TaskCanceledException exception)
			{
				throw new OperationCanceledException(exception.Message, exception);
			}
		});
	}

	[TestMethod]
	public async Task Analysis_ErrorInTheScript_MarksItsLineAndReportsTheStop()
	{
		using var project = new NgProjectFixture();
		project.WriteScript(WithUnknownCommand(NgProjectFixture.ValidScript));
		using var harness = new Harness(project);

		await harness.AnalyzeAsync();

		DiagnosticsSnapshot snapshot = harness.Source.GetDiagnostics(DocumentUri.FromLocalPath(project.ScriptPath));
		Diagnostic error = snapshot.Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

		Assert.AreEqual("IrisScript", error.Source);

		string text = File.ReadAllText(project.ScriptPath);

		StringAssert.Contains(text.Substring(error.Range.Offset, Math.Max(error.Range.Length, 1)), "NoSuchCommand");

		ScriptProblem stopped = harness.Source.ProjectProblems.Single(problem => problem.Severity == DiagnosticSeverity.Information);

		Assert.AreEqual(DiagnosticSeverity.Information, stopped.Severity);
		StringAssert.Contains(stopped.Message, "Analysis stopped at script.txt, line ");
		StringAssert.Contains(stopped.Message, "other problems are hidden");
	}

	[TestMethod]
	public async Task Analysis_OpenBuffer_ReplacesTheFileOnDisk()
	{
		using var project = new NgProjectFixture();
		string edited = WithUnknownCommand(NgProjectFixture.ValidScript);
		using var harness = new Harness(project, () => new Dictionary<string, string> { [project.ScriptPath] = edited });

		await harness.AnalyzeAsync();

		DiagnosticsSnapshot snapshot = harness.Source.GetDiagnostics(DocumentUri.FromLocalPath(project.ScriptPath));
		Diagnostic error = snapshot.Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

		StringAssert.Contains(edited.Substring(error.Range.Offset, Math.Max(error.Range.Length, 1)), "NoSuchCommand");
		Assert.IsFalse(File.ReadAllText(project.ScriptPath).Contains("NoSuchCommand", StringComparison.Ordinal));
	}

	[TestMethod]
	public async Task Analysis_ErrorInAnUnopenedInclude_ReachesTheWorkspaceDiagnosticsOfThatFile()
	{
		using var project = new NgProjectFixture();
		project.WriteScript(NgProjectFixture.ValidScript.Replace("LoadCamera= 0,0,0,0,0,0,0\r\n[", "LoadCamera= 0,0,0,0,0,0,0\r\n#INCLUDE \"extra.txt\"\r\n[", StringComparison.Ordinal)
			+ "#INCLUDE \"extra.txt\"\r\n");
		project.WriteScriptFile("extra.txt", "NoSuchCommand= 1\r\n");
		using var harness = new Harness(project);

		await harness.AnalyzeAsync();

		string includePath = Path.Combine(project.ScriptFolder, "extra.txt");
		IReadOnlyDictionary<DocumentUri, IReadOnlyList<WorkspaceDiagnostic>> workspace = harness.Source.GetWorkspaceDiagnostics();
		KeyValuePair<DocumentUri, IReadOnlyList<WorkspaceDiagnostic>> entry = workspace.Single(pair => IsPath(pair.Key, includePath));

		Assert.AreEqual(DiagnosticSeverity.Error, entry.Value.Single().Severity);
		Assert.AreEqual(0, entry.Value.Single().Range.Start.Line);
	}

	// The compiler reads a file of UTF-8 without a byte-order mark as Windows-1252, the editor decodes the UTF-8; the squiggle is drawn in the text of the editor.
	private static void WriteUtf8Script(NgProjectFixture project, string levelLines)
		=> File.WriteAllBytes(project.ScriptPath, new UTF8Encoding(false).GetBytes(NgProjectFixture.ValidScript + "; arrow \u2192 and caf\u00e9\r\n" + levelLines));

	private static bool IsPath(DocumentUri documentUri, string path)
		=> string.Equals(documentUri.LocalPath, path, StringComparison.OrdinalIgnoreCase);

	private static string TextOfRange(string text, Diagnostic diagnostic)
		=> text.Substring(diagnostic.Range.Offset, diagnostic.Range.Length);

	[TestMethod]
	public async Task Analysis_WarningOfALineAfterNonAsciiUtf8Text_MarksTheLineOfTheEditorText()
	{
		using var project = new NgProjectFixture();
		WriteUtf8Script(project, "TriggerGroup= 22, 5, 406, 1, 2, 3\r\n");
		using var harness = new Harness(project);

		await harness.AnalyzeAsync();

		string editorText = ScriptTextFile.Read(project.ScriptPath);
		Diagnostic warning = harness.Source.GetDiagnostics(DocumentUri.FromLocalPath(project.ScriptPath)).Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Code == DiagnosticIds.ArrayPartialGroup);

		Assert.AreEqual("TriggerGroup= 22, 5, 406, 1, 2, 3", TextOfRange(editorText, warning));
	}

	[TestMethod]
	public async Task Analysis_TokenAfterAnEqualsSignOfAnIndentedLine_IsMarkedExactly()
	{
		using var project = new NgProjectFixture();
		WriteUtf8Script(project, "\tTriggerGroup= 1, 70000, 406, 1\r\n");
		using var harness = new Harness(project);

		await harness.AnalyzeAsync();

		string editorText = ScriptTextFile.Read(project.ScriptPath);
		Diagnostic error = harness.Source.GetDiagnostics(DocumentUri.FromLocalPath(project.ScriptPath)).Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

		Assert.AreEqual("70000", TextOfRange(editorText, error));
	}

	[TestMethod]
	public async Task Analysis_FileWithAByteThatWindows1252LeavesUndefined_StillMarksItsDiagnostics()
	{
		using var project = new NgProjectFixture();
		byte[] bytes = [.. Encoding.ASCII.GetBytes(NgProjectFixture.ValidScript + "; Z"), 0x9D, .. "\r\n\tTriggerGroup= 1, 70000, 406, 1\r\n"u8];

		File.WriteAllBytes(project.ScriptPath, bytes);
		using var harness = new Harness(project);

		await harness.AnalyzeAsync();

		// The editor opens such a file as Windows-1250, which reads one character per byte as the compiler does.
		string text = ScriptEncodings.Windows1252.GetString(bytes);
		Diagnostic error = harness.Source.GetDiagnostics(DocumentUri.FromLocalPath(project.ScriptPath)).Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

		Assert.AreEqual("70000", TextOfRange(text, error));
	}

	[TestMethod]
	public async Task Analysis_OpenFileReopenedAsWindows1252_MarksTheTokenOfThatText()
	{
		using var project = new NgProjectFixture();
		WriteUtf8Script(project, "\tTriggerGroup= 1, 70000, 406, 1\r\n");

		// The open document equals its file, so it is not a buffer; the editor reports its text, decoded as Windows-1252.
		string reopened = ScriptEncodings.Windows1252.GetString(File.ReadAllBytes(project.ScriptPath));
		using var harness = new Harness(project, getOpenTexts: () => new Dictionary<string, string> { [project.ScriptPath] = reopened });

		await harness.AnalyzeAsync();

		Diagnostic error = harness.Source.GetDiagnostics(DocumentUri.FromLocalPath(project.ScriptPath)).Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

		Assert.AreEqual("70000", TextOfRange(reopened, error));
	}

	[TestMethod]
	public async Task Analysis_OpenFileReopenedAsWindows1252_HasTheProblemsListPositionOfThatText()
	{
		using var project = new NgProjectFixture();
		WriteUtf8Script(project, "\tTriggerGroup= 1, 70000, 406, 1\r\n");

		// The open document equals its file, so it is no buffer and the workspace list reads it; the editor holds the Windows-1252 text.
		string reopened = ScriptEncodings.Windows1252.GetString(File.ReadAllBytes(project.ScriptPath));
		using var harness = new Harness(project, getOpenTexts: () => new Dictionary<string, string> { [project.ScriptPath] = reopened });

		await harness.AnalyzeAsync();

		WorkspaceDiagnostic entry = harness.Source.GetWorkspaceDiagnostics().Single(pair => IsPath(pair.Key, project.ScriptPath)).Value.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

		string[] lines = reopened.Split("\r\n");
		int line = Array.FindIndex(lines, text => text.Contains("70000", StringComparison.Ordinal));
		int column = lines[line].IndexOf("70000", StringComparison.Ordinal);

		Assert.AreEqual(new TextPosition(line, column), entry.Range.Start);
		Assert.AreEqual(new TextPosition(line, column + "70000".Length), entry.Range.End);
	}

	[TestMethod]
	public async Task Analysis_UnopenedUtf8Include_HasTheWorkspacePositionOfTheEditorText()
	{
		using var project = new NgProjectFixture();
		project.WriteScript(NgProjectFixture.ValidScript.Replace("LoadCamera= 0,0,0,0,0,0,0\r\n[", "LoadCamera= 0,0,0,0,0,0,0\r\n#INCLUDE \"extra.txt\"\r\n[", StringComparison.Ordinal)
			+ "#INCLUDE \"extra.txt\"\r\n");
		string include = "; \u2192 \u2192\r\n\tKey= 4, Caf\u00e9 \u2192, 70000, 2, 3, 4, 5, 6\r\n";

		File.WriteAllBytes(Path.Combine(project.ScriptFolder, "extra.txt"), new UTF8Encoding(false).GetBytes(include));
		using var harness = new Harness(project);

		await harness.AnalyzeAsync();

		string includePath = Path.Combine(project.ScriptFolder, "extra.txt");
		WorkspaceDiagnostic entry = harness.Source.GetWorkspaceDiagnostics().Single(pair => IsPath(pair.Key, includePath)).Value.Single();

		// The marked argument holds non-ASCII text, so its end moves with the characters of the editor text (the compiler counts its bytes).
		string line = include.Split("\r\n")[1];
		int start = line.IndexOf("Caf", StringComparison.Ordinal);

		Assert.AreEqual(new TextPosition(1, start), entry.Range.Start);
		Assert.AreEqual("Caf\u00e9 \u2192", line[entry.Range.Start.Character..entry.Range.End.Character]);
	}

	[TestMethod]
	public async Task Analysis_OpenDocument_IsLeftOutOfTheWorkspaceDiagnostics()
	{
		using var project = new NgProjectFixture();
		string edited = WithUnknownCommand(NgProjectFixture.ValidScript);
		using var harness = new Harness(project, () => new Dictionary<string, string> { [project.ScriptPath] = edited });

		await harness.AnalyzeAsync();

		Assert.AreEqual(0, harness.Source.GetWorkspaceDiagnostics().Count(pair => IsPath(pair.Key, project.ScriptPath)));
	}

	[TestMethod]
	public async Task Analysis_DiagnosticWithoutALine_IsAProjectProblemWithoutASquiggle()
	{
		using var project = new NgProjectFixture();
		Directory.Delete(project.ScriptFolder, recursive: true);
		using var harness = new Harness(project);

		await harness.AnalyzeUntilQuietAsync();

		Assert.IsTrue(harness.Source.ProjectProblems.Any(problem => problem.Range is null && problem.Severity == DiagnosticSeverity.Error));
		Assert.AreEqual(0, harness.Updates.Count);
	}

	[TestMethod]
	public async Task Analysis_ValidProject_HasNoDiagnostics()
	{
		using var project = new NgProjectFixture();
		var provider = new ObservingProvider();
		using var harness = new Harness(project, provider: provider);

		harness.ReportChange();
		await provider.WaitForCallAsync(1);
		await harness.SettleAsync();

		Assert.AreEqual(0, harness.Source.GetDiagnostics(DocumentUri.FromLocalPath(project.ScriptPath)).Diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
		Assert.IsFalse(harness.Source.ProjectProblems.Any(problem => problem.Severity == DiagnosticSeverity.Error));
	}

	[TestMethod]
	public async Task Analysis_IgnoresTheBuildOnlyNgCenterOption()
	{
		using var project = new NgProjectFixture();
		project.WriteScript(WithUnknownCommand(NgProjectFixture.ValidScript));
		var factory = new IrisScriptBuilderFactory(() => new IrisScriptBuildSettings(UseNgCenter: true));
		using var harness = new Harness(project);

		await harness.AnalyzeAsync();

		Assert.AreEqual(IrisScriptIds.NgCenterBuilder, factory.GetEffectiveBuilderId(IrisScriptIds.NgScripterBuilder));
		Assert.AreEqual("IrisScript", harness.Source.GetDiagnostics(DocumentUri.FromLocalPath(project.ScriptPath)).Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Source);
	}

	[TestMethod]
	public async Task Analysis_CanceledResult_KeepsThePreviousDiagnostics()
	{
		using var project = new NgProjectFixture();
		project.WriteScript(WithUnknownCommand(NgProjectFixture.ValidScript));
		var provider = new ObservingProvider();
		using var harness = new Harness(project, provider: provider);

		harness.ReportChange();
		await provider.WaitForCallAsync(1);
		await harness.SettleAsync();

		DocumentUri script = DocumentUri.FromLocalPath(project.ScriptPath);
		int before = harness.Source.GetDiagnostics(script).Diagnostics.Count;

		Assert.AreEqual(1, before);

		provider.ReturnCanceled = true;
		harness.ReportChange();
		await provider.WaitForCallAsync(2);
		await harness.SettleAsync();

		Assert.AreEqual(before, harness.Source.GetDiagnostics(script).Diagnostics.Count);
	}

	[TestMethod]
	public void CreateStoppedNote_SuccessfulAnalysis_ReturnsNull()
		=> Assert.IsNull(NgScripterDiagnosticsSource.CreateStoppedNote(new DiagnosticsResult { Generation = 1, Success = true, Diagnostics = [], Log = string.Empty }));

	[TestMethod]
	public void CreateStoppedNote_AnalysisThatReachedTheComposition_ReturnsNull()
	{
		var diagnostics = new[] { new CompilerDiagnostic { Code = DiagnosticIds.UnknownCommand, Severity = global::IrisScript.DiagnosticSeverity.Error, Message = "a", LineNumber = 1, SourceFile = @"C:\s\script.txt" } };

		Assert.IsNull(NgScripterDiagnosticsSource.CreateStoppedNote(new DiagnosticsResult { Generation = 1, Success = false, ReachedComposition = true, Diagnostics = diagnostics, Log = string.Empty }));
	}

	[TestMethod]
	public void CreateStoppedNote_SeveralErrors_NamesTheLastOne()
	{
		var diagnostics = new[]
		{
			new CompilerDiagnostic { Code = DiagnosticIds.UnknownCommand, Severity = global::IrisScript.DiagnosticSeverity.Error, Message = "a", LineNumber = 1, SourceFile = @"C:\s\script.txt" },
			new CompilerDiagnostic { Code = DiagnosticIds.UnknownCommand, Severity = global::IrisScript.DiagnosticSeverity.Error, Message = "b", LineNumber = 2, SourceFile = @"C:\s\inc.txt" }
		};

		ScriptProblem? note = NgScripterDiagnosticsSource.CreateStoppedNote(new DiagnosticsResult { Generation = 1, Success = false, Diagnostics = diagnostics, Log = string.Empty });

		Assert.AreEqual("Analysis stopped at inc.txt, line 2; other problems are hidden.", note?.Message);
	}

	[TestMethod]
	public void CreateStoppedNote_OneLocatedError_NamesTheFileAndTheLine()
	{
		var diagnostics = new[]
		{
			new CompilerDiagnostic { Code = DiagnosticIds.ScriptFolderGuessed, Severity = global::IrisScript.DiagnosticSeverity.Warning, Message = "w" },
			new CompilerDiagnostic { Code = DiagnosticIds.UnknownCommand, Severity = global::IrisScript.DiagnosticSeverity.Error, Message = "a", LineNumber = 7, SourceFile = @"C:\s\inc.txt" }
		};

		ScriptProblem? note = NgScripterDiagnosticsSource.CreateStoppedNote(new DiagnosticsResult { Generation = 1, Success = false, Diagnostics = diagnostics, Log = string.Empty });

		Assert.IsNotNull(note);
		Assert.AreEqual("Analysis stopped at inc.txt, line 7; other problems are hidden.", note.Message);
		Assert.AreEqual(@"C:\s\inc.txt", note.FilePath);
	}

	[TestMethod]
	public void CreateStoppedNote_ErrorWithoutALocation_DoesNotRepeatItsMessage()
	{
		var diagnostics = new[] { new CompilerDiagnostic { Code = DiagnosticIds.OptionPathNotFound, Severity = global::IrisScript.DiagnosticSeverity.Error, Message = "The script folder is missing." } };

		ScriptProblem? note = NgScripterDiagnosticsSource.CreateStoppedNote(new DiagnosticsResult { Generation = 1, Success = false, Diagnostics = diagnostics, Log = string.Empty });

		Assert.AreEqual("Analysis stopped at the error above; other problems are hidden.", note?.Message);
		Assert.IsFalse(note!.Message.Contains("script folder", StringComparison.Ordinal));
		Assert.IsNull(note.FilePath);
	}

	[TestMethod]
	public void CreateStoppedNote_CarriesTheCodeOfTheStoppingDiagnostic()
	{
		var diagnostics = new[]
		{
			new CompilerDiagnostic { Code = DiagnosticIds.UnknownCommand, Severity = global::IrisScript.DiagnosticSeverity.Error, Message = "Unknown command NoSuchCommand=", LineNumber = 3, SourceFile = @"C:\s\script.txt" },
			new CompilerDiagnostic { Code = DiagnosticIds.OptionPathNotFound, Severity = global::IrisScript.DiagnosticSeverity.Error, Message = "The script folder is missing." }
		};

		foreach (CompilerDiagnostic stop in diagnostics.Reverse())
		{
			ScriptProblem? note = NgScripterDiagnosticsSource.CreateStoppedNote(new DiagnosticsResult { Generation = 1, Success = false, Diagnostics = [stop], Log = string.Empty });

			Assert.IsNotNull(note?.Code);
			Assert.AreEqual(stop.Code, note.Code);
		}
	}

	[TestMethod]
	public async Task Analysis_Diagnostics_CarryTheirStableCode()
	{
		using var project = new NgProjectFixture();
		project.WriteScript(WithUnknownCommand(NgProjectFixture.ValidScript));
		using var harness = new Harness(project);

		await harness.AnalyzeAsync();

		Diagnostic error = harness.Source.GetDiagnostics(DocumentUri.FromLocalPath(project.ScriptPath)).Diagnostics.Single(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

		Assert.IsNotNull(error.Code);
		Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(error.Code, "^IRIS[0-9]{4}$"), error.Code);
	}

	[TestMethod]
	public async Task Analysis_ProjectProblem_CarriesItsCode()
	{
		using var project = new NgProjectFixture();
		Directory.Delete(project.ScriptFolder, recursive: true);
		using var harness = new Harness(project);

		await harness.AnalyzeUntilQuietAsync();

		ScriptProblem problem = harness.Source.ProjectProblems.First(candidate => candidate.Severity == DiagnosticSeverity.Error);

		Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(problem.Code ?? string.Empty, "^IRIS[0-9]{4}$"), problem.Code);
	}

	[TestMethod]
	public async Task Analysis_ARunThatAChangeSupersededAfterItsHook_PublishesNoProjectProblems()
	{
		using var project = new NgProjectFixture();
		var superseded = new global::IrisScript.CompilerDiagnostic { Code = DiagnosticIds.OptionPathNotFound, Severity = global::IrisScript.DiagnosticSeverity.Error, Message = "from the superseded run" };
		var provider = new ScriptedProvider(
			new DiagnosticsResult { Generation = 1, Success = false, Diagnostics = [superseded], Log = string.Empty },
			new DiagnosticsResult { Generation = 2, Success = true, ReachedComposition = true, Diagnostics = [], Log = string.Empty });
		using var harness = new Harness(project, provider: provider);
		var seen = new List<string>();

		harness.Source.ProjectProblemsChanged += (_, _) =>
		{
			lock (seen)
				seen.AddRange(harness.Source.ProjectProblems.Select(problem => problem.Message));
		};

		harness.ReportChange();
		await provider.WaitForCallAsync(1);

		// The dispatcher is busy while the first run finishes and posts its problems; the change that supersedes the run is reported then,
		// so the post finds the run superseded.
		harness.Dispatch(() =>
		{
			provider.ReleaseFirstCall();
			Thread.Sleep(300);
			harness.Source.HandleProjectChanged();
		});

		await harness.SettleAsync();
		await provider.WaitForCallAsync(2);
		await harness.SettleAsync();

		lock (seen)
			Assert.IsFalse(seen.Contains("from the superseded run"));
	}

	// A provider that answers each call with the next result it was given; the first answer waits until it is released.
	private sealed class ScriptedProvider(params DiagnosticsResult[] results) : NgDiagnosticsProvider
	{
		private readonly TaskCompletionSource _gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
		private readonly List<TaskCompletionSource> _calls = [.. results.Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously))];
		private int _count;

		public Task WaitForCallAsync(int number)
			=> _calls[number - 1].Task.WaitAsync(s_timeout);

		public void ReleaseFirstCall()
			=> _gate.TrySetResult();

		public async Task<DiagnosticsResult> GetDiagnosticsAsync(IrisScriptCompilerOptions options, IReadOnlyDictionary<string, string>? dirtyFiles = null, CancellationToken cancellationToken = default)
		{
			int number = Interlocked.Increment(ref _count);
			DiagnosticsResult result = results[Math.Min(number, results.Length) - 1];

			if (number <= _calls.Count)
				_calls[number - 1].TrySetResult();

			if (number == 1)
				await _gate.Task.ConfigureAwait(false);

			return result;
		}
	}

	// A provider over the real compiler host that counts its calls and can answer with a canceled result.
	private sealed class ObservingProvider : NgDiagnosticsProvider, IDisposable
	{
		private readonly CompilationHost _host = new();
		private readonly List<TaskCompletionSource> _calls = [new(TaskCreationOptions.RunContinuationsAsynchronously), new(TaskCreationOptions.RunContinuationsAsynchronously)];
		private int _count;

		public bool ReturnCanceled { get; set; }

		public Task WaitForCallAsync(int number)
			=> _calls[number - 1].Task.WaitAsync(s_timeout);

		public async Task<DiagnosticsResult> GetDiagnosticsAsync(IrisScriptCompilerOptions options, IReadOnlyDictionary<string, string>? dirtyFiles = null, CancellationToken cancellationToken = default)
		{
			int number = Interlocked.Increment(ref _count);

			try
			{
				if (ReturnCanceled)
					return new DiagnosticsResult { Generation = number, Success = false, IsCanceled = true, Diagnostics = [], Log = string.Empty };

				return await _host.GetDiagnosticsAsync(options, dirtyFiles, cancellationToken);
			}
			finally
			{
				if (number <= _calls.Count)
					_calls[number - 1].TrySetResult();
			}
		}

		public void Dispose()
			=> _host.Dispose();
	}
}
