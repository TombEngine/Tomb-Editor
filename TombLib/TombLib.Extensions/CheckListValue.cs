using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Extensions;

/// <summary>
/// The value of a <see cref="CheckListOption"/>: the entries that the user checked or unchecked against their default. An entry that is not in the list now keeps its choice until it is back.
/// </summary>
/// <param name="changed">Whether the entries that differ from their default are checked, by their names.</param>
public sealed class CheckListValue(IReadOnlyDictionary<string, bool> changed) : IEquatable<CheckListValue>
{
    private readonly Dictionary<string, bool> _changed = new(changed, StringComparer.Ordinal);

    /// <summary>Gets the value in which every entry has its default.</summary>
    public static CheckListValue Default { get; } = new(new Dictionary<string, bool>());

    /// <summary>Gets whether the entries that differ from their default are checked, by their names.</summary>
    public IReadOnlyDictionary<string, bool> Changed => _changed;

    /// <summary>
    /// Tells whether an entry is checked.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns>What the user chose, or the default of the entry.</returns>
    public bool IsChecked(CheckListEntry entry)
        => _changed.TryGetValue(entry.Name, out bool isChecked) ? isChecked : entry.IsChecked;

    /// <inheritdoc />
    public bool Equals(CheckListValue? other)
        => other is not null && _changed.Count == other._changed.Count && _changed.All(pair => other._changed.TryGetValue(pair.Key, out bool isChecked) && isChecked == pair.Value);

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => Equals(obj as CheckListValue);

    /// <inheritdoc />
    public override int GetHashCode()
        => _changed.Aggregate(0, static (hash, pair) => hash ^ HashCode.Combine(pair.Key, pair.Value));
}
