using System.IO;
using System.Text;
using TombLib.AgentNotes;

namespace TombLib.Data.Tests.AgentNotes;

/// <summary>
/// Where the notes for AI agents are, which project a level belongs to, and what of the notes an answer to an agent holds.
/// </summary>
[TestClass]
public class AgentNotesFileTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("te-notes-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void TheNotesAreBesideTheLevel()
    {
        Assert.AreEqual(Path.Combine(_folder, "AGENTS.md"), AgentNotesFile.PathBeside(Path.Combine(_folder, "Level.prj2")));
        Assert.IsNull(AgentNotesFile.PathBeside(null), "never saved");
        Assert.IsNull(AgentNotesFile.PathBeside(string.Empty), "never saved");
        Assert.IsNull(AgentNotesFile.PathBeside("Level.prj2"), "a path without a folder");
        Assert.IsNull(AgentNotesFile.PathBeside(Path.Combine(_folder, "Missing", "Level.prj2")), "a folder that is gone");
    }

    [TestMethod]
    [DataRow("Engine", true)]
    [DataRow("", true)]
    [DataRow("Engine/Data", false)]
    [DataRow("Engine/", true)]
    public void AProjectIsFoundInTheGameDirectoryAndDirectlyAboveIt(string gameDirectory, bool isFound)
    {
        string project = Write("Game.trproj", "{}");

        Directory.CreateDirectory(Path.Combine(_folder, "Engine", "Data"));

        Assert.AreEqual(isFound ? project : null, AgentNotesFile.FindProjectFile(Path.Combine(_folder, gameDirectory)));
        Assert.IsNull(AgentNotesFile.FindProjectFile(null));
        Assert.IsNull(AgentNotesFile.FindProjectFile("Engine"));
    }

    [TestMethod]
    public void NotesThatDoNotExistAreAnsweredWithTheirPath()
    {
        string path = Path.Combine(_folder, "AGENTS.md");

        Assert.AreEqual(new AgentNotesText(path, false, string.Empty, false, null), AgentNotesFile.Read(path));
    }

    [TestMethod]
    public void LongNotesAreCutAfterAWholeLine()
    {
        string line = new string('a', 99) + "\n";
        string path = Write("AGENTS.md", "x" + string.Concat(Enumerable.Repeat(line, 200)));

        AgentNotesText notes = AgentNotesFile.Read(path);

        Assert.IsTrue(notes.WasCut);
        Assert.AreEqual(1 + (159 * 100), notes.Text.Length);
        Assert.IsTrue(notes.Text.EndsWith('\n'));
    }

    [TestMethod]
    public void NotesOfOneLongLineAreCutBetweenCharacters()
    {
        string path = Write("AGENTS.md", "x" + string.Concat(Enumerable.Repeat("\U0001F98E", 10000)));

        AgentNotesText notes = AgentNotesFile.Read(path);

        Assert.IsTrue(notes.WasCut);
        Assert.AreEqual(AgentNotesFile.MaxAnswerLength - 1, notes.Text.Length);
        Assert.IsFalse(char.IsHighSurrogate(notes.Text[^1]));
    }

    [TestMethod]
    public void NotesOfTheFullLengthAreNotCut()
    {
        string path = Write("AGENTS.md", new string('a', AgentNotesFile.MaxAnswerLength));

        Assert.IsFalse(AgentNotesFile.Read(path).WasCut);
    }

    [TestMethod]
    public void ANotesFileInAnotherEncodingIsRead()
    {
        string path = Path.Combine(_folder, "AGENTS.md");

        File.WriteAllBytes(path, Encoding.Latin1.GetBytes("Gef\u00E4hrlich"));
        Assert.AreEqual("Gef\u00E4hrlich", AgentNotesFile.Read(path).Text);

        File.WriteAllText(path, "Gef\u00E4hrlich", Encoding.Unicode);
        Assert.AreEqual("Gef\u00E4hrlich", AgentNotesFile.Read(path).Text);

        File.WriteAllText(path, "Gef\u00E4hrlich", Encoding.UTF8);
        Assert.AreEqual("Gef\u00E4hrlich", AgentNotesFile.Read(path).Text);
    }

    [TestMethod]
    public void AFileThatIsFarTooLargeIsAnsweredAsAProblem()
    {
        AgentNotesText notes = AgentNotesFile.Read(Write("AGENTS.md", new string('a', AgentNotesFile.MaxFileSize + 1)));

        Assert.IsTrue(notes.Exists);
        Assert.AreEqual(string.Empty, notes.Text);
        Assert.AreEqual("AGENTS.md is larger than 1024 KB.", notes.Problem);
    }

    private string Write(string name, string text)
    {
        string path = Path.Combine(_folder, name);

        File.WriteAllText(path, text);

        return path;
    }
}
