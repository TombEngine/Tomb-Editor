namespace WadTool.Extensions;

/// <summary>
/// The places for a wad in the main window.
/// </summary>
public enum WadPlace
{
    /// <summary>The wad that the user edits and saves.</summary>
    Destination,

    /// <summary>The wad that objects are copied from. WadTool never saves it.</summary>
    Source
}
