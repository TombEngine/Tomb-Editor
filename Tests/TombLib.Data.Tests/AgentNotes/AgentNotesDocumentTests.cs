using System.IO;
using TombLib.AgentNotes;

namespace TombLib.Data.Tests.AgentNotes;

/// <summary>
/// The notes for AI agents while a user edits them: when the file is made, and what happens when something else writes it.
/// </summary>
[TestClass]
public class AgentNotesDocumentTests
{
    private string _folder = string.Empty;
    private string _level = string.Empty;
    private string _notes = string.Empty;

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Directory.CreateTempSubdirectory("te-notes-").FullName;
        _level = Path.Combine(_folder, "Level.prj2");
        _notes = Path.Combine(_folder, "AGENTS.md");

        File.WriteAllText(_level, string.Empty);
    }

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void TheFileIsMadeOnlyWhenSomethingIsWritten()
    {
        AgentNotesDocument document = Open();

        Assert.IsTrue(document.CanEdit);
        Assert.IsTrue(document.Save());
        Assert.IsFalse(File.Exists(_notes));

        document.Text = " \r\n";

        Assert.IsFalse(document.HasChanges);
        Assert.IsTrue(document.Save());
        Assert.IsFalse(File.Exists(_notes));

        document.Text = "Water is deadly.";

        Assert.IsTrue(document.HasChanges);
        Assert.IsTrue(document.Save());
        Assert.IsFalse(document.HasChanges);
        CollectionAssert.AreEqual("Water is deadly."u8.ToArray(), File.ReadAllBytes(_notes));
    }

    [TestMethod]
    public void NotesThatWereDeletedInTheBoxLeaveAnEmptyFile()
    {
        File.WriteAllText(_notes, "Old.");

        AgentNotesDocument document = Open();

        document.Text = string.Empty;

        Assert.IsTrue(document.Save());
        Assert.AreEqual(string.Empty, File.ReadAllText(_notes));
    }

    [TestMethod]
    public void AnOutsideChangeComesIntoAnUntouchedBox()
    {
        AgentNotesDocument document = Open();

        File.WriteAllText(_notes, "From the agent.");
        document.Refresh();

        Assert.AreEqual("From the agent.", document.Text);
        Assert.IsFalse(document.HasOutsideChange);
        Assert.IsFalse(document.HasChanges);
    }

    [TestMethod]
    public void AnOutsideChangeDoesNotTouchTheTextOfTheUserAndIsNotReplaced()
    {
        AgentNotesDocument document = Open();

        document.Text = "Mine.";
        File.WriteAllText(_notes, "From the agent.");

        // Nobody told the document of the change.
        Assert.IsFalse(document.Save());
        Assert.IsTrue(document.HasOutsideChange);
        Assert.IsFalse(document.Save());
        Assert.AreEqual("Mine.", document.Text);
        Assert.AreEqual("From the agent.", File.ReadAllText(_notes));

        document.KeepText();

        Assert.IsFalse(document.HasOutsideChange);
        Assert.IsTrue(document.Save());
        Assert.AreEqual("Mine.", File.ReadAllText(_notes));
    }

    [TestMethod]
    public void TheUserCanTakeTheTextOfTheFile()
    {
        AgentNotesDocument document = Open();

        document.Text = "Mine.";
        File.WriteAllText(_notes, "From the agent.");
        document.Refresh();

        Assert.IsTrue(document.HasOutsideChange);

        document.LoadFile();

        Assert.IsFalse(document.HasOutsideChange);
        Assert.IsFalse(document.HasChanges);
        Assert.AreEqual("From the agent.", document.Text);
    }

    [TestMethod]
    public void AnOutsideChangeToTheSameTextIsNoQuestion()
    {
        AgentNotesDocument document = Open();

        document.Text = "Same.";
        File.WriteAllText(_notes, "Same.");

        Assert.IsTrue(document.Save());
        Assert.IsFalse(document.HasOutsideChange);
        Assert.IsFalse(document.HasChanges);
    }

    [TestMethod]
    public void AFileThatIsDeletedBesideTheTextOfTheUserIsAnOutsideChange()
    {
        File.WriteAllText(_notes, "Old.");

        AgentNotesDocument document = Open();

        document.Text = "Mine.";
        File.Delete(_notes);
        document.Refresh();

        Assert.IsTrue(document.HasOutsideChange);
        Assert.AreEqual("Mine.", document.Text);
    }

    [TestMethod]
    public void ALevelThatWasNeverSavedHasNoPlaceForNotes()
    {
        var document = new AgentNotesDocument(AgentNotesOwner.Level, string.Empty);

        Assert.IsNull(document.FilePath);
        Assert.IsFalse(document.CanEdit);
        Assert.IsTrue(document.Save());

        document.MoveTo(_level);

        Assert.AreEqual(_notes, document.FilePath);
        Assert.IsTrue(document.CanEdit);
    }

    [TestMethod]
    public void TheTextOfTheUserStaysWhileTheFolderIsRenamed()
    {
        File.WriteAllText(_notes, "Old.");

        AgentNotesDocument document = Open();
        string renamed = _folder + "-renamed";

        document.Text = "Mine.";
        Directory.Move(_folder, renamed);
        document.Refresh();

        Assert.AreEqual("Mine.", document.Text);
        Assert.IsFalse(document.CanEdit);

        document.MoveTo(Path.Combine(renamed, "Level.prj2"));
        _folder = renamed;

        Assert.IsTrue(document.Save());
        Assert.AreEqual("Mine.", File.ReadAllText(Path.Combine(renamed, "AGENTS.md")));
    }

    [TestMethod]
    public void AFileThatCannotBeReadIsNotEdited()
    {
        File.WriteAllText(_notes, new string('a', AgentNotesFile.MaxFileSize + 1));

        AgentNotesDocument document = Open();

        Assert.IsFalse(document.CanEdit);
        Assert.IsNotNull(document.Problem);

        document.Text = "Mine.";

        Assert.ThrowsException<IOException>(() => document.Save());
    }

    [TestMethod]
    public void TheDocumentTellsWhoElseUsesTheFile()
    {
        AgentNotesDocument alone = Open();

        Assert.IsFalse(alone.IsSharedWithLevels);
        Assert.IsFalse(alone.IsSharedWithProject);

        string backup = Path.Combine(_folder, "Level_2030.backup.prj2");

        File.WriteAllText(backup, string.Empty);
        Assert.IsFalse(Open().IsSharedWithLevels, "a backup is no level");

        File.WriteAllText(Path.Combine(_folder, "Other.prj2"), string.Empty);
        File.WriteAllText(Path.Combine(_folder, "Game.trproj"), "{}");

        AgentNotesDocument level = Open();
        var project = new AgentNotesDocument(AgentNotesOwner.Project, Path.Combine(_folder, "Game.trproj"));

        Assert.IsTrue(level.IsSharedWithLevels);
        Assert.IsTrue(level.IsSharedWithProject);
        Assert.IsTrue(project.IsSharedWithLevels);
        Assert.IsFalse(project.IsSharedWithProject);
    }

    private AgentNotesDocument Open()
        => new(AgentNotesOwner.Level, _level);
}
