using Nickelony.CodeKit.Editor.Problems;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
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
/// <param name="documents">The documents of the project.</param>
/// <param name="workspace">The script folder, which a problem that belongs to no file is listed against.</param>
internal sealed class StudioProblems(ProblemsService problems, ProblemsAnalysisState analysis, DocumentSession documents, ScriptWorkspace workspace) : IStudioProblems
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
	public async Task<StudioProblemList> ReadAsync(CancellationToken cancellationToken = default)
	{
		DocumentUri[] open = [.. documents.Layout.Groups.SelectMany(static group => group.Tabs).Select(static tab => tab.DocumentUri).Distinct(documents.IdentityPolicy.Comparer)];
		HashSet<DocumentUri> pending = await analysis.WaitUntilCurrentAsync(open, s_limit, cancellationToken).ConfigureAwait(true);

		return new StudioProblemList([.. problems.GetDistinctEntries().Select(ToProblem)], pending.Count == 0);
	}

	/// <inheritdoc/>
	public void Set(string source, IReadOnlyList<ScriptProblem> lines)
		=> problems.SetProblems(source, lines);

	private ScriptProblem ToProblem(ProblemEntry entry)
		=> documents.IdentityPolicy.Comparer.Equals(entry.DocumentUri, _scriptFolder)
			? new ScriptProblem(null, null, entry.Severity, entry.Message, entry.Source ?? string.Empty, entry.Code)
			: new ScriptProblem(entry.DocumentUri.LocalPath, entry.Range, entry.Severity, entry.Message, entry.Source ?? string.Empty, entry.Code);
}
