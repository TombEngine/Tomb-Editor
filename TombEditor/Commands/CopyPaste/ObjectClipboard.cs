#nullable enable

using System;
using TombEditor.Commands.Objects;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Commands.CopyPaste;

/// <summary>Copies the object that a menu was opened over, and puts the object of the clipboard on a sector of the open level.</summary>
/// <param name="commands">The clipboard commands of the open level.</param>
/// <param name="placement">Puts objects on a sector of the open level.</param>
/// <param name="copy">Makes the clipboard data of the selected object.</param>
/// <param name="merge">Brings what the object of the clipboard needs into the level and gives the object.</param>
internal sealed class ObjectClipboard(
    ICurrent<ClipboardInteractiveCommands> commands,
    ICurrent<ObjectPlacement> placement,
    Func<ObjectClipboardData> copy,
    Func<ObjectClipboardData, ObjectInstance> merge)
{
    /// <summary>Copies the selected object (<see cref="ClipboardInteractiveCommands.TryCopyObject"/>).</summary>
    /// <param name="instance">The object that the user means, which is selected first when nothing is.</param>
    public void Copy(ObjectInstance instance)
        => commands.Value.TryCopyObject(instance, copy);

    /// <summary>Puts the object of the clipboard on a sector.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public void Paste(Room room, VectorInt2 sector)
        => placement.Value.Paste(room, sector, merge);
}
