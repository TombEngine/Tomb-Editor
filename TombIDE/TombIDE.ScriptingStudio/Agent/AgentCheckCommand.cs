using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Editor.Problems;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Building;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Features.Problems;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The command that runs the checks of the script for an agent (<c>script.check</c>): it waits until the analysis of the languages has caught up with the text of the open files,
/// then reads the problems as the Problems list holds them. A project-scoped slice that registers its command with the command host.
/// </summary>
/// <remarks>
/// <para>
/// The languages check the script all the time (a language server analyzes every open file as it changes, and the files on the disk as it finds them), so an agent that wrote a file
/// needs the moment at which the problems describe its text. A file is current when the diagnostics of its language name the version of the text that the editor holds; a language
/// that names no version gives no such moment, so the check also waits until the Problems list has been quiet for a short time. Both waits end at the time limit, and the answer then
/// names the files that are not current.
/// </para>
/// <para>
/// The compiler of an engine that compiles its script is not run here: it writes the compiled script and saves every modified file first, so it stays the build (<c>build.start</c>),
/// which the user allows on its own. The problems of the last build are in the list, so they are part of the answer.
/// </para>
/// </remarks>
internal sealed class AgentCheckCommand(
	CommandHost host,
	DocumentSession documents,
	ProblemsService problems,
	BuildService build,
	AgentDocumentWriter writer,
	ScriptWorkspace workspace,
	IUiDispatcher dispatcher) : IStudioStartupStep, IDisposable
{
	/// <summary>The time limit of a check when the agent names none, in seconds.</summary>
	internal const int DefaultTimeoutSeconds = 10;

	/// <summary>The most problems that a check lists when the agent names no limit.</summary>
	internal const int DefaultMaxProblems = 100;

	private const int MaxTimeoutSeconds = 60;
	private const int MaxProblemsLimit = 500;
	private const int MaxListedFiles = 200;

	private static readonly TimeSpan s_quietPeriod = TimeSpan.FromMilliseconds(750);
	private static readonly TimeSpan s_pollInterval = TimeSpan.FromMilliseconds(100);

	private IDisposable? _registration;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_registration = host.Register("studio.agent.check", [CreateCommand()]);

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _registration?.Dispose();

	/// <summary>
	/// Creates the command; it reads none of the services, so the command reference makes it without a studio.
	/// </summary>
	/// <returns>The command.</returns>
	internal CommandDescriptor CreateCommand()
		=> CommandDescriptor
			.Create<CheckScriptArguments, CheckScriptResult>(AgentCommandIds.CheckScript, CommandKind.Query, CheckAsync)
			.WithTitle("Check the Script")
			.WithCategory("Build")
			.WithDescription(
				"Runs the checks of the script and answers their problems: it waits until the language analysis has caught up with the text of the open files (the files that "
				+ "editor.applyChange, files.write and files.create wrote are open), then lists the errors and warnings of the named files or of the whole script, with counts per file. "
				+ "Call it after a write, before the user plays the game. It writes nothing; the compiler of an engine that has one runs only with build.start.");

	private async Task<CheckScriptResult> CheckAsync(CheckScriptArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		if (arguments.TimeoutSeconds is < 1 or > MaxTimeoutSeconds)
			throw new CommandInvalidArgumentsException($"timeoutSeconds must be from 1 to {MaxTimeoutSeconds}.");

		if (arguments.MaxProblems is < 1 or > MaxProblemsLimit)
			throw new CommandInvalidArgumentsException($"maxProblems must be from 1 to {MaxProblemsLimit}.");

		DocumentUriComparer comparer = documents.IdentityPolicy.Comparer;
		HashSet<DocumentUri>? named = arguments.Paths is { Length: > 0 } paths ? new([.. paths.Select(path => DocumentUri.FromLocalPath(writer.Resolve(path)))], comparer) : null;

		// The documents whose analysis is waited for: the open files that were named, or every open file of the script folder.
		List<DocumentUri> open = [.. documents.Layout.Groups.SelectMany(static group => group.Tabs).Select(static tab => tab.DocumentUri).Distinct(comparer).Where(uri => named?.Contains(uri) ?? IsInScriptFolder(uri))];

		foreach (DocumentUri uri in open)
			_ = await documents.PublishPendingEditsAsync(uri, cancellationToken).ConfigureAwait(true);

		HashSet<DocumentUri> pending = await WaitAsync(open, TimeSpan.FromSeconds(arguments.TimeoutSeconds), cancellationToken).ConfigureAwait(true);

		return Report(arguments, named, open, pending);
	}

	// Waits until every document is current and the list has been quiet, or the time is up; answers the documents that are still not current.
	private async Task<HashSet<DocumentUri>> WaitAsync(List<DocumentUri> open, TimeSpan timeout, CancellationToken cancellationToken)
	{
		long lastChange = Stopwatch.GetTimestamp();
		void HandleChanged(object? sender, EventArgs e) => lastChange = Stopwatch.GetTimestamp();

		long started = Stopwatch.GetTimestamp();
		HashSet<DocumentUri> pending = new(documents.IdentityPolicy.Comparer);

		problems.Tracker.Changed += HandleChanged;

		try
		{
			while (true)
			{
				pending.Clear();
				pending.UnionWith(open.Where(uri => !IsCurrent(uri)));

				if ((pending.Count == 0 && Stopwatch.GetElapsedTime(lastChange) >= s_quietPeriod) || Stopwatch.GetElapsedTime(started) >= timeout)
					break;

				await Task.Delay(s_pollInterval, cancellationToken).ConfigureAwait(true);
			}

			// The Problems list takes in what the languages reported at background priority, so the answer reads it after that work.
			await YieldToBackgroundAsync().ConfigureAwait(true);
		}
		finally
		{
			problems.Tracker.Changed -= HandleChanged;
		}

		return pending;
	}

	// A document is current when the diagnostics of its language name the version of the text that the editor holds; a language that names no version, or no diagnostics at all, cannot say.
	private bool IsCurrent(DocumentUri uri)
	{
		if (!documents.Store.TryGetSnapshot(uri, out DocumentSnapshot? snapshot) || uri.LocalPath is not { } path)
			return true;

		if (documents.BindingOfPath(path) is not { HasFeatures: true } binding || binding.GetFeatures().Features.DiagnosticsSource is not { } source)
			return true;

		return source.GetDiagnostics(uri).Version is not { } version || version >= snapshot.Version;
	}

	private Task YieldToBackgroundAsync()
	{
		var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		dispatcher.Post(done.SetResult, UiDispatcherPriority.Background);

		return done.Task;
	}

	private CheckScriptResult Report(CheckScriptArguments arguments, HashSet<DocumentUri>? named, List<DocumentUri> open, HashSet<DocumentUri> pending)
	{
		DocumentUriComparer comparer = documents.IdentityPolicy.Comparer;
		DiagnosticSeverity least = arguments.IncludeWarnings ? DiagnosticSeverity.Warning : DiagnosticSeverity.Error;

		List<ProblemEntry> entries = [.. problems.GetDistinctEntries().Where(entry => (entry.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning) && (named?.Contains(entry.DocumentUri) ?? true))];
		Dictionary<DocumentUri, (int Errors, int Warnings)> counts = new(comparer);

		foreach (ProblemEntry entry in entries)
		{
			(int errors, int warnings) = counts.GetValueOrDefault(entry.DocumentUri);

			counts[entry.DocumentUri] = entry.Severity == DiagnosticSeverity.Error ? (errors + 1, warnings) : (errors, warnings + 1);
		}

		IEnumerable<DocumentUri> listed = named ?? counts.Keys.Concat(open).Distinct(comparer);
		List<CheckedFile> files = [.. listed.Take(MaxListedFiles).Select(uri => Describe(uri, counts.GetValueOrDefault(uri), open, pending))];

		List<ProblemEntry> shown = [.. entries.Where(entry => entry.Severity <= least)
			.OrderBy(static entry => entry.Severity)
			.ThenBy(entry => Relative(entry.DocumentUri), StringComparer.OrdinalIgnoreCase)
			.ThenBy(static entry => entry.Range.Start.Line)
			.ThenBy(static entry => entry.Range.Start.Character)];

		List<CheckedProblem> listedProblems = [.. shown.Take(arguments.MaxProblems).Select(entry => new CheckedProblem(
			Relative(entry.DocumentUri),
			entry.Range.Start.Line,
			entry.Range.Start.Character,
			entry.Severity.ToString(),
			entry.Message,
			entry.Code,
			entry.Source))];

		int errorCount = entries.Count(static entry => entry.Severity == DiagnosticSeverity.Error);
		int warningCount = entries.Count - errorCount;

		return new CheckScriptResult(errorCount, warningCount, files, listedProblems, shown.Count > listedProblems.Count, build.HasBuilders, Summarize(errorCount, warningCount, pending));
	}

	private CheckedFile Describe(DocumentUri uri, (int Errors, int Warnings) count, List<DocumentUri> open, HashSet<DocumentUri> pending)
	{
		string analysis = !open.Contains(uri, documents.IdentityPolicy.Comparer) ? "Closed" : pending.Contains(uri) ? "Pending" : "Current";
		long? version = documents.Layout.FindTab(uri) is not null && documents.Store.TryGetSnapshot(uri, out DocumentSnapshot? snapshot) ? snapshot.Version : null;

		return new CheckedFile(Relative(uri), count.Errors, count.Warnings, analysis, version);
	}

	private string Summarize(int errors, int warnings, HashSet<DocumentUri> pending)
	{
		string found = errors == 0 && warnings == 0 ? "The checks found no error and no warning." : $"The checks found {errors} error(s) and {warnings} warning(s).";

		return pending.Count == 0
			? found
			: found + $" The analysis did not catch up with {pending.Count} file(s) in time ({string.Join(", ", pending.Select(Relative))}); check again.";
	}

	private bool IsInScriptFolder(DocumentUri uri)
		=> uri.LocalPath is { } path && ScriptFolderPaths.Resolve(workspace.ScriptFolder, path, out _) == ScriptPathOutcome.Inside;

	private string Relative(DocumentUri uri)
		=> uri.LocalPath is { } path ? writer.Relative(path) : uri.ToString();
}
