using System.IO;
using System.Text.RegularExpressions;

namespace TombIDE.ScriptingStudio.Tests.Documents;

/// <summary>
/// Every read of the text of a document goes through the one flush of the session (review 6 S-5), which commits the open input of a designer (a string table cell that is still being edited)
/// before the views hand their text over. A path that calls the coordinator's flush directly would skip the commit, so it fails here.
/// </summary>
[TestClass]
public sealed partial class FlushGuardTests
{
	// The only file that may call the flush of the coordinator: the session's own flush.
	private const string SessionFlushFile = "DocumentSession.cs";

	[GeneratedRegex(@"[cC]oordinator\s*\.\s*PublishPendingEditsAsync\s*\(")]
	private static partial Regex CoordinatorFlush();

	[TestMethod]
	public void NoCodeOfTheStudioFlushesTheCoordinatorExceptTheSessionsOwnFlush()
	{
		string root = FindStudioSources();
		var offenders = new List<string>();

		foreach (string file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
		{
			if (file.Contains(@"\obj\", StringComparison.Ordinal) || file.Contains(@"\bin\", StringComparison.Ordinal) || Path.GetFileName(file) == SessionFlushFile)
				continue;

			string[] lines = File.ReadAllLines(file);

			for (int i = 0; i < lines.Length; i++)
			{
				if (CoordinatorFlush().IsMatch(lines[i]))
					offenders.Add($"{Path.GetRelativePath(root, file)}:{i + 1}");
			}
		}

		Assert.AreEqual(0, offenders.Count, "These read the text without the flush of the session (DocumentSession.PublishPendingEditsAsync): " + string.Join(", ", offenders));
	}

	[TestMethod]
	public void TheSessionsOwnFlushIsTheOnlyPlaceThatCommitsTheOpenInput()
	{
		string source = File.ReadAllText(Path.Combine(FindStudioSources(), "Documents", SessionFlushFile));

		Assert.IsTrue(CoordinatorFlush().Matches(source).Count == 1, "One flush of the coordinator in the session.");
		Assert.IsTrue(Regex.IsMatch(source, @"CommitInput\(documentUri\);\s*return _coordinator\.PublishPendingEditsAsync"), "The flush commits the open input first.");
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
