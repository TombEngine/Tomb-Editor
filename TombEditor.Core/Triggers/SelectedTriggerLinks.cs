using System.Collections.Generic;
using TombEditor.Documents;
using TombEditor.Selection;

namespace TombEditor.Triggers;

/// <summary>Keeps the links of the selected objects, so a view that draws them in each frame finds them once for each selection and each change of the level.</summary>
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
            _links = TriggerLinkFinder.Find(document.Level, selection.Objects);
            _changeNumber = changeNumber;
        }

        return _links;
    }

    /// <summary>Drops the links, because other objects are selected or another level is open.</summary>
    public void Forget()
        => _links = null;
}
