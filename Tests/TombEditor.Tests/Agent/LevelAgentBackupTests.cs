using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.IO;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Agent;

/// <summary>
/// The backup of each level that an agent works on: the level as the editor holds it, unsaved changes included, next to its file, without touching the level, its file or its
/// unsaved state; and nothing for a level that has nothing to lose or that did not change since its newest backup.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelAgentBackupTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "te-agent-backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void TheBackupHoldsTheUnsavedChanges_NextToTheLevelFile_AndTheLevelStaysAsItWas()
    {
        string cellar = Path.Combine(_folder, "Cellar.prj2");

        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            LevelAgentBackup backup = Create(workspace);

            workspace.Level.Rooms[0].Name = "Saved hall";
            Prj2Writer.SaveToPrj2(cellar, workspace.Level);
            workspace.Level.Settings.LevelFilePath = cellar;
            workspace.Level.Rooms[0].Name = "Unsaved hall";
            workspace.Document.MarkChanged();

            string? path = backup.BackUp();

            Assert.IsNotNull(path);
            Assert.AreEqual(_folder, Path.GetDirectoryName(path), "The backup is next to the level file.");
            StringAssert.StartsWith(Path.GetFileName(path), "Cellar.agent-");
            StringAssert.EndsWith(path, ".backup.prj2");
            Assert.AreEqual("Unsaved hall", Load(path).Rooms[0].Name, "The backup is the level as the editor holds it.");
            Assert.AreEqual("Saved hall", Load(cellar).Rooms[0].Name, "The level file is not written.");
            Assert.AreEqual(cellar, workspace.Level.Settings.LevelFilePath, "The level keeps its file.");
            Assert.IsTrue(workspace.Document.HasUnsavedChanges, "The changes are still unsaved: the backup is not a save.");
        });
    }

    [TestMethod]
    public void ALevelWithNothingToLose_IsNotBackedUp()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
            LevelAgentBackup backup = Create(workspace);

            Assert.IsNull(backup.BackUp(), "A new level that was never saved and has no changes has nothing to lose.");

            workspace.Document.MarkChanged();
            workspace.Level.Settings.HasUnknownData = true;

            Assert.IsNull(backup.BackUp(), "A level of a newer version would lose its unknown data in a backup, and nobody can save over its file.");
            Assert.IsFalse(Directory.Exists(Path.Combine(_folder, "Untitled")));

            workspace.Level.Settings.HasUnknownData = false;

            string? untitled = backup.BackUp();

            Assert.AreEqual(Path.Combine(_folder, "Untitled"), Path.GetDirectoryName(untitled), "A level that was never saved but has changes goes to the untitled folder.");
        });
    }

    [TestMethod]
    public void EachLevelOfASessionIsBackedUpOnce_BeforeTheFirstActionOnIt()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
        var sessions = workspace.Get<ILevelSessionHost>();
            using TombEditorAgentSessionBackup session = CreateSession(workspace, sessions);

            Level cellar = SaveAs(workspace.Level, "Cellar", "Old cellar");

            session.EnsureBackedUp();
            cellar.Rooms[0].Name = "Edited cellar";
            session.EnsureBackedUp();

            Assert.AreEqual("Old cellar", Load(Backups("Cellar").Single()).Rooms[0].Name, "The first action wrote the only backup.");

            // The agent, or the user, opens another level in the same session.
            workspace.Open(SaveAs(Level.CreateSimpleLevel(TRVersion.Game.TombEngine), "Attic", "Old attic"));
            session.EnsureBackedUp();
            workspace.Level.Rooms[0].Name = "Edited attic";
            session.EnsureBackedUp();

            Assert.AreEqual("Old attic", Load(Backups("Attic").Single()).Rooms[0].Name, "The second level has a backup of its own.");
            Assert.AreEqual(1, Backups("Cellar").Length);
        });
    }

    [TestMethod]
    public void SessionsThatFindTheLevelUnchangedAddNoBackup_SoTheOldOnesStay()
    {
        StaUiThread.Run(() =>
        {
            using var workspace = Workspace.Create();
        var sessions = workspace.Get<ILevelSessionHost>();

            SaveAs(workspace.Level, "Cellar", "First");
            RunSession(workspace, sessions);
            workspace.Level.Rooms[0].Name = "Second";

            for (int i = 0; i < 6; i++)
                RunSession(workspace, sessions);

            CollectionAssert.AreEqual(new[] { "First", "Second" }, Backups("Cellar").Order(StringComparer.Ordinal).Select(static path => Load(path).Rooms[0].Name).ToArray());
        });
    }

    // A session whose agent connects and runs one action.
    private void RunSession(Workspace workspace, ILevelSessionHost sessions)
    {
        using TombEditorAgentSessionBackup session = CreateSession(workspace, sessions);

        session.EnsureBackedUp();
    }

    private TombEditorAgentSessionBackup CreateSession(Workspace workspace, ILevelSessionHost sessions)
    {
        var bridge = new AgentBridgeHost(new CommandHost(), AgentAllowRule.None, prompt: null);

        return new TombEditorAgentSessionBackup(
            new TombEditorAgentSession(bridge, DescribeOnlyService.For<IUiDispatcher>()),
            sessions,
            Create(workspace),
            DescribeOnlyService.For<INotificationService>(),
            DescribeOnlyService.For<ILocalizationService>());
    }

    private Level SaveAs(Level level, string name, string roomName)
    {
        string path = Path.Combine(_folder, name + ".prj2");

        level.Rooms[0].Name = roomName;
        Prj2Writer.SaveToPrj2(path, level);
        level.Settings.LevelFilePath = path;

        return level;
    }

    private string[] Backups(string name)
        => Directory.GetFiles(_folder, name + ".agent-*.backup.prj2");

    private LevelAgentBackup Create(Workspace workspace)
        => new(workspace.Get<ICurrent<ILevelDocument>>(), new AgentSessionBackup(".prj2", Path.Combine(_folder, "Untitled")));

    private static Level Load(string path)
        => Prj2Loader.LoadFromPrj2(path, new ProgressReporterSimple(), CancellationToken.None, new Prj2Loader.Settings());
}
