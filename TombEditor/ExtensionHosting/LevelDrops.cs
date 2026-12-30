#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.LevelFiles;
using TombLib.Extensions.Hosting;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Hands the files that were dropped on the 3D view to the extensions that take them.
/// </summary>
/// <param name="notices">Calls the extensions.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to call the extensions at once.</param>
internal sealed class LevelDrops(ExtensionNotices notices, IUiDispatcher? dispatcher = null) : ILevelDrops
{
    private readonly List<(string[] Kinds, Func<FileDrop, Task> Handler)> _targets = [];

    /// <inheritdoc />
    public void Add(IReadOnlyCollection<string> fileExtensions, Func<FileDrop, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(fileExtensions);
        ArgumentNullException.ThrowIfNull(handler);

        string[] kinds = [.. fileExtensions];

        if (kinds.Length == 0)
            throw new ArgumentException("There is no kind of files.", nameof(fileExtensions));

        foreach (string kind in kinds)
        {
            if (kind is not ['.', _, ..])
                throw new ArgumentException($"'{kind}' is no end of a file name with its dot.", nameof(fileExtensions));

            if (DroppedFiles.IsOwnKind(kind, withModels: true))
                throw new ArgumentException($"The editor opens '{kind}' files itself.", nameof(fileExtensions));
        }

        lock (_targets)
            _targets.Add((kinds, handler));
    }

    /// <summary>Tells whether an extension takes one of the files.</summary>
    /// <param name="files">The files that are dragged.</param>
    /// <returns><see langword="true"/> when one does.</returns>
    public bool TakesAny(IEnumerable<string> files)
        => files.Any(file => FindHandler(file) is not null);

    /// <summary>Hands out the files, each to one extension. The extensions hear of them after the program that they come from has gone on.</summary>
    /// <param name="files">The files that were dropped.</param>
    /// <param name="findPoint">Finds what is under the mouse. It is asked only when an extension takes a file.</param>
    /// <returns>The number of files that extensions take.</returns>
    public int Drop(IReadOnlyList<string> files, Func<ToolPoint?> findPoint)
    {
        IGrouping<Func<FileDrop, Task>?, string>[] taken = [.. files.GroupBy(FindHandler).Where(static group => group.Key is not null)];

        if (taken.Length == 0)
            return 0;

        ToolPoint? point = findPoint();

        foreach (IGrouping<Func<FileDrop, Task>?, string> group in taken)
        {
            var drop = new FileDrop([.. group], point);

            if (dispatcher is null)
                notices.Raise(group.Key, drop);
            else
                dispatcher.PostNotice(() => notices.Raise(group.Key, drop));
        }

        return taken.Sum(static group => group.Count());
    }

    private Func<FileDrop, Task>? FindHandler(string file)
    {
        if (DroppedFiles.IsOwnKind(file, withModels: true))
            return null;

        lock (_targets)
            return _targets.FirstOrDefault(target => ExtensionNotices.Counts(target.Handler) && target.Kinds.Any(kind => file.EndsWith(kind, StringComparison.OrdinalIgnoreCase))).Handler;
    }
}
