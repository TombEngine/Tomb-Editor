using System.Collections.Generic;
using TombEditor.Documents;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Triggers;

/// <summary>
/// Keeps the links of the selected objects, or of the triggers on the selected sectors while no object is selected, so a view that draws them in each frame finds them once for each selection and
/// each change of the level.
/// </summary>
public sealed class SelectedTriggerLinks
{
    private IReadOnlyList<TriggerLink>? _links;
    private int _changeNumber;

    /// <summary>Gets the links as the level is now.</summary>
    /// <param name="document">The document of the open level.</param>
    /// <param name="selection">The selection in that level.</param>
    /// <returns>The links, the same list as long as nothing changed.</returns>
    public IReadOnlyList<TriggerLink> Get(ILevelDocument document, ISelectionService selection)
    {
        int changeNumber = document.ChangeNumber;

        if (_links is null || changeNumber != _changeNumber)
        {
            _links = TriggerLinkFinder.Find(document.Level, selection.Object is null ? GetTriggersOnSectors(selection) : selection.Objects);
            _changeNumber = changeNumber;
        }

        return _links;
    }

    /// <summary>Drops the links, because other objects or sectors are selected or another level is open.</summary>
    public void Forget()
        => _links = null;

    // A trigger that lies on several of the sectors is there once.
    private static IReadOnlyList<ObjectInstance> GetTriggersOnSectors(ISelectionService selection)
    {
        if (selection.Room is not { } room || !selection.Sectors.Valid)
            return [];

        HashSet<TriggerInstance> triggers = [];
        SectorRegion region = selection.Sectors.Region.Intersect(room.LocalArea);

        foreach (SectorCell cell in region.Cells)
            triggers.UnionWith(room.Sectors[cell.Position.X, cell.Position.Y].Triggers);

        return [.. triggers];
    }
}
