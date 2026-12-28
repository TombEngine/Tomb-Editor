#nullable enable

using System;
using System.Drawing;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>The brush and the pencil on faces: the pressed face gets the picked texture, and with the brush every face that the pointer reaches after it, only inside the selection if there is one.</summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="picks">The picked texture.</param>
/// <param name="edits">What puts the texture on a face.</param>
/// <param name="paintedSector">Finds the sector under the pointer, or none while the pointer paints nothing.</param>
/// <param name="redrawRoom">Has the view draw a room anew.</param>
/// <param name="room">The room of the stroke.</param>
/// <param name="pressed">The face that was pressed.</param>
/// <param name="paintsMoves">Whether the faces that the pointer reaches after the press get the texture too, as they do with the brush.</param>
internal sealed class TexturePaintGesture(
    ICurrent<ISelectionService> selection,
    ICurrent<IPickService> picks,
    ViewportEdits edits,
    Func<Point, PointedSector?> paintedSector,
    Action<Room?> redrawRoom,
    Room room,
    PointedSector pressed,
    bool paintsMoves) : RoomEditGesture(selection, redrawRoom, room)
{
    /// <inheritdoc/>
    public override void Begin()
        => edits.Texturing.ApplyTexture(Room, pressed.Position, pressed.Face, picks.Value.Texture);

    /// <inheritdoc/>
    public override bool Move(Point location)
    {
        if (!paintsMoves || paintedSector(location) is not { } pointed)
            return false;

        SectorSelection sectors = Selection.Sectors;

        if (!sectors.Empty && !(sectors.Valid && sectors.Region.Contains(pointed.Position)))
            return false;

        return edits.Texturing.ApplyTexture(Room, pointed.Position, pointed.Face, picks.Value.Texture, disableUndo: true);
    }
}
