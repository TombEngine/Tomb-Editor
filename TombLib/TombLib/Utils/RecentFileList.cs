#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Utils;

/// <summary>A file in a list of recent files, with the time at which it was opened or saved last.</summary>
/// <param name="Path">The full path of the file.</param>
/// <param name="Opened">The time of the last opening or saving, in UTC.</param>
public sealed record RecentFileEntry(string Path, DateTime Opened);

/// <summary>
/// The rules of a list of recent files that two instances of a tool may write at the same time: every entry carries the time at which its file was opened last, and the list
/// is the newest entries of the paths, sorted by that time. The functions are pure.
/// </summary>
/// <remarks>
/// <para>
/// The settings files keep the list as a set (the merge of two instances keeps what each side added and took away), and such a merge does not keep an order, nor does it
/// move an entry that is in the file already. The time in the entry carries the order instead: opening a file again replaces its entry with a newer one, which the merge sees as
/// one removal and one addition, and the order is made again from the times whenever the list is read.
/// </para>
/// <para>
/// A store must keep the list in the settings document as it is (no folding of duplicates, no cap in its normalizing): the merge writes the raw list and remembers the document, so
/// an entry that the store dropped only from the document would stay in the file for good. <see cref="Open"/> and an empty list do the folding and the capping before the save,
/// and the merge then removes every entry that they dropped.
/// </para>
/// </remarks>
public static class RecentFileList
{
    /// <summary>The number of files that a list keeps.</summary>
    public const int DefaultMaxCount = 10;

    // A time later than the clock by more than this is no opening but a damaged file or a clock that ran far ahead.
    private static readonly TimeSpan s_futureTolerance = TimeSpan.FromDays(1);

    /// <summary>Makes the canonical list: no blank paths, no path twice (compared without regard to case, the entry with the newest time stays), the times in UTC, the newest first, and at most <paramref name="maxCount"/> entries.</summary>
    /// <param name="entries">The entries in any order, or <see langword="null"/> for none.</param>
    /// <param name="maxCount">The number of entries to keep.</param>
    /// <returns>The list, the newest entry first.</returns>
    public static IReadOnlyList<RecentFileEntry> Normalize(IEnumerable<RecentFileEntry?>? entries, int maxCount = DefaultMaxCount)
    {
        return
        [
            .. (entries ?? [])
                .OfType<RecentFileEntry>()
                .Where(static entry => !string.IsNullOrWhiteSpace(entry.Path))
                .Select(static entry => entry with { Opened = ToUtc(entry.Opened) })
                .GroupBy(static entry => entry.Path, StringComparer.OrdinalIgnoreCase)
                .Select(static group => group.OrderByDescending(static entry => entry.Opened).First())
                .OrderByDescending(static entry => entry.Opened)
                .ThenBy(static entry => entry.Path, StringComparer.OrdinalIgnoreCase)
                .Take(maxCount)
        ];
    }

    /// <summary>Records that a file was opened or saved: its entry gets a new time, which is later than every time in the list, so the file is the newest.</summary>
    /// <param name="entries">The list as it is. Entries that are folded or beyond the cap are not in the result, so a save removes them from the file.</param>
    /// <param name="path">The path of the file; its spelling replaces the spelling of an entry of the same path.</param>
    /// <param name="nowUtc">The time of the opening, in UTC.</param>
    /// <param name="maxCount">The number of entries to keep.</param>
    /// <returns>The new list, the newest entry first.</returns>
    public static IReadOnlyList<RecentFileEntry> Open(IEnumerable<RecentFileEntry?>? entries, string path, DateTime nowUtc, int maxCount = DefaultMaxCount)
    {
        nowUtc = ToUtc(nowUtc);

        // An entry from the far future is pulled back to the time now, so it cannot hold every later opening below it.
        var ceiling = nowUtc > DateTime.MaxValue - s_futureTolerance ? DateTime.MaxValue : nowUtc + s_futureTolerance;
        var current = Normalize(entries, int.MaxValue)
            .Select(entry => entry.Opened > ceiling ? entry with { Opened = nowUtc } : entry)
            .ToList();

        // A clock that stands still or went back (two openings within one tick, another computer) still puts the file on top.
        var newest = current.Count > 0 ? current.Max(static entry => entry.Opened) : DateTime.MinValue;
        var opened = nowUtc;

        if (nowUtc <= newest)
            opened = newest.Ticks >= DateTime.MaxValue.Ticks ? newest : newest.AddTicks(1);

        var others = current.Where(entry => !string.Equals(entry.Path, path, StringComparison.OrdinalIgnoreCase));

        return Normalize(others.Prepend(new RecentFileEntry(path, opened)), maxCount);
    }

    /// <summary>
    /// Makes the list from paths that an earlier version kept in order, the newest first: the times fall by one second from the first path on, so the order survives.
    /// </summary>
    /// <param name="paths">The paths, the newest first, or <see langword="null"/> for none.</param>
    /// <param name="nowUtc">The time of the newest entry, in UTC.</param>
    /// <param name="maxCount">The number of entries to keep.</param>
    /// <returns>The list, the newest entry first.</returns>
    public static IReadOnlyList<RecentFileEntry> FromNewestFirst(IEnumerable<string?>? paths, DateTime nowUtc, int maxCount = DefaultMaxCount)
    {
        nowUtc = ToUtc(nowUtc);

        var distinct = (paths ?? [])
            .OfType<string>()
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        return Normalize(distinct.Select((path, index) => new RecentFileEntry(path, nowUtc.AddSeconds(-index))), maxCount);
    }

    /// <summary>Gets the paths of a list, the newest first.</summary>
    /// <param name="entries">The entries in any order, or <see langword="null"/> for none.</param>
    /// <param name="maxCount">The number of paths to give; a file may hold more entries than a list keeps.</param>
    /// <returns>The paths, the newest first; a path that is in the list twice is there once.</returns>
    public static IReadOnlyList<string> NewestFirst(IEnumerable<RecentFileEntry?>? entries, int maxCount = DefaultMaxCount)
    {
        return [.. Normalize(entries, maxCount).Select(static entry => entry.Path)];
    }

    // The contract of a time in the settings is UTC: a time that says nothing about its zone (a hand-edited "2026-12-13T18:00:00") is UTC, not local time.
    private static DateTime ToUtc(DateTime time)
        => time.Kind switch
        {
            DateTimeKind.Utc => time,
            DateTimeKind.Unspecified => DateTime.SpecifyKind(time, DateTimeKind.Utc),
            _ => time.ToUniversalTime()
        };
}
