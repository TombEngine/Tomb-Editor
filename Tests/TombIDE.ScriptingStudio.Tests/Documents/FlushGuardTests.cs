using System.IO;
using System.Text.RegularExpressions;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// Every read of the text of a document goes through the one flush of the session. A path that flushes the coordinator itself, takes an alias of it, or reads the
/// text of the store on its own would skip what the session does for the editors, so a new one fails here until it is looked at and listed.
/// </summary>
[TestClass]
public sealed partial class FlushGuardTests
{
	// The only file that may call the flush of the coordinator: the session's own flush.
	private const string SessionFlushFile = "DocumentSession.cs";

	[GeneratedRegex(@"(?<receiver>\w+)\s*\.\s*PublishPendingEditsAsync\s*\(")]
	private static partial Regex Flush();

	[GeneratedRegex(@"\.Coordinator\b(?!\s*\.\s*(AttachedDocumentChanged|AttachViewAsync|GetAttachedViews|ReloadAsync|ReplaceAsync)\b)")]
	private static partial Regex CoordinatorUse();

	[GeneratedRegex(@"=\s*[\w.]*\.Coordinator\s*;")]
	private static partial Regex CoordinatorAlias();

	[GeneratedRegex(@"\b(TryGetSnapshot|GetSnapshots|ApplyEditAsync)\s*\(")]
	private static partial Regex StoreRead();

	// The receivers of a flush that is no flush of the coordinator: the session (every other reader), and the one view of a designer (the view switch and the designer commands publish
	// their own view for a switch of the editor, not the text of the document).
	private static readonly string[] s_flushReceivers = ["documents", "_documents", "session", "DocumentView"];

	// The files that hand the coordinator to a consumer of CodeKit that flushes or saves inside the package (the autosaver and the draft synchronizer skip the session flush, so an open cell is
	// only written when the user saves or the drafts are written at stop), or that attach a view to it.
	private static readonly string[] s_coordinatorConsumers =
	[
		"DocumentAutosaveService.cs", "DocumentDraftService.cs", "DocumentReloadService.cs", "ExplorerFileOperations.cs", "ExplorerView.xaml.cs" /* the coordinator of the explorer tree, no document coordinator */, "IrisScriptModule.cs", "LuaDocumentSync.cs", "ScriptEditPlanner.cs" /* opens a file that no editor shows, so there is no typing */, "StringTableEditorFactory.cs"
	];

	// The files outside the session that read the text of the store or apply an edit to it, each with the reason that it needs no flush. A new file here is a new reader: it goes through the
	// flush of the session, or it is listed here with its reason.
	private static readonly string[] s_storeReaders =
	[
		"ChangeReviewer.cs",          // hands the chosen hunks of a review to the session's ApplyEditAsync, after it read the texts again
		"AgentCheckCommand.cs",       // tells the version of a document that was flushed through the session a moment before
		"AgentCommands.cs",           // flushes through the session before it reads the version
		"AgentDocumentWriter.cs",     // flushes through the session before it reads the version, and hands its writes to the session's ApplyEditAsync
		"DocumentAccess.cs",          // the text that a language server reads of an open document: the editors are asked first
		"DocumentEditSink.cs",        // hands the edit of a shell request to the session's ApplyEditAsync
		"DocumentEncodingService.cs", // flushes through the session before it reads
		"DocumentReloadService.cs",   // the reload of a file that changed on disk
		"LegacyBackupRestore.cs",     // restores the text of a backup into a document that was just opened
		"FindInFilesViewModel.cs",    // hands the replacement to the session's ApplyEditAsync
		"ScriptEditPlanner.cs",       // flushes through the session before it reads the text of an open file
		"ScriptEditing.cs",           // hands the texts of a script edit to the session's ApplyEditAsync
		"ScriptFileCheck.cs",         // flushes through the session before it checks, then compares the version of each open file with the version of its diagnostics
		"StudioPaletteModes.cs",      // counts the lines of an open tab for the palette (display only)
		"ProblemsAnalysisState.cs",   // flushes the open documents through the session, then compares the version of each with the version of its diagnostics
		"ReferencesViewModel.cs",     // hands the rename of the references to the session's ApplyEditAsync
	];

	[TestMethod]
	public void NoCodeOfTheStudioFlushesTheCoordinatorExceptTheSessionsOwnFlush()
	{
		string root = FindStudioSources();
		var offenders = new List<string>();

		foreach (string file in EnumerateSources(root))
		{
			string[] lines = File.ReadAllLines(file);

			for (int i = 0; i < lines.Length; i++)
			{
				foreach (Match match in Flush().Matches(lines[i]))
				{
					string receiver = match.Groups["receiver"].Value;

					if (Path.GetFileName(file) != SessionFlushFile && !s_flushReceivers.Contains(receiver, StringComparer.Ordinal) && !Path.GetFileName(file).StartsWith("DocumentSession.", StringComparison.Ordinal))
						offenders.Add($"{Path.GetRelativePath(root, file)}:{i + 1}");
				}
			}
		}

		Assert.AreEqual(0, offenders.Count, "These flush with something that is not the flush of the session (DocumentSession.PublishPendingEditsAsync): " + string.Join(", ", offenders));
	}

	[TestMethod]
	public void NoCodeOfTheStudioTakesAnAliasOfTheCoordinator_OrHandsItToAnUnlistedConsumer()
	{
		string root = FindStudioSources();
		var offenders = new List<string>();

		foreach (string file in EnumerateSources(root))
		{
			string name = Path.GetFileName(file);

			if (name.StartsWith("DocumentSession", StringComparison.Ordinal))
				continue;

			string[] lines = File.ReadAllLines(file);

			for (int i = 0; i < lines.Length; i++)
			{
				if (CoordinatorAlias().IsMatch(lines[i]) || (CoordinatorUse().IsMatch(lines[i]) && !s_coordinatorConsumers.Contains(name, StringComparer.Ordinal)))
					offenders.Add($"{Path.GetRelativePath(root, file)}:{i + 1}");
			}
		}

		Assert.AreEqual(0, offenders.Count, "These use the coordinator without the flush of the session: " + string.Join(", ", offenders));
	}

	[TestMethod]
	public void NoNewCodeOfTheStudioReadsTheTextOfTheStoreOnItsOwn()
	{
		string root = FindStudioSources();
		var found = new SortedSet<string>(StringComparer.Ordinal);

		foreach (string file in EnumerateSources(root))
		{
			string name = Path.GetFileName(file);

			if (!name.StartsWith("DocumentSession", StringComparison.Ordinal) && File.ReadAllLines(file).Any(static line => StoreRead().IsMatch(line) && !line.TrimStart().StartsWith("//", StringComparison.Ordinal) && !line.TrimStart().StartsWith("///", StringComparison.Ordinal)))
				_ = found.Add(name);
		}

		CollectionAssert.AreEquivalent(s_storeReaders.Select(static entry => entry.Split(',')[0].Trim().Trim('"')).Order(StringComparer.Ordinal).ToArray(), found.ToArray(), "The readers of the store text changed: " + string.Join(", ", found));
	}

	[TestMethod]
	public void TheSessionsOwnFlushIsTheOneCallOfTheCoordinator()
	{
		string source = File.ReadAllText(Path.Combine(FindStudioSources(), "Documents", SessionFlushFile));

		Assert.AreEqual(1, Regex.Matches(source, @"_coordinator\.PublishPendingEditsAsync\(").Count, "One flush of the coordinator in the session.");
	}

	private static IEnumerable<string> EnumerateSources(string root)
	{
		string separator = Path.DirectorySeparatorChar.ToString();

		return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories).Where(file => !file.Contains(separator + "obj" + separator, StringComparison.Ordinal) && !file.Contains(separator + "bin" + separator, StringComparison.Ordinal));
	}

	private static string FindStudioSources()
	{
		for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
		{
			string candidate = Path.Combine(directory.FullName, "TombIDE", "TombIDE.ScriptingStudio");

			if (File.Exists(Path.Combine(candidate, "TombIDE.ScriptingStudio.csproj")))
				return candidate;
		}

		throw new InvalidOperationException("The sources of the studio were not found above " + AppContext.BaseDirectory);
	}
}
