using Nickelony.CodeKit.Documents;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombLib.Scripting;

namespace TombIDE.ScriptingStudio.Features.Problems;

/// <summary>
/// Tells whether the problems of the open documents describe the text that the editors hold now, and waits for that moment.
/// </summary>
/// <remarks>
/// The languages check the script all the time (a language server analyzes every open file as it changes, and the files on the disk as it finds them). A document is current when the diagnostics of its
/// language name the version of the text that the editor holds; a language that names no version gives no such moment, so the wait also lasts until the Problems list has been quiet for a short time.
/// </remarks>
internal sealed class ProblemsAnalysisState(DocumentSession documents, ProblemsService problems, IUiDispatcher dispatcher)
{
	private static readonly TimeSpan s_quietPeriod = TimeSpan.FromMilliseconds(750);
	private static readonly TimeSpan s_pollInterval = TimeSpan.FromMilliseconds(100);

	/// <summary>
	/// Tells whether the problems of an open document are those of its text.
	/// </summary>
	/// <param name="uri">The document.</param>
	/// <returns><see langword="false"/> while the analysis is behind; <see langword="true"/> also for a language that names no version, or has no diagnostics at all, because it cannot say.</returns>
	public bool IsCurrent(DocumentUri uri)
	{
		if (!documents.Store.TryGetSnapshot(uri, out DocumentSnapshot? snapshot) || uri.LocalPath is not { } path)
			return true;

		if (documents.BindingOfPath(path) is not { HasFeatures: true } binding || binding.GetFeatures().Features.DiagnosticsSource is not { } source)
			return true;

		return source.GetDiagnostics(uri).Version is not { } version || version >= snapshot.Version;
	}

	/// <summary>
	/// Hands the typing of the editors over, then waits until every document is current and the Problems list has been quiet, or the time is up.
	/// </summary>
	/// <param name="open">The open documents that are waited for.</param>
	/// <param name="timeout">The longest wait.</param>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>The documents that are still not current.</returns>
	public async Task<HashSet<DocumentUri>> WaitUntilCurrentAsync(IReadOnlyCollection<DocumentUri> open, TimeSpan timeout, CancellationToken cancellationToken)
	{
		foreach (DocumentUri uri in open)
			_ = await documents.PublishPendingEditsAsync(uri, cancellationToken).ConfigureAwait(true);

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

			// The Problems list takes in what the languages reported at background priority, so the caller reads it after that work.
			await YieldToBackgroundAsync().ConfigureAwait(true);
		}
		finally
		{
			problems.Tracker.Changed -= HandleChanged;
		}

		return pending;
	}

	private Task YieldToBackgroundAsync()
	{
		var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		dispatcher.Post(done.SetResult, UiDispatcherPriority.Background);

		return done.Task;
	}
}
