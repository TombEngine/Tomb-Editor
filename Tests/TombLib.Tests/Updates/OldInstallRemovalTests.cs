using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using TombLib.Updates;

namespace TombLib.Test.Updates;

/// <summary>
/// The removal of an old install copies the files its uninstaller would take with it, runs the uninstaller once, and leaves everything as it was
/// when the administrator prompt or the uninstaller is declined. A fake uninstaller stands in for the real one, and the shell integration is off.
/// </summary>
[TestClass]
public class OldInstallRemovalTests
{
    private string _scratch = string.Empty;
    private string _old = string.Empty;
    private string _installRoot = string.Empty;
    private string _install = string.Empty;
    private string _stateFile = string.Empty;
    private string _backup = string.Empty;
    private string _shortcut = string.Empty;
    private string? _previousSkip;

    [TestInitialize]
    public void CreateScratch()
    {
        _scratch = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"OldInstallRemoval-{Guid.NewGuid():N}")).FullName;
        _old = Directory.CreateDirectory(Path.Combine(_scratch, "Tomb Editor")).FullName;
        _installRoot = Directory.CreateDirectory(Path.Combine(_scratch, "TombEngine.TombEditor")).FullName;
        _install = Directory.CreateDirectory(Path.Combine(_installRoot, "current")).FullName;
        _stateFile = Path.Combine(_scratch, "UserData", "Shared", OldInstallRemoval.StateFileName);
        _backup = Path.Combine(_scratch, "Documents", "Old files");
        _shortcut = Path.Combine(Directory.CreateDirectory(Path.Combine(_scratch, "Desktop")).FullName, OldInstallRemoval.MainShortcutName);

        WriteFile(_old, "uninstall.exe", "nsis");
        WriteFile(_old, @"TIDE\Mine.zip", "the user's template");
        WriteFile(_old, @"Levels\Mine.prj2", "the user's level");
        ShellShortcut.Create(_shortcut, Path.Combine(_installRoot, "TombEditor.exe"), _installRoot, "Tomb Editor", null);

        // The registration of the file types and shortcuts of the machine stays off.
        _previousSkip = Environment.GetEnvironmentVariable(SuiteShellIntegration.SkipEnvironmentVariable);
        Environment.SetEnvironmentVariable(SuiteShellIntegration.SkipEnvironmentVariable, "1");
    }

    [TestCleanup]
    public void DeleteScratch()
    {
        Environment.SetEnvironmentVariable(SuiteShellIntegration.SkipEnvironmentVariable, _previousSkip);

        if (Directory.Exists(_scratch))
            Directory.Delete(_scratch, recursive: true);
    }

    [TestMethod]
    public async Task TheUninstaller_RunsFromACopyWithTheInstallFolderInItsSwitch_AndTheUsersFilesOutliveIt()
    {
        string? started = null;
        string? arguments = null;

        OldInstallResult result = await RemoveAsync((executable, args) =>
        {
            started = executable;
            arguments = args;

            // What the uninstaller does: its files, the folders it deletes whole and the desktop shortcut of the same name go.
            File.Delete(Path.Combine(_old, "uninstall.exe"));
            Directory.Delete(Path.Combine(_old, "TIDE"), recursive: true);
            File.Delete(_shortcut);

            return Task.FromResult(new UninstallerRun(true, 0));
        });

        Assert.AreEqual(OldInstallOutcome.Removed, result.Outcome);
        Assert.AreEqual("_?=" + _old, arguments);
        string executable = started ?? string.Empty;
        Assert.AreEqual("uninstall.exe", Path.GetFileName(executable));
        Assert.IsFalse(executable.StartsWith(_old, StringComparison.OrdinalIgnoreCase), "The uninstaller in the folder must be free to delete itself.");
        Assert.IsFalse(File.Exists(executable), "The copy goes with its temporary folder.");

        Assert.AreEqual(_backup, result.BackupFolder);
        Assert.AreEqual("the user's template", File.ReadAllText(Path.Combine(_backup, @"TIDE\Mine.zip")));
        Assert.IsTrue(result.FolderRemains, "The level keeps the folder.");
        Assert.AreEqual("the user's level", File.ReadAllText(Path.Combine(_old, @"Levels\Mine.prj2")));
        Assert.IsTrue(File.Exists(_shortcut), "The shortcut of this install is put back.");
        Assert.AreEqual(OldInstallStage.Finished, NewRemoval().Stage);
    }

    [TestMethod]
    public async Task ADeclinedAdministratorPrompt_LeavesEverythingAsItWas()
    {
        OldInstallResult result = await RemoveAsync((_, _) => Task.FromResult(UninstallerRun.Declined));

        Assert.AreEqual(OldInstallOutcome.NotRemoved, result.Outcome);
        Assert.IsNull(result.BackupFolder);
        Assert.IsFalse(Directory.Exists(_backup), "The copies of untouched files go again.");
        Assert.IsTrue(File.Exists(Path.Combine(_old, "uninstall.exe")));
        Assert.IsTrue(File.Exists(Path.Combine(_old, @"TIDE\Mine.zip")));
        Assert.AreEqual(OldInstallStage.Offered, NewRemoval().Stage, "Declined is still asked once.");
    }

    [TestMethod]
    public async Task AnUninstallerDeclinedOnItsOwnPage_LeavesTheFilesAndDropsTheCopies()
    {
        OldInstallResult result = await RemoveAsync((_, _) => Task.FromResult(new UninstallerRun(true, 1)));

        Assert.AreEqual(OldInstallOutcome.NotRemoved, result.Outcome);
        Assert.IsNull(result.BackupFolder);
        Assert.IsFalse(Directory.Exists(_backup));
        Assert.IsTrue(File.Exists(Path.Combine(_old, @"TIDE\Mine.zip")));
    }

    [TestMethod]
    public async Task AnUninstallerThatStoppedHalfway_KeepsTheCopies()
    {
        OldInstallResult result = await RemoveAsync((_, _) =>
        {
            Directory.Delete(Path.Combine(_old, "TIDE"), recursive: true);

            return Task.FromResult(new UninstallerRun(true, 2));
        });

        Assert.AreEqual(OldInstallOutcome.NotRemoved, result.Outcome);
        Assert.AreEqual(_backup, result.BackupFolder);
        Assert.IsTrue(File.Exists(Path.Combine(_backup, @"TIDE\Mine.zip")));
    }

    [TestMethod]
    public async Task AnUninstallerThatCannotStart_FailsWithoutAChange()
    {
        OldInstallResult result = await RemoveAsync((_, _) => throw new Win32Exception(2));

        Assert.AreEqual(OldInstallOutcome.Failed, result.Outcome);
        Assert.IsNotNull(result.Error);
        Assert.IsFalse(Directory.Exists(_backup));
        Assert.IsTrue(File.Exists(Path.Combine(_old, "uninstall.exe")));
        Assert.AreEqual(OldInstallStage.Offered, NewRemoval().Stage);
    }

    [TestMethod]
    public async Task AnUninstallerThatCannotBeFollowed_KeepsTheCopiesAndIsFinishedOnTheNextStart()
    {
        OldInstallResult result = await RemoveAsync((_, _) => Task.FromResult(new UninstallerRun(true, null)));

        Assert.AreEqual(OldInstallOutcome.Unknown, result.Outcome);
        Assert.AreEqual(_backup, result.BackupFolder);
        Assert.IsTrue(File.Exists(Path.Combine(_backup, @"TIDE\Mine.zip")), "It may still delete the originals.");
        Assert.AreEqual(OldInstallStage.Removing, NewRemoval().Stage);
    }

    [TestMethod]
    public async Task ABackupFolderThatExists_IsNeverWrittenInto()
    {
        WriteFile(_backup, "other.txt", "something else");

        OldInstallResult result = await RemoveAsync((_, _) =>
        {
            File.Delete(Path.Combine(_old, "uninstall.exe"));

            return Task.FromResult(new UninstallerRun(true, 0));
        });

        Assert.AreEqual(_backup + " (2)", result.BackupFolder);
        Assert.IsFalse(File.Exists(Path.Combine(_backup, @"TIDE\Mine.zip")));
    }

    [TestMethod]
    public void TheOfferIsRecordedOnce_AndARemovalThatWasNotSeenToEnd_IsFinishedOnTheNextStart()
    {
        OldInstallRemoval removal = NewRemoval();

        Assert.AreEqual(OldInstallStage.None, removal.Stage);

        Assert.IsTrue(removal.TryRecordOffered(_old));
        Assert.IsFalse(NewRemoval().TryRecordOffered(_old), "A second start of Tomb Editor never asks too.");
        Assert.AreEqual(OldInstallStage.Offered, NewRemoval().Stage);

        // The tool closed while the uninstaller ran: the state says so, and the shortcut it deleted waits in the temporary folder.
        string work = Directory.CreateDirectory(Path.Combine(_scratch, "Work")).FullName;
        File.Copy(_shortcut, Path.Combine(work, "shortcut0.lnk"));
        File.Delete(_shortcut);
        File.WriteAllText(_stateFile, "{\"Stage\":2,\"Folder\":" + JsonSerializer.Serialize(_old) + ",\"WorkFolder\":" + JsonSerializer.Serialize(work) + "}");

        Assert.AreEqual(OldInstallStage.Removing, NewRemoval().Stage);

        // While the uninstaller still runs from its copy, nothing is put back: it could still delete it. A copy of ping stands in for it.
        string copy = Path.Combine(work, "uninstall.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), copy);

        using (Process running = Process.Start(new ProcessStartInfo(copy, "-n 30 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true })
            ?? throw new InvalidOperationException("The stand-in did not start."))
        {
            try
            {
                NewRemoval().FinishInterrupted();

                Assert.IsFalse(File.Exists(_shortcut));
                Assert.AreEqual(OldInstallStage.Removing, NewRemoval().Stage);
            }
            finally
            {
                running.Kill();
                running.WaitForExit();
            }
        }

        NewRemoval().FinishInterrupted();

        Assert.IsTrue(File.Exists(_shortcut));
        Assert.IsFalse(Directory.Exists(work));
        Assert.AreEqual(OldInstallStage.Finished, NewRemoval().Stage);
    }

    [TestMethod]
    public void AStateFileThatCannotBeRead_CountsAsOffered()
    {
        WriteFile(Path.GetDirectoryName(_stateFile) ?? _scratch, OldInstallRemoval.StateFileName, "not json");

        Assert.AreEqual(OldInstallStage.Offered, NewRemoval().Stage);
    }

    private Task<OldInstallResult> RemoveAsync(UninstallerLauncher launcher)
        => NewRemoval().RemoveAsync(_old, [@"TIDE\Mine.zip"], _backup, launcher);

    private OldInstallRemoval NewRemoval()
        => new(_stateFile, _install, [_shortcut]);

    private static void WriteFile(string root, string relativePath, string content)
    {
        string path = Path.Combine(root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? root);
        File.WriteAllText(path, content);
    }
}
