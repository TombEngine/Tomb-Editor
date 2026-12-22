#nullable enable

using System;
using System.IO;
using TombEditor.Commands.LevelFiles;
using TombEditor.Composition;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Agent;

/// <summary>
/// Saves a backup copy of a level before the first action of an agent on it, so no agent session can lose the work of the user: whatever the agent changes, saves over or replaces, the level as
/// it was before that is in the backup.
/// </summary>
/// <remarks>
/// <para>
/// The backup is the level as the editor holds it, unsaved changes included, written next to the level file as <c>&lt;level&gt;.agent-&lt;time&gt;.backup.prj2</c>; a level that was never
/// saved goes to <see cref="UntitledFolder"/>. The newest backups of a level are kept and older ones removed (<see cref="AgentSessionBackup"/>, which says how they are named and how many are kept).
/// </para>
/// <para>
/// Nothing is written for a level that has nothing to lose: a level that was never saved and has no changes (a new empty level), or a level of a newer version of the editor, which this
/// version cannot write without dropping its unknown data and which nobody can save over.
/// </para>
/// </remarks>
/// <param name="editor">Gives the editor whose level is backed up.</param>
/// <param name="backups">Where the backups go, how they are named and how many are kept.</param>
public sealed class LevelAgentBackup(EditorAccessor editor, AgentSessionBackup backups)
{
    /// <summary>Gets the folder of the backups of a level that was never saved, in the user data of Tomb Editor.</summary>
    public static string UntitledFolder
        => Path.Combine(SuiteUserData.GetToolFolder(SuiteUserData.TombEditor), "AgentBackups");

    /// <summary>Creates the rules of the backups of levels: <c>.prj2</c> files, the untitled ones in <see cref="UntitledFolder"/>, the default number kept.</summary>
    /// <returns>The rules.</returns>
    public static AgentSessionBackup CreateBackups()
        => new(LevelFileServices.Extension, UntitledFolder);

    /// <summary>
    /// Writes a backup of the level, unless it has nothing to lose. Call it on the UI thread, which owns the level, before an agent changes the level.
    /// </summary>
    /// <returns>The full path of the backup, which is an older one when the level did not change since, or <see langword="null"/> when the level has nothing to lose.</returns>
    /// <exception cref="IOException">The backup could not be written; the message says why.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder of the level cannot be written.</exception>
    public string? BackUp()
    {
        Editor current = editor.Current;
        Level level = current.Level;

        if (level.Settings.HasUnknownData)
            return null;

        string? file = string.IsNullOrEmpty(level.Settings.LevelFilePath) ? null : level.Settings.LevelFilePath;

        if (file is null && !current.HasUnsavedChanges)
            return null;

        return backups.Write(file, path => Write(path, level));
    }

    // Built in memory as the file overload of Prj2Writer does, then written straight to the new file: that overload goes through a temporary file beside the path, which a failed
    // write would leave behind.
    private static void Write(string path, Level level)
    {
        using var memory = new MemoryStream();
        Prj2Writer.SaveToPrj2(memory, level);

        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        memory.WriteTo(file);
    }
}
