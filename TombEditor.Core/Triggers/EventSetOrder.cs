#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor.Triggers;

/// <summary>The order in which the list of the event set editor shows event sets, which the level has too after a change.</summary>
public static class EventSetOrder
{
    /// <summary>What stands between the names of nested folders.</summary>
    public const char FolderSeparator = '/';

    /// <summary>Puts the sets of a folder together, at the place where the folder comes first.</summary>
    /// <typeparam name="T">What has an event set.</typeparam>
    /// <param name="items">The items in the order of the level.</param>
    /// <param name="getSet">Gets the event set of an item.</param>
    /// <returns>The items in the order of the list.</returns>
    public static List<T> Sort<T>(IEnumerable<T> items, Func<T, EventSet> getSet)
    {
        var root = new Folder<T>();

        foreach (T item in items)
        {
            Folder<T> folder = root;

            foreach (string name in (getSet(item).Folder ?? string.Empty).Split(FolderSeparator, StringSplitOptions.RemoveEmptyEntries))
                folder = folder.Open(name);

            folder.Entries.Add(([item], null));
        }

        return [.. root.GetAll()];
    }

    private sealed class Folder<T>
    {
        private readonly Dictionary<string, Folder<T>> _folders = [];

        public List<(T[] Items, Folder<T>? Folder)> Entries { get; } = [];

        public Folder<T> Open(string name)
        {
            if (_folders.TryGetValue(name, out Folder<T>? folder))
                return folder;

            folder = _folders[name] = new Folder<T>();
            Entries.Add(([], folder));

            return folder;
        }

        public IEnumerable<T> GetAll()
            => Entries.SelectMany(static entry => entry.Folder?.GetAll() ?? entry.Items);
    }
}
