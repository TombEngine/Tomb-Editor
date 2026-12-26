#nullable enable

using TombEditor.Documents;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.SectorEditing;

/// <summary>
/// The edits of sectors that only the mouse makes in the 3D view: the shapes and the terrain that a drag pulls out of the selected sectors, the stroke of the smooth tool, and the click that
/// turns sectors. The other edits of sectors are commands (<see cref="Commands.SectorServices"/>).
/// </summary>
/// <param name="document">The document of the level, which gives the step height and announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="roomRebuild">Builds the geometry of the rooms again.</param>
public sealed class SectorGestures(ILevelDocument document, EditorUndoManager history, ISelectionService selection, RoomRebuild roomRebuild)
{
    /// <summary>
    /// Gives a region the shape of a drag tool (<see cref="GroupShapeEdits.ApplyShape"/>) and rebuilds the geometry. It records nothing: a drag records its rooms when it starts, and puts the
    /// old heights back before each new shape.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="arrow">The arrow of the selection, which the shape rises toward.</param>
    /// <param name="tool">The tool that names the shape, from <see cref="EditorToolType.Ramp"/> to <see cref="EditorToolType.Pyramid"/>.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="heightScale">The height of the drag, in steps.</param>
    /// <param name="precise">Whether a step of the drag is a quarter step.</param>
    /// <param name="stepped">Whether each sector stays flat.</param>
    public void ApplyShape(Room room, SectorRegion region, ArrowType arrow, EditorToolType tool, SectorVerticalPart vertical, double heightScale, bool precise, bool stepped)
    {
        GroupShapeEdits.ApplyShape(room, region, arrow, tool, vertical, heightScale, document.IncrementReference, precise, stepped);
        roomRebuild.RebuildArea(room, region.Bounds);
    }

    /// <summary>Gives a region the heights of a height map (<see cref="GroupShapeEdits.ApplyHeightMap"/>) and rebuilds the geometry. It records nothing, as <see cref="ApplyShape"/>.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="arrow">The arrow of the selection, which the heights rise toward.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="heightMap">The heights, each a part of the height of the drag.</param>
    /// <param name="heightScale">The height of the drag, in steps.</param>
    /// <param name="precise">Whether a step of the drag is a quarter step.</param>
    /// <param name="raw">Whether the heights reach the bounds of the region at their full size instead of fading out toward them.</param>
    public void ApplyHeightMap(Room room, SectorRegion region, ArrowType arrow, SectorVerticalPart vertical, float[,] heightMap, float heightScale, bool precise, bool raw)
    {
        GroupShapeEdits.ApplyHeightMap(room, region, arrow, vertical, heightMap, heightScale, document.IncrementReference, precise, raw);
        roomRebuild.RebuildArea(room, region.Bounds);
    }

    /// <summary>Smooths the corners of one sector into the sectors that meet it. A sector that a wall portal leads out of does nothing: it belongs to the other room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The X of the sector.</param>
    /// <param name="z">The Z of the sector.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="stepHeight">The step height that the heights are rounded to, in world units.</param>
    /// <param name="record">Whether to push a geometry step of the room and the rooms next to it; a stroke does so for its first sector only.</param>
    public void Smooth(Room room, int x, int z, SectorVerticalPart vertical, int stepHeight, bool record)
    {
        if (room.GetSectorTryThroughPortal(x, z).Room != room)
            return;

        if (record)
            history.PushGeometryChanged(room.AndAdjoiningRooms);

        for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
            SurfaceHeightEdits.SmoothCorner(room, x, z, edge, vertical, stepHeight);

        roomRebuild.RebuildArea(room, new RectangleInt2(x, z, x, z));
    }

    /// <summary>Turns the sectors of a region by a quarter clockwise (<see cref="SectorShapeEdits.Turn"/>), as one geometry step.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="floor">Whether the floors turn instead of the ceilings; both surfaces of a wall turn together.</param>
    public void Turn(Room room, SectorRegion region, bool floor)
    {
        if (selection.Room is { } selected)
            history.PushGeometryChanged(selected);

        bool diagonalWallsTurned = SectorShapeEdits.Turn(room, region, floor);

        roomRebuild.RebuildArea(room, region.Bounds);
        document.AnnounceRoomGeometryChange(room);

        if (diagonalWallsTurned)
            document.AnnounceRoomSectorPropertiesChange(room);
    }
}
