#nullable enable

using NLog;
using System;
using System.IO;
using TombEditor.Commands.LevelFiles;
using TombEditor.Extensions;
using TombEditor.LevelFiles;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Workbench.Files;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Writes the copies of the open level that extensions ask for, and refuses those that would replace a file nobody wants to lose.
/// </summary>
/// <param name="sessions">Gives the open level.</param>
/// <param name="history">The undo history of the level, which knows whether its files are being loaded.</param>
/// <param name="user">Tells what the user is in the middle of.</param>
/// <param name="refusals">Says why a copy is refused.</param>
internal sealed class LevelCopies(ILevelSessionHost sessions, ICurrent<EditorUndoManager> history, IUserActivity user, LevelEditRefusals refusals)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Writes a copy, on the UI thread.</summary>
    /// <param name="path">The full path of the copy.</param>
    /// <param name="replaces">Whether to write over a file that exists.</param>
    /// <param name="run">The run of the extension that asks, or <see langword="null"/>.</param>
    /// <returns>What became of it.</returns>
    public LevelCopyOutcome Write(string path, bool replaces, ExtensionRun? run)
    {
        if (refusals.FindRefusal(sessions.Current, run, user) is { } refusal)
            return Refuse(refusal.Kind, refusal.Reason);

        Level level = sessions.Current!.Level;

        if (history.Value.Bridge.GetBlockReason() is { } blocked)
            return Refuse(RefusalKind.Busy, blocked);

        // A newer version has made it, and what this one does not know would be missing in the copy.
        if (level.Settings.HasUnknownData)
            return Refuse(RefusalKind.NotPossible, LevelFileServices.ReadOnlyMessage);

        if (!Path.IsPathFullyQualified(path) || !path.EndsWith(LevelFileServices.Extension, StringComparison.OrdinalIgnoreCase))
            return Refuse(RefusalKind.NotPossible, refusals.Describe("CopyName", path));

        // An imported level names a file that it was never saved to.
        if ((level.Settings.LevelFilePath is { Length: > 0 } own && FilePaths.AreSameFile(path, own)) || FilePaths.AreSameFile(path, level.KnownFile?.Path))
            return Refuse(RefusalKind.NotPossible, refusals.Describe("CopyOwnFile", path));

        if (!replaces && File.Exists(path))
            return Refuse(RefusalKind.NotPossible, refusals.Describe("CopyExists", path));

        try
        {
            LevelCopyFile.Write(level, path);

            return new LevelCopyOutcome(OutcomeKind.Done);
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Unable to write a copy of the level to '{0}'.", path);

            return Refuse(RefusalKind.Failed, exception.Message);
        }
    }

    private static LevelCopyOutcome Refuse(RefusalKind kind, string reason)
        => new(OutcomeKind.Refused) { Refusal = kind, Reason = reason };
}
