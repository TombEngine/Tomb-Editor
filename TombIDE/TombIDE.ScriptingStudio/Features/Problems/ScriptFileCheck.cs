using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.LanguageFeatures.Diagnostics;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Diagnostics;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting.Building;
using TombLib.Scripting.Languages;

namespace TombIDE.ScriptingStudio.Features.Problems;

/// <summary>
/// Checks script files that are named, open or not, as far as their languages can, and says which ones were not checked.
/// </summary>
/// <remarks>
/// <para>
/// A language that answers a request is asked, for one file or for the whole script. A language that checks the open files by itself is waited for; what it says of the closed ones names no text, so
/// those count as not checked.
/// </para>
/// <para>
/// A closed file is not lent to the Lua language server for the length of a check. The server says nothing when it finds no problem and does not tell when it is done, so a clean file could not be told from
/// one that is still checked. The Problems list would also lose the lines of the file: the provider drops them when the document closes, and the server sends them again only when they are different.
/// </para>
/// </remarks>
/// <param name="documents">The documents of the project.</param>
/// <param name="files">Finds and reads the files.</param>
/// <param name="analysis">Waits for the languages that check by themselves.</param>
/// <param name="logger">The logger.</param>
internal sealed class ScriptFileCheck(DocumentSession documents, ScriptFileRules files, ProblemsAnalysisState analysis, ILogger<ScriptFileCheck> logger)
{
	/// <summary>
	/// Checks files.
	/// </summary>
	/// <param name="paths">The files: full paths, or paths that start at the script folder.</param>
	/// <param name="limit">The longest wait.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>What was found, and which files were not checked.</returns>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	public async Task<StudioScriptCheck> CheckAsync(IReadOnlyList<string> paths, TimeSpan limit, CancellationToken cancellationToken)
	{
		var run = new Run(limit, cancellationToken);

		using (run.Limit)
		{
			await documents.PublishAllPendingEditsAsync(cancellationToken).ConfigureAwait(true);

			List<NamedFile> named = [];

			foreach (string path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
			{
				if (files.Resolve(path).FullPath is not { } file || !File.Exists(file))
					run.LeaveOut(path, StudioUncheckedReason.Missing);
				else if (files.FindScript(file) is null)
					run.LeaveOut(path, StudioUncheckedReason.NoChecks);
				else
					named.Add(new NamedFile(path, file));
			}

			foreach (IGrouping<ActiveBinding, NamedFile> group in named.GroupBy(file => documents.BindingOfPath(file.FullPath)!))
			{
				try
				{
					await CheckAsync(group.Key, [.. group], run).ConfigureAwait(true);
				}
				catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
				{
					run.LeaveOutRest(group, StudioUncheckedReason.NotInTime);
				}
			}

			cancellationToken.ThrowIfCancellationRequested();

			return new StudioScriptCheck(run.Problems) { Unchecked = run.Unchecked };
		}
	}

	private Task CheckAsync(ActiveBinding binding, NamedFile[] named, Run run)
	{
		LanguageFeatures features = binding.GetFeatures().Features;
		string source = binding.Language.DisplayName;

		if (features.ProjectCheck is { } project)
			return CheckProjectAsync(project, named, run);

		if (features.Diagnostics is { } provider)
			return AskAsync(provider, source, named, run);

		if (features.DiagnosticsSource is { } diagnostics)
			return WaitAsync(diagnostics, source, named, run);

		run.LeaveOutRest(named, StudioUncheckedReason.NoChecks);

		return Task.CompletedTask;
	}

	private async Task CheckProjectAsync(IProjectCheck project, NamedFile[] named, Run run)
	{
		ProjectCheckResult result;

		try
		{
			// A compiler looks at the token only now and then.
			result = await project.CheckAsync(run.Limit.Token).WaitAsync(run.Limit.Token).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not (OperationCanceledException or OutOfMemoryException))
		{
			logger.LogWarning(exception, "The script could not be checked.");
			run.LeaveOutRest(named, StudioUncheckedReason.Failed);

			return;
		}

		foreach (NamedFile file in named)
		{
			if (!result.Files.Contains(file.FullPath, StringComparer.OrdinalIgnoreCase))
				run.LeaveOut(file.Name, StudioUncheckedReason.NotUsed);
			else if (result.IsStopped)
				run.LeaveOut(file.Name, StudioUncheckedReason.Stopped);
		}

		// The error at which the check ended says why a file was not checked, whichever file it is in.
		run.Problems.AddRange(result.Problems.Where(problem => (result.IsStopped && problem.Severity == DiagnosticSeverity.Error) || named.Any(file => IsSame(file, problem.FilePath))));
	}

	private async Task AskAsync(IDiagnosticsProvider provider, string source, NamedFile[] named, Run run)
	{
		foreach (NamedFile file in named)
		{
			run.Limit.Token.ThrowIfCancellationRequested();

			if ((await files.ReadAsync(file.FullPath, run.Limit.Token).ConfigureAwait(true)).File is not { } text)
			{
				run.LeaveOut(file.Name, StudioUncheckedReason.Failed);
				continue;
			}

			try
			{
				var request = new DiagnosticsRequest(DocumentUri.FromLocalPath(file.FullPath), text.Text);
				IReadOnlyList<Diagnostic> found = await Task.Run(() => provider.GetDiagnosticsAsync(request, run.Limit.Token), run.Limit.Token).WaitAsync(run.Limit.Token).ConfigureAwait(true);

				run.Add(file, text.Text, found, source);
			}
			catch (Exception exception) when (exception is not (OperationCanceledException or OutOfMemoryException))
			{
				logger.LogWarning(exception, "The file {File} could not be checked.", file.FullPath);
				run.LeaveOut(file.Name, StudioUncheckedReason.Failed);
			}
		}
	}

	private async Task WaitAsync(IDiagnosticsSource source, string name, NamedFile[] named, Run run)
	{
		foreach (NamedFile closed in named.Where(file => !IsOpen(file)))
			run.LeaveOut(closed.Name, StudioUncheckedReason.NotOpen);

		NamedFile[] open = [.. named.Where(IsOpen)];

		if (open.Length == 0)
			return;

		_ = await analysis.WaitUntilCurrentAsync([.. open.Select(static file => DocumentUri.FromLocalPath(file.FullPath))], run.Remaining, run.Cancellation).ConfigureAwait(true);

		foreach (NamedFile file in open)
		{
			var uri = DocumentUri.FromLocalPath(file.FullPath);
			DiagnosticsSnapshot found = source.GetDiagnostics(uri);

			// The user can have closed the tab during the wait.
			if (!documents.Store.TryGetSnapshot(uri, out DocumentSnapshot? now))
				run.LeaveOut(file.Name, StudioUncheckedReason.NotOpen);
			else if (found.Version is { } version && version < now.Version)
				run.LeaveOut(file.Name, StudioUncheckedReason.NotInTime);
			else
			{
				if (found.Version is null)
					run.LeaveOut(file.Name, StudioUncheckedReason.NotConfirmed);

				run.Add(file, now.Content, found.Diagnostics, name);
			}
		}
	}

	private bool IsOpen(NamedFile file)
		=> documents.Layout.FindTab(DocumentUri.FromLocalPath(file.FullPath)) is not null;

	private static bool IsSame(NamedFile file, string? path)
		=> string.Equals(file.FullPath, path, StringComparison.OrdinalIgnoreCase);

	/// <summary>A file as the caller named it, and where it is.</summary>
	private sealed record NamedFile(string Name, string FullPath);

	/// <summary>What one check has found so far.</summary>
	private sealed class Run
	{
		private readonly long _started = Stopwatch.GetTimestamp();
		private readonly TimeSpan _longest;
		private readonly HashSet<string> _done = [];

		public Run(TimeSpan limit, CancellationToken cancellationToken)
		{
			_longest = limit;
			Cancellation = cancellationToken;
			Limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			Limit.CancelAfter(TimeSpan.FromMilliseconds(Math.Min(limit.TotalMilliseconds, int.MaxValue)));
		}

		public CancellationToken Cancellation { get; }

		public CancellationTokenSource Limit { get; }

		public TimeSpan Remaining => _longest - Stopwatch.GetElapsedTime(_started) is { Ticks: > 0 } rest ? rest : TimeSpan.Zero;

		public List<ScriptProblem> Problems { get; } = [];

		public List<StudioUncheckedScript> Unchecked { get; } = [];

		public void Add(NamedFile file, string text, IReadOnlyList<Diagnostic> found, string source)
		{
			TextLineMap lines = TextLineMap.Build(text);

			_ = _done.Add(file.Name);
			Problems.AddRange(found.Select(diagnostic => new ScriptProblem(
				file.FullPath,
				diagnostic.Range.FitsWithin(lines.TextLength) ? lines.GetPositionRange(diagnostic.Range) : null,
				diagnostic.Severity,
				diagnostic.Message,
				source,
				diagnostic.Code)));
		}

		public void LeaveOut(string name, StudioUncheckedReason reason)
			=> Unchecked.Add(new StudioUncheckedScript(name, reason));

		// The files of a language that was asked file by file can be done in part.
		public void LeaveOutRest(IEnumerable<NamedFile> named, StudioUncheckedReason reason)
		{
			foreach (NamedFile file in named.Where(file => !_done.Contains(file.Name) && Unchecked.All(other => other.Path != file.Name)))
				LeaveOut(file.Name, reason);
		}
	}
}
