namespace TombEditor.Selection;

/// <summary>
/// The sectors that the user selected in the selected room, the sectors that the pointer highlights, and what was selected last. One instance belongs to one level session
/// and starts with nothing selected.
/// </summary>
/// <remarks>
/// A change is committed first and then announced on the messenger of the editor (<see cref="SectorSelectionChangedMessage"/>, <see cref="SectorHighlightChangedMessage"/>). The values
/// can be read on any thread; the changes are made on the UI thread. Once its session ends, the service keeps its last values and ignores every change.
/// </remarks>
public interface ISectorSelectionService
{
    /// <summary>Gets the selected sectors, or <see cref="SectorSelection.None"/>.</summary>
    SectorSelection Selected { get; }

    /// <summary>Gets the sectors that the pointer highlights, or <see cref="SectorSelection.None"/>.</summary>
    SectorSelection Highlighted { get; }

    /// <summary>Gets what was selected last: sectors, a spatial object, or nothing yet.</summary>
    LastSelectionType LastKind { get; }

    /// <summary>
    /// Selects sectors. Any selection other than <see cref="SectorSelection.None"/> makes <see cref="LastKind"/> <see cref="LastSelectionType.Sector"/>, even when it equals the current one,
    /// because selecting the same sectors again after an object makes the sectors the target of the next raise.
    /// </summary>
    /// <param name="selection">The sectors, or <see cref="SectorSelection.None"/> for none.</param>
    void Select(SectorSelection selection);

    /// <summary>Selects no sectors. <see cref="LastKind"/> stays as it is.</summary>
    void Clear();

    /// <summary>Sets the sectors that the pointer highlights.</summary>
    /// <param name="highlight">The sectors, or <see cref="SectorSelection.None"/> for none.</param>
    void Highlight(SectorSelection highlight);

    /// <summary>Records that a spatial object was selected: <see cref="LastKind"/> becomes <see cref="LastSelectionType.SpatialObject"/>. The sector selection stays as it is.</summary>
    void NoteObjectSelected();
}
