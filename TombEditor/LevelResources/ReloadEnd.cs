#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Workbench.Commands;

namespace TombEditor.LevelResources;

/// <summary>The end of a command that reads files of the level again.</summary>
internal static class ReloadEnd
{
    /// <summary>Tells how a reload ended. The lists of the level show the user which files could not be read, so there is no message.</summary>
    /// <param name="files">What was read again.</param>
    /// <returns>How it ended: it failed when a file could not be read, with the paths of all such files.</returns>
    public static CommandEnd Of(IEnumerable<IReloadableResource> files)
    {
        string[] unread = [.. files.Where(static file => file.LoadException is not null).Select(static file => string.IsNullOrEmpty(file.GetPath()) ? "(no path)" : file.GetPath())];

        return unread.Length == 0 ? CommandEnd.Done : CommandEnd.Failed("These files could not be read: " + string.Join(", ", unread));
    }
}
