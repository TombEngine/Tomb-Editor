namespace TombLib.Extensions;

/// <summary>
/// Names a menu that opens with a right click and can hold commands of extensions. The library of each program lists the ones that it has.
/// </summary>
/// <param name="Id">The id of the menu. A program leaves out an id that it does not know.</param>
public readonly record struct ContextMenuPlace(string Id);
