using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// Reads what the extension keeps in the files of the open wads, such as whose work a model is, or the settings to import it again. It can be used on any thread.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="IWadEdit.SetOwnData"/> changes it in the destination wad. The data belongs to the wad and is saved with it; Tomb Editor and the compiled levels do not use it. An object that is copied into another
/// wad leaves it behind, and it does not follow an object to another slot, so the extension does both itself where it needs to. A wad that is converted to TombEngine keeps it as it is, although the objects have
/// other slots there. Other extensions do not see it.
/// </para>
/// <para>
/// An undo or a redo can change it, and another wad has its own. So read it again when <see cref="IOpenWads.Opened"/> or <see cref="IOpenWads.Changed"/> is raised; that is quick, and data that did not change is equal.
/// </para>
/// </remarks>
public interface IOwnWadData
{
    /// <summary>Reads the data.</summary>
    /// <param name="place">The place of the wad.</param>
    /// <returns>The data, or <see langword="null"/> when the extension keeps nothing in the wad or none is open there.</returns>
    ExtensionData? Read(WadPlace place);
}
