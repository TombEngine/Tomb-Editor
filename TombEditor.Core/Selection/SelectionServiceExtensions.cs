using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;

namespace TombEditor.Selection;

/// <summary>
/// Helpers over <see cref="ISelectionService"/>.
/// </summary>
public static class SelectionServiceExtensions
{
    /// <summary>Gets every selected object on its own: the members of a selected group instead of the group, and the objects that are selected beside it.</summary>
    /// <param name="selection">The selection.</param>
    /// <returns>The objects, or an empty list when nothing is selected.</returns>
    public static IReadOnlyList<ObjectInstance> GetSingleObjects(this ISelectionService selection)
        => [.. selection.Objects.SelectMany(static instance => instance is ObjectGroup group ? group : Enumerable.Repeat(instance, 1))];
}
