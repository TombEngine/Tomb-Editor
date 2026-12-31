namespace TombEditor.Selection;

/// <summary>
/// What the user selected last: sectors or an object. The commands that raise and lower act on that one, or on the sectors when a trigger or a portal was selected after them.
/// </summary>
public enum LastSelectionType
{
    /// <summary>Nothing has been selected in this level yet.</summary>
    None,

    /// <summary>The sector selection was set last.</summary>
    Sector,

    /// <summary>An object that has a place in space (a spatial object) was selected last.</summary>
    SpatialObject,

    /// <summary>A trigger or a portal was selected after the sectors. It cannot be raised, so the sectors stay the target of the next raise.</summary>
    ObjectAfterSector
}
