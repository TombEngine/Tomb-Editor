using System.Text;
using TombIDE.Core.Launching;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Core.Utilities;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Launching;

/// <summary>
/// The logs that an agent reads after it started the game: the files that Delete Logs finds, the one written last first, and only the end of a long log, read while the game holds it open.
/// </summary>
[TestClass]
public class GameLogReaderTests
{
	private FixtureWorkspace _workspace = null!;
	private Project _project = null!;
	private GameLogReader _reader = null!;

	[TestInitialize]
	public void Create()
	{
		_workspace = new FixtureWorkspace();
		_project = Documents.ProjectOf(_workspace.CreateProject(EngineIds.Ten));
		_reader = new GameLogReader(new LogCleaner(new FakeRecycler()));
	}

	[TestCleanup]
	public void Delete()
		=> _workspace.Dispose();

	private string LogsFolder
		=> Path.Combine(_project.EngineRoot, _project.Engine.Logs.Folders[0]);

	private static string Write(string path, string text, DateTime writtenUtc)
	{
		_ = Directory.CreateDirectory(Path.GetDirectoryName(path)!);

		File.WriteAllText(path, text);
		File.SetLastWriteTimeUtc(path, writtenUtc);

		return path;
	}

	[TestMethod]
	public async Task TheLogsOfTheEngineAreListed_TheOneWrittenLastFirst_AndNothingElse()
	{
		var monday = new DateTime(2026, 3, 2, 10, 0, 0, DateTimeKind.Utc);
		string older = Write(Path.Combine(LogsFolder, "older.txt"), "old", monday);
		string newer = Write(Path.Combine(LogsFolder, "deep", "newer.txt"), "new run", monday.AddHours(1));
		_ = Write(Path.Combine(_project.EngineRoot, "notes.txt"), "not a log", monday.AddHours(2));

		IReadOnlyList<GameLogFile> files = await _reader.ListAsync(_project);

		Assert.AreEqual(2, files.Count, "A file that is no log is left out.");
		Assert.IsTrue(FolderPaths.IsSame(newer, files[0].Path), "The log of the last run comes first.");
		Assert.IsTrue(FolderPaths.IsSame(older, files[1].Path));
		Assert.AreEqual(7, files[0].Length);
		Assert.AreEqual(monday.AddHours(1), files[0].LastWriteUtc);
	}

	[TestMethod]
	public async Task AProjectWithoutLogsListsNone()
		=> Assert.AreEqual(0, (await _reader.ListAsync(_project)).Count);

	[TestMethod]
	public async Task OnlyTheLastLinesAreRead_AndTheAnswerSaysWhenLinesWereLeftOut()
	{
		string path = Write(Path.Combine(LogsFolder, "run.txt"), string.Join("\n", Enumerable.Range(1, 10).Select(static line => "line " + line)), DateTime.UtcNow);
		GameLogFile file = (await _reader.ListAsync(_project)).Single(candidate => FolderPaths.IsSame(candidate.Path, path));

		GameLogText tail = await _reader.ReadAsync(file, 3);
		GameLogText whole = await _reader.ReadAsync(file, 20);

		CollectionAssert.AreEqual(new[] { "line 8", "line 9", "line 10" }, tail.Lines.ToArray());
		Assert.IsTrue(tail.IsTruncated);
		Assert.AreEqual(10, whole.Lines.Count);
		Assert.IsFalse(whole.IsTruncated);
		_ = await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() => _reader.ReadAsync(file, 0));
	}

	[TestMethod]
	public async Task ALongLogIsReadFromItsEnd_WithoutAPartOfALine()
	{
		var text = new StringBuilder();

		for (int line = 0; text.Length <= GameLogReader.MaxBytes * 2; line++)
			_ = text.Append("entry ").Append(line.ToString("D7")).Append('\n');

		string path = Write(Path.Combine(LogsFolder, "long.txt"), text.ToString(), DateTime.UtcNow);
		GameLogFile file = (await _reader.ListAsync(_project)).Single(candidate => FolderPaths.IsSame(candidate.Path, path));

		GameLogText read = await _reader.ReadAsync(file, int.MaxValue);

		Assert.IsTrue(read.IsTruncated);
		Assert.IsTrue(read.Lines.Count * 14 <= GameLogReader.MaxBytes, "No more than the end of the file is read.");
		Assert.IsTrue(read.Lines.All(static line => line.Length == 13 && line.StartsWith("entry ", StringComparison.Ordinal)), "The cut part of the first line is left out.");
		Assert.AreEqual(text.ToString().TrimEnd('\n').Split('\n')[^1], read.Lines[^1]);
	}

	[TestMethod]
	public async Task ALogIsReadWhileTheGameWritesIt()
	{
		string path = Path.Combine(LogsFolder, "open.txt");

		_ = Directory.CreateDirectory(LogsFolder);

		await using (var game = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
		{
			byte[] bytes = Encoding.UTF8.GetBytes("started\nlevel loaded\n");

			await game.WriteAsync(bytes);
			await game.FlushAsync();

			GameLogFile file = (await _reader.ListAsync(_project)).Single(candidate => FolderPaths.IsSame(candidate.Path, path));
			GameLogText read = await _reader.ReadAsync(file, 10);

			CollectionAssert.AreEqual(new[] { "started", "level loaded" }, read.Lines.ToArray());
		}
	}
}
