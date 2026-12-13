#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace SoundTool.Undo;

/// <summary>
/// The catalog as the undo history keeps it: the sounds in the order of the list and the selected sound.
/// </summary>
/// <remarks>
/// Two states are equal when their sounds are. The selection travels with the state, so an undo puts it back, but a change that only moved the
/// selection is no change of the catalog and records no step.
/// </remarks>
/// <param name="Sounds">The sounds, in the order of the list.</param>
/// <param name="SelectedId">The id of the selected sound, or <see langword="null"/> for none.</param>
public sealed record CatalogState(IReadOnlyList<SoundState> Sounds, int? SelectedId)
{
    /// <inheritdoc />
    public bool Equals(CatalogState? other)
        => other is not null && Sounds.SequenceEqual(other.Sounds);

    /// <inheritdoc />
    public override int GetHashCode()
        => Sounds.Count;
}
