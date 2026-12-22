#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// Cuts one page out of a list that a query answers, so that a list which grows with the level or the wad never floods the context of an agent: the page starts at an offset and holds at most a limit of
/// entries, and the answer says how many entries follow it.
/// </summary>
public static class AnswerPage
{
    /// <summary>The number of entries that a page holds when the arguments do not say.</summary>
    public const int DefaultLimit = 50;

    /// <summary>The most entries that one page holds.</summary>
    public const int MaxLimit = 200;

    /// <summary>Takes a page of a list.</summary>
    /// <typeparam name="T">The type of the entries.</typeparam>
    /// <param name="items">The whole list.</param>
    /// <param name="offset">How many entries to skip, from 0.</param>
    /// <param name="limit">The most entries to take, from 1 to <see cref="MaxLimit"/>.</param>
    /// <returns>The entries of the page and the number of entries after it.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The offset is negative or the limit is out of its range.</exception>
    public static (IReadOnlyList<T> Items, int Remaining) Take<T>(IReadOnlyList<T> items, int offset, int limit)
        => Take(items, offset, limit, MaxLimit);

    /// <summary>Takes a page of a list whose pages hold at most another number of entries than <see cref="MaxLimit"/>.</summary>
    /// <typeparam name="T">The type of the entries.</typeparam>
    /// <param name="items">The whole list.</param>
    /// <param name="offset">How many entries to skip, from 0.</param>
    /// <param name="limit">The most entries to take, from 1 to <paramref name="maxLimit"/>.</param>
    /// <param name="maxLimit">The most entries that one page of this list holds.</param>
    /// <returns>The entries of the page and the number of entries after it.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The offset is negative or the limit is out of its range.</exception>
    public static (IReadOnlyList<T> Items, int Remaining) Take<T>(IReadOnlyList<T> items, int offset, int limit, int maxLimit)
    {
        Check(offset, limit, maxLimit);

        T[] page = [.. items.Skip(offset).Take(limit)];

        return (page, Math.Max(0, items.Count - offset - page.Length));
    }

    /// <summary>Checks the offset and the limit of a page before the list is read, for a query whose list is expensive to make.</summary>
    /// <param name="offset">How many entries to skip, from 0.</param>
    /// <param name="limit">The most entries to take, from 1 to <paramref name="maxLimit"/>.</param>
    /// <param name="maxLimit">The most entries that one page of this list holds.</param>
    /// <exception cref="CommandInvalidArgumentsException">The offset is negative or the limit is out of its range.</exception>
    public static void Check(int offset, int limit, int maxLimit = MaxLimit)
    {
        if (offset < 0)
            throw new CommandInvalidArgumentsException($"The offset {offset} is negative; pass 0 for the first page.");

        if (limit < 1 || limit > maxLimit)
            throw new CommandInvalidArgumentsException($"The limit {limit} is out of range; pass from 1 to {maxLimit}.");
    }
}
