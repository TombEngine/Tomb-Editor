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
internal sealed class LevelDrops(ExtensionNotices notices, IUiDispatcher? dispatcher = null)
{
    private readonly List<(string Extension, string[] Kinds, Func<FileDrop, Task> Handler)> _targets = [];

    /// <summary>Gives an extension the way to take files.</summary>
    /// <param name="extension">The id of the extension, by which it knows its own added faces.</param>
    /// <returns>The way to take files.</returns>
    public ILevelDrops For(string extension)
        => new OwnDrops(this, extension);

    private void Add(string extension, IReadOnlyCollection<string> fileExtensions, Func<FileDrop, Task> handler)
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
            _targets.Add((extension, kinds, handler));
    }

    /// <summary>Tells whether an extension takes one of the files.</summary>
    /// <param name="files">The files that are dragged.</param>
    /// <returns><see langword="true"/> when one does.</returns>
    public bool TakesAny(IEnumerable<string> files)
        => files.Any(file => FindTarget(file) is not null);

    /// <summary>Hands out the files, each to one extension. The extensions hear of them after the program that they come from has gone on.</summary>
    /// <param name="files">The files that were dropped.</param>
    /// <param name="findPoint">Finds what is under the mouse for an extension. It is asked only when one takes a file.</param>
    /// <returns>The number of files that extensions take.</returns>
    public int Drop(IReadOnlyList<string> files, Func<string, ToolPoint?> findPoint)
    {
        IGrouping<(string Extension, Func<FileDrop, Task> Handler)?, string>[] taken = [.. files.GroupBy(FindTarget).Where(static group => group.Key is not null)];

        foreach (IGrouping<(string Extension, Func<FileDrop, Task> Handler)?, string> group in taken)
        {
            (string extension, Func<FileDrop, Task> handler) = group.Key!.Value;
            var drop = new FileDrop([.. group], findPoint(extension));

            if (dispatcher is null)
                notices.Raise(handler, drop);
            else
                dispatcher.PostNotice(() => notices.Raise(handler, drop));
        }

        return taken.Sum(static group => group.Count());
    }

    private (string Extension, Func<FileDrop, Task> Handler)? FindTarget(string file)
    {
        if (DroppedFiles.IsOwnKind(file, withModels: true))
            return null;

        lock (_targets)
        {
            foreach ((string extension, string[] kinds, Func<FileDrop, Task> handler) in _targets)
            {
                if (ExtensionNotices.Counts(handler) && kinds.Any(kind => file.EndsWith(kind, StringComparison.OrdinalIgnoreCase)))
                    return (extension, handler);
            }
        }

        return null;
    }

    private sealed class OwnDrops(LevelDrops drops, string extension) : ILevelDrops
    {
        public void Add(IReadOnlyCollection<string> fileExtensions, Func<FileDrop, Task> handler)
            => drops.Add(extension, fileExtensions, handler);
    }
}
