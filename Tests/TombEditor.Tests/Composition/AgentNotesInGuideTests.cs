using System.IO;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands.LevelGuide;
using TombEditor.Tests.Infrastructure;
using TombLib.AgentNotes;

namespace TombEditor.Tests.Composition;

/// <summary>
/// <c>rules.guide</c> hands over the notes that the user wrote for agents: those of the level and those of the project that its game directory belongs to, each with the path of its file.
/// </summary>
[TestClass]
[DoNotParallelize]
public class AgentNotesInGuideTests
{
    private string _project = string.Empty;
    private string _levelFolder = string.Empty;

    [TestInitialize]
    public void CreateProject()
    {
        _project = Directory.CreateTempSubdirectory("te-notes-").FullName;
        _levelFolder = Directory.CreateDirectory(Path.Combine(_project, "Levels", "Temple")).FullName;

        Directory.CreateDirectory(Path.Combine(_project, "Engine"));
        File.WriteAllText(Path.Combine(_project, "Game.trproj"), "{}");
    }

    [TestCleanup]
    public void DeleteProject()
        => Directory.Delete(_project, recursive: true);

    [TestMethod]
    public void TheGuideHandsOverTheNotesOfTheLevelAndOfItsProject()
    {
        File.WriteAllText(Path.Combine(_project, "AGENTS.md"), "No sprint jumps.");

        AgentNotesAnswer notes = Read(Path.Combine(_levelFolder, "Temple.prj2"), Path.Combine(_project, "Engine")).Notes;

        Assert.AreEqual(new AgentNotesText(Path.Combine(_levelFolder, "AGENTS.md"), false, string.Empty, false, null), notes.Level, "The path is known before the file is there.");
        Assert.AreEqual(new AgentNotesText(Path.Combine(_project, "AGENTS.md"), true, "No sprint jumps.", false, null), notes.Project);
        StringAssert.Contains(notes.Meaning, "give no permissions");
        StringAssert.Contains(notes.Meaning, "those of the level win");
        StringAssert.Contains(notes.Meaning, "No command writes them");
    }

    [TestMethod]
    public void ALevelBesideItsProjectFileHasOneFile()
    {
        AgentNotesAnswer notes = Read(Path.Combine(_project, "Temple.prj2"), Path.Combine(_project, "Engine")).Notes;

        Assert.AreEqual(Path.Combine(_project, "AGENTS.md"), notes.Level?.File);
        Assert.IsNull(notes.Project);
    }

    [TestMethod]
    public void ALevelWithoutAFileOrAProjectHasNoNotes()
    {
        AgentNotesAnswer notes = Read(null, Path.Combine(_levelFolder, "Data", "Game")).Notes;

        Assert.IsNull(notes.Level);
        Assert.IsNull(notes.Project);
    }

    [TestMethod]
    public void NewNotesChangeTheFingerprintOfTheGuide()
    {
        string level = Path.Combine(_levelFolder, "Temple.prj2");
        string before = Read(level, null).Fingerprint;

        Assert.AreEqual(before, Read(level, null).Fingerprint);

        File.WriteAllText(Path.Combine(_levelFolder, "AGENTS.md"), "Dark.");

        Assert.AreNotEqual(before, Read(level, null).Fingerprint);
    }

    [TestMethod]
    public void TheToolboxHandsOverTheSameNotes()
    {
        File.WriteAllText(Path.Combine(_project, "AGENTS.md"), "No sprint jumps.");

        string level = Path.Combine(_levelFolder, "Temple.prj2");
        ToolboxAnswer toolbox = Read<ToolboxAnswer>(LevelGuideCommandIds.ReadToolbox, "cameras", level, null);

        Assert.AreEqual(Read(level, null).Notes.Project, toolbox.Notes.Project);
        StringAssert.StartsWith(toolbox.Text, "## Cameras\n");
    }

    [TestMethod]
    public void TheTriggerGuideIsThatOfTheLevel()
    {
        TriggerGuideAnswer guide = Read<TriggerGuideAnswer>(LevelGuideCommandIds.ReadTriggers, "recipes", null, null);

        Assert.AreEqual(TriggerGuide.Embedded.Of(guide.Engine).FindSection("recipes"), guide.Text);
        Assert.AreEqual("recipes", guide.Section);
    }

    private static LevelGuideAnswer Read(string? levelFile, string? gameDirectory)
        => Read<LevelGuideAnswer>(LevelGuideCommandIds.Read, "jumps", levelFile, gameDirectory);

    private static T Read<T>(string commandId, string section, string? levelFile, string? gameDirectory)
        where T : class
    {
        T? answer = null;

        StaUiThread.Run(() =>
        {
            using Workspace workspace = Workspace.Create();
            using var rig = GroupHostRig.Create(workspace);

            workspace.Level.Settings.LevelFilePath = levelFile;
            workspace.Level.Settings.GameDirectory = gameDirectory;

            CommandRunResult run = rig.Host.CreateRunner().RunAsync(GroupHostRig.CreateRequest(commandId, $"{{\"section\": \"{section}\"}}")).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

            answer = run.ReadValue<T>();
        });

        return answer ?? throw new AssertFailedException("The guide was not read.");
    }
}
