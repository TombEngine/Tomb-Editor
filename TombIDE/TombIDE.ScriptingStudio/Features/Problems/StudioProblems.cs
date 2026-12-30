using Nickelony.CodeKit.Editor.Problems;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Scripting;
using TombLib.Scripting.Building;
using TombLib.Scripting.Profiles;

namespace TombIDE.ScriptingStudio.Features.Problems;

/// <summary>
/// Gives the host the Problems list of the project.
/// </summary>
/// <param name="problems">The problems of the project.</param>
/// <param name="analysis">Knows whether the languages have checked the present texts.</param>
/// <param name="check">Checks files that are named.</param>
/// <param name="documents">The documents of the project.</param>
/// <param name="workspace">The script folder, which a problem that belongs to no file is listed against.</param>
internal sealed class StudioProblems(ProblemsService problems, ProblemsAnalysisState analysis, ScriptFileCheck check, DocumentSession documents, ScriptWorkspace workspace) : IStudioProblems
{
	// A language that needs longer than this is not waited for, and the list says that it is not complete.
	private static readonly TimeSpan s_limit = TimeSpan.FromSeconds(10);

	private readonly DocumentUri _scriptFolder = DocumentUri.FromLocalPath(workspace.ScriptFolder);

	/// <inheritdoc/>
	public event EventHandler? Changed
	{
		add => problems.Tracker.Changed += value;
		remove => problems.Tracker.Changed -= value;
	}

	/// <inheritdoc/>
	public async Task<StudioProblemList> ReadAsync(TimeSpan? limit = null, CancellationToken cancellationToken = default)
	{
		DocumentUri[] open = [.. documents.Layout.Groups.SelectMany(static group => group.Tabs).Select(static tab => tab.DocumentUri).Distinct(documents.IdentityPolicy.Comparer)];
		TimeSpan longest = limit ?? s_limit;
		long started = Stopwatch.GetTimestamp();
		HashSet<DocumentUri> pending = await analysis.WaitUntilCurrentAsync(open, longest, cancellationToken).ConfigureAwait(true);

		// Not every language says which text it has checked. The wait takes such a one as done when the list stays the same for a moment, which a wait that ran out of time did not see.
		bool isComplete = pending.Count == 0 && Stopwatch.GetElapsedTime(started) < longest;

		return new StudioProblemList([.. problems.GetDistinctEntries().Select(ToProblem)], isComplete)
		{
			Unchecked = [.. pending.Select(static document => document.LocalPath).OfType<string>().Order(StringComparer.OrdinalIgnoreCase)]
		};
	}

	/// <inheritdoc/>
	public Task<StudioScriptCheck> CheckAsync(IReadOnlyList<string> paths, TimeSpan limit, CancellationToken cancellationToken = default)
		=> check.CheckAsync(paths, limit, cancellationToken);

	/// <inheritdoc/>
	public void Set(string source, IReadOnlyList<ScriptProblem> lines)
		=> problems.SetProblems(source, lines);

	private ScriptProblem ToProblem(ProblemEntry entry)
		=> documents.IdentityPolicy.Comparer.Equals(entry.DocumentUri, _scriptFolder)
			? new ScriptProblem(null, null, entry.Severity, entry.Message, entry.Source ?? string.Empty, entry.Code)
			: new ScriptProblem(entry.DocumentUri.LocalPath, entry.Range, entry.Severity, entry.Message, entry.Source ?? string.Empty, entry.Code);
}
