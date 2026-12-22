namespace TombEditor.Selection;

/// <summary>
/// What the user selected last in the 3D view: sectors or an object that has a place in space. The commands that raise and lower act on that one.
/// </summary>
public enum LastSelectionType
{
    /// <summary>Nothing has been selected in this level yet.</summary>
    None,

    /// <summary>The sector selection was set last.</summary>
    Sector,

    /// <summary>An object that has a place in space (a spatial object) was selected last.</summary>
    SpatialObject
}
