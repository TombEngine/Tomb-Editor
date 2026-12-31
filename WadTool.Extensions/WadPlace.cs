namespace WadTool.Extensions;

/// <summary>
/// Names a place for a wad in WadTool. A later version of WadTool can have more places than the two of the main window.
/// </summary>
/// <param name="Id">The id of the place.</param>
public readonly record struct WadPlace(string Id)
{
    /// <summary>Gets the place of the wad that the user edits and saves.</summary>
    public static WadPlace Destination { get; } = new("destination");

    /// <summary>Gets the place of the wad that objects are copied from. WadTool never saves it.</summary>
    public static WadPlace Source { get; } = new("source");
}
