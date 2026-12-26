#nullable enable

using System;
using System.Linq;
using TombEditor.Modes;
using TombEditor.Objects;
using TombEditor.Picks;
using TombEditor.Selection;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The placement mode of the user: a click on a sector places an object of a kind, or the item that is chosen in the item browser.
/// </summary>
/// <param name="selection">The selection of the user.</param>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="picks">What the user picked: the texture, the items, the bookmark and the color.</param>
/// <param name="objects">Makes the objects.</param>
internal sealed class ObjectClickPlacement(ISelectionService selection, IModeService modes, IPickService picks, UserObjectServices objects)
{
    /// <summary>Starts the placement mode of the editor for a kind of object, as the Add commands do: the user then clicks a sector.</summary>
    /// <param name="kind">The kind; not a moveable or a static mesh (see <see cref="BeginItemPlacement"/>).</param>
    public void BeginPlacement(AddableObjectKind kind)
    {
        if (kind is AddableObjectKind.Moveable or AddableObjectKind.Static)
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "An item is placed with BeginItemPlacement.");

        objects.EnsureCanAdd(kind);

        // A flyby camera follows the object that is selected when the user clicks.
        modes.SetAction(new EditorActionPlace(false, (_, _) => objects.CreateAfter(kind, null, selection.Object)));
    }

    /// <summary>Starts the placement mode of the editor for the item that is chosen in the item browser.</summary>
    public void BeginItemPlacement()
    {
        ItemType item = GetChosenItem();
        Room? room = selection.Room;

        if (!item.IsStatic && room is not null && room.Alternated && room.AlternateRoom is null)
            throw new CommandRefusedException(FlipRoomObjects.Refusal, PopupType.Info);

        modes.SetAction(new EditorActionPlace(false, (_, _) => ItemInstance.FromItemType(item)));
    }

    /// <summary>Starts the placement mode of the editor for the imported geometry that is chosen, or for the first one of the level when none is chosen; what is chosen counts at the click.</summary>
    public void BeginImportedGeometryPlacement()
        => modes.SetAction(new EditorActionPlace(false, (level, _) => new ImportedGeometryInstance { Model = GetGeometryToPlace(level) }));

    /// <summary>Gets the item that is chosen in the item browser.</summary>
    /// <returns>The item.</returns>
    public ItemType GetChosenItem()
    {
        foreach (var chosen in picks.ChosenItems)
        {
            if (chosen is WadMoveable moveable)
                return new ItemType(moveable.Id);

            if (chosen is WadStatic staticMesh)
                return new ItemType(staticMesh.Id);
        }

        throw new CommandRefusedException("Select an item first.", PopupType.Error);
    }

    // A chosen item leaves no geometry chosen. The browser of the geometries shows the first one that is loaded until another one is picked.
    private ImportedGeometry? GetGeometryToPlace(Level level)
        => picks.ChosenItems.OfType<ImportedGeometry>().FirstOrDefault()
            ?? level.Settings.ImportedGeometries.FirstOrDefault(static geometry => geometry.LoadException is null && geometry.LoadedModel is not null);
}
