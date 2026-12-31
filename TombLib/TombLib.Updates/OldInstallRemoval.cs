using NLog;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Velopack.Locators;

namespace TombLib.Updates;

/// <summary>
/// How far the hand-off from an install of the NSIS installer went, as the state file records it.
/// </summary>
public enum OldInstallStage
{
    /// <summary>The removal was never offered.</summary>
    None,

    /// <summary>The removal was offered; the user declined it, or the old install stayed.</summary>
    Offered,

    /// <summary>The uninstaller was started and the tool did not see it end.</summary>
    Removing,

    /// <summary>The uninstaller ended, and the file types and shortcuts of this install were registered again.</summary>
    Finished
}

/// <summary>
/// What the removal of an old install came to.
/// </summary>
public enum OldInstallOutcome
{
    /// <summary>The uninstaller removed the old install.</summary>
    Removed,

    /// <summary>The old install stays: the administrator prompt or the uninstaller was declined.</summary>
    NotRemoved,

    /// <summary>The removal could not start, and nothing changed.</summary>
    Failed,

    /// <summary>The uninstaller started, but its end could not be followed: the copies stay, and the next start registers this install again.</summary>
    Unknown
}

/// <summary>
/// What became of the start of an uninstaller.
/// </summary>
/// <param name="Started">Whether it started; <see langword="false"/> when the user declined the administrator prompt and nothing ran.</param>
/// <param name="ExitCode">Its exit code, or <see langword="null"/> when it started but its end could not be followed.</param>
public sealed record UninstallerRun(bool Started, int? ExitCode)
{
    /// <summary>Gets the run that the user declined at the administrator prompt.</summary>
    public static UninstallerRun Declined { get; } = new(false, null);
}

/// <summary>
/// The result of the removal of an old install.
/// </summary>
/// <param name="Outcome">What it came to.</param>
/// <param name="BackupFolder">The folder that holds the copies of the files the uninstaller would have deleted, or <see langword="null"/> when there
/// was nothing to copy, or the old install is untouched and the copies were removed again.</param>
/// <param name="FolderRemains">Whether the install folder is still there, which it is when it holds the user's own files.</param>
/// <param name="Error">Why the removal could not start, for <see cref="OldInstallOutcome.Failed"/>.</param>
public sealed record OldInstallResult(OldInstallOutcome Outcome, string? BackupFolder, bool FolderRemains, string? Error);

/// <summary>
/// Starts the uninstaller of an old install as administrator and waits for it.
/// </summary>
/// <param name="executable">The uninstaller to run.</param>
/// <param name="arguments">Its command line.</param>
/// <returns>What became of it. An exception means that it did not start.</returns>
public delegate Task<UninstallerRun> UninstallerLauncher(string executable, string arguments);

/// <summary>
/// Hands over from an install of the old NSIS installer: runs its uninstaller after the files it would take with it were copied away, then
/// registers the file types and shortcuts of this install again, since the uninstaller removes the file types and the desktop shortcut of the same
/// name.
/// </summary>
/// <remarks>
/// The uninstaller runs from a copy in a temporary folder, with the install folder in its <c>_?=</c> switch (as an NSIS uninstaller does by itself),
/// so the process that ends is the one that uninstalls, and the uninstaller in the install folder is deleted with the rest. The state file records
/// each step, so the removal is offered once, and a tool that closed while the uninstaller ran registers again on its next start.
/// </remarks>
public sealed class OldInstallRemoval
{
    /// <summary>The name of the state file, in the shared folder of the user data.</summary>
    public const string StateFileName = "OldInstall.json";

    /// <summary>The name of the shortcuts that Velopack makes for Tomb Editor, on the desktop and in the Start menu.</summary>
    public const string MainShortcutName = "Tomb Editor.lnk";

    private const string UninstallerFileName = "uninstall.exe";
    private const int ErrorCancelled = 1223;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly string _stateFile;
    private readonly string _installFolder;
    private readonly IReadOnlyList<string> _shortcuts;

    /// <summary>
    /// Creates the removal.
    /// </summary>
    /// <param name="stateFile">The state file (<see cref="StateFileName"/> in the shared folder of the user data).</param>
    /// <param name="installFolder">The folder of the running executables, whose file types and shortcuts are registered again.</param>
    /// <param name="shortcuts">The shortcuts of this install that the uninstaller may delete, or <see langword="null"/> for the shortcuts named
    /// <see cref="MainShortcutName"/> on the desktop and in the Start menu of the user.</param>
    public OldInstallRemoval(string stateFile, string installFolder, IReadOnlyList<string>? shortcuts = null)
    {
        _stateFile = stateFile;
        _installFolder = installFolder;
        _shortcuts = shortcuts ??
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), MainShortcutName),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), MainShortcutName)
        ];
    }

    /// <summary>Gets how far the hand-off went.</summary>
    public OldInstallStage Stage => ReadState()?.Stage ?? OldInstallStage.None;

    /// <summary>
    /// Tells whether the process runs from an install of Velopack, the only kind that hands over: a portable copy or a build folder never offers
    /// to remove anything.
    /// </summary>
    /// <returns><see langword="true"/> for an installed copy.</returns>
    public static bool RunsFromInstall()
    {
        try
        {
            IVelopackLocator locator = VelopackLocator.Current;

            return locator.CurrentlyInstalledVersion is not null && !locator.IsPortable;
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    /// Records that the removal is offered, before the user answers, so it is never offered again. Only one tool gets to: the state file is
    /// created, never written over here.
    /// </summary>
    /// <param name="folder">The install folder.</param>
    /// <returns><see langword="true"/> when this call made the offer; <see langword="false"/> when it was made before, or the state could not
    /// be written.</returns>
    public bool TryRecordOffered(string folder)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_stateFile) ?? _stateFile);

            using var stream = new FileStream(_stateFile, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            JsonSerializer.Serialize(stream, new StateRecord(OldInstallStage.Offered, folder, null));

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Info(exception, "The removal of the old install was offered already, or its state could not be written to {0}.", _stateFile);

            return false;
        }
    }

    /// <summary>
    /// Completes a removal whose tool closed while the uninstaller ran: puts back the shortcuts it deleted and registers the file types and
    /// shortcuts again. Does nothing in any other stage.
    /// </summary>
    public void FinishInterrupted()
    {
        StateRecord? state = ReadState();

        if (state is not { Stage: OldInstallStage.Removing })
            return;

        // The uninstaller still runs from its copy: it may still delete the shortcut and the file types, so the next start looks again.
        if (IsInUse(state.WorkFolder is null ? null : Path.Combine(state.WorkFolder, UninstallerFileName)))
            return;

        s_logger.Info("The removal of the old install in {0} was not seen to end; the shell integration is registered again.", state.Folder);

        RestoreAndRegister(state.WorkFolder);
        TryDeleteFolder(state.WorkFolder);
        WriteState(state with { Stage = OldInstallStage.Finished, WorkFolder = null });
    }

    /// <summary>
    /// Copies the files the uninstaller would take with it, runs the uninstaller as administrator, and registers this install again.
    /// </summary>
    /// <param name="folder">The install folder, which holds the uninstaller.</param>
    /// <param name="savedFiles">The files to copy first, relative to the install folder.</param>
    /// <param name="backupFolder">The folder for the copies; a free name is taken when it exists.</param>
    /// <param name="launcher">Starts the uninstaller, or <see langword="null"/> for <see cref="LaunchElevatedAsync"/>.</param>
    /// <param name="cancellationToken">A token that stops the copy. Once the uninstaller runs, the removal is always waited for: the copies and
    /// the shortcuts must outlast it.</param>
    /// <returns>The result.</returns>
    public async Task<OldInstallResult> RemoveAsync(string folder, IReadOnlyList<string> savedFiles, string backupFolder,
        UninstallerLauncher? launcher = null, CancellationToken cancellationToken = default)
    {
        launcher ??= LaunchElevatedAsync;

        string uninstaller = Path.Combine(folder, UninstallerFileName);
        string? backup = null;

        if (savedFiles.Count > 0)
        {
            backup = GetFreeFolder(backupFolder);

            try
            {
                await Task.Run(() => CopyFiles(folder, savedFiles, backup), cancellationToken);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                s_logger.Warn(exception, "The files of the old install could not be copied to {0}; the old install stays.", backup);
                TryDeleteFolder(backup);

                string error = "Its files could not be copied to " + backup + ": " + exception.Message;

                return new OldInstallResult(OldInstallOutcome.Failed, null, true, error);
            }
        }

        string work = Path.Combine(Path.GetTempPath(), "TombEditor-OldInstall-" + Guid.NewGuid().ToString("N"));
        UninstallerRun run;

        try
        {
            Directory.CreateDirectory(work);
            SaveShortcuts(work);

            string copy = Path.Combine(work, UninstallerFileName);
            File.Copy(uninstaller, copy);

            WriteState(new StateRecord(OldInstallStage.Removing, folder, work));
            s_logger.Info("Running the uninstaller of the old install in {0}.", folder);

            // The launcher throws only when the uninstaller did not start; once it runs, every outcome comes back as a value.
            run = await launcher(copy, "_?=" + Path.TrimEndingDirectorySeparator(folder));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            s_logger.Warn(exception, "The uninstaller of the old install in {0} could not run.", folder);
            Rollback(folder, work, backup);

            return new OldInstallResult(OldInstallOutcome.Failed, null, true, exception.Message);
        }

        if (!run.Started)
        {
            s_logger.Info("The administrator prompt for the uninstaller of the old install was declined.");
            Rollback(folder, work, backup);

            return new OldInstallResult(OldInstallOutcome.NotRemoved, null, true, null);
        }

        bool removed = !File.Exists(uninstaller);

        // It started, but where it is cannot be told (even with its uninstaller gone, it may still delete the shortcut and the file types): the
        // copies stay, and the state stays at removing, so the next start finishes once the uninstaller no longer runs.
        if (run.ExitCode is null)
        {
            s_logger.Warn("The uninstaller of the old install in {0} started, but its end could not be followed.", folder);

            return new OldInstallResult(OldInstallOutcome.Unknown, backup, Directory.Exists(folder), null);
        }

        // It ran: its first step takes the file types away, whatever it does after.
        RestoreAndRegister(work);
        TryDeleteFolder(work);
        WriteState(new StateRecord(OldInstallStage.Finished, folder, null));

        s_logger.Info("The uninstaller of the old install ended with {0}; the install is {1}.", run.ExitCode, removed ? "removed" : "still there");

        // Declined in the uninstaller: when none of the files it would have taken is gone, the copies are not needed.
        if (!removed && backup is not null && savedFiles.All(file => File.Exists(Path.Combine(folder, file))))
        {
            TryDeleteFolder(backup);
            backup = null;
        }

        return new OldInstallResult(removed ? OldInstallOutcome.Removed : OldInstallOutcome.NotRemoved, backup, Directory.Exists(folder), null);
    }

    /// <summary>
    /// Starts a program as administrator and waits for it to end.
    /// </summary>
    /// <param name="executable">The program.</param>
    /// <param name="arguments">Its command line.</param>
    /// <returns>What became of it.</returns>
    /// <exception cref="Win32Exception">The program could not start for another reason than a declined prompt.</exception>
    public static async Task<UninstallerRun> LaunchElevatedAsync(string executable, string arguments)
    {
        var start = new ProcessStartInfo(executable, arguments)
        {
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = Path.GetDirectoryName(executable) ?? string.Empty
        };

        Process? process;

        try
        {
            process = Process.Start(start);
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == ErrorCancelled)
        {
            return UninstallerRun.Declined;
        }

        // Windows may hand the start to another process and give back no handle: it started, and cannot be followed.
        if (process is null)
            return new UninstallerRun(true, null);

        using (process)
        {
            try
            {
                await process.WaitForExitAsync();

                return new UninstallerRun(true, process.ExitCode);
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
            {
                s_logger.Warn(exception, "The uninstaller started, but it could not be followed.");

                return new UninstallerRun(true, null);
            }
        }
    }

    // The uninstaller did not run: the state goes back to offered, and the copies of the untouched files go.
    private void Rollback(string folder, string work, string? backup)
    {
        TryDeleteFolder(work);
        TryDeleteFolder(backup);
        WriteState(new StateRecord(OldInstallStage.Offered, folder, null));
    }

    private void RestoreAndRegister(string? work)
    {
        if (work is not null)
        {
            for (int index = 0; index < _shortcuts.Count; index++)
            {
                string saved = Path.Combine(work, SavedShortcutName(index));

                try
                {
                    if (File.Exists(saved) && !File.Exists(_shortcuts[index]))
                        File.Copy(saved, _shortcuts[index]);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    s_logger.Warn(exception, "The shortcut {0} could not be put back.", _shortcuts[index]);
                }
            }
        }

        SuiteShellIntegration.Register(_installFolder);
    }

    // The shortcuts of this install (their target lies in its root, the parent of the folder of the executables) that the uninstaller may delete.
    private void SaveShortcuts(string work)
    {
        string root = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(_installFolder)) ?? _installFolder;

        for (int index = 0; index < _shortcuts.Count; index++)
        {
            string shortcut = _shortcuts[index];

            try
            {
                if (File.Exists(shortcut) && SuiteShellIntegration.IsInFolder(ShellShortcut.GetTarget(shortcut), root))
                    File.Copy(shortcut, Path.Combine(work, SavedShortcutName(index)));
            }
            catch (Exception exception) when (IsShortcutFailure(exception))
            {
                s_logger.Warn(exception, "The shortcut {0} could not be saved; the uninstaller may delete it.", shortcut);
            }
        }
    }

    // The copy of an uninstaller that still runs: Windows refuses write access to the image of a running program (read access it allows).
    private static bool IsInUse(string? file)
    {
        if (file is null || !File.Exists(file))
            return false;

        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            return false;
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static bool IsShortcutFailure(Exception exception)
        => exception is IOException or UnauthorizedAccessException or COMException or InvalidCastException or ArgumentException;

    private static string SavedShortcutName(int index)
        => "shortcut" + index + ".lnk";

    private static void CopyFiles(string folder, IReadOnlyList<string> files, string backup)
    {
        foreach (string file in files)
        {
            string target = Path.Combine(backup, file);

            Directory.CreateDirectory(Path.GetDirectoryName(target) ?? backup);
            File.Copy(Path.Combine(folder, file), target);
        }
    }

    private static string GetFreeFolder(string folder)
    {
        string free = folder;

        for (int number = 2; Directory.Exists(free) || File.Exists(free); number++)
            free = folder + " (" + number + ")";

        return free;
    }

    private static void TryDeleteFolder(string? folder)
    {
        if (folder is null || !Directory.Exists(folder))
            return;

        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Info(exception, "The temporary folder {0} could not be deleted.", folder);
        }
    }

    private StateRecord? ReadState()
    {
        try
        {
            return File.Exists(_stateFile) ? JsonSerializer.Deserialize<StateRecord>(File.ReadAllText(_stateFile)) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            // A state that cannot be read counts as offered: the question is never asked twice.
            s_logger.Warn(exception, "The state of the old install in {0} could not be read.", _stateFile);

            return new StateRecord(OldInstallStage.Offered, string.Empty, null);
        }
    }

    private void WriteState(StateRecord state)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_stateFile) ?? _stateFile);
            File.WriteAllText(_stateFile, JsonSerializer.Serialize(state));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, "The state of the old install could not be written to {0}.", _stateFile);
        }
    }

    private sealed record StateRecord(OldInstallStage Stage, string Folder, string? WorkFolder);
}
