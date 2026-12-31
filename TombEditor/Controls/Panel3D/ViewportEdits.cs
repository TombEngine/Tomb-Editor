#nullable enable

using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.LevelResources;
using TombEditor.Rooms;
using TombEditor.SectorEditing;
using TombEditor.Sessions;
using TombEditor.Texturing;

namespace TombEditor.Controls.Panel3D;

/// <summary>
/// What the user changes in the open level with the pointer in the 3D view. The view lives across levels, so a service is asked for at each use and not kept.
/// </summary>
/// <param name="sectors">The heights and the splits of sectors.</param>
/// <param name="gestures">The drags of the geometry tools.</param>
/// <param name="adjoiningRooms">The rooms that the portal digger makes.</param>
/// <param name="roomMoves">Moves rooms.</param>
/// <param name="rebuild">Builds the geometry of rooms again.</param>
/// <param name="texturing">Puts textures on faces.</param>
/// <param name="textureClicks">Turns, mirrors and picks the texture of a face.</param>
/// <param name="placement">Puts new objects on a sector.</param>
/// <param name="objects">Selects objects.</param>
/// <param name="geometryFiles">Places imported geometry from files.</param>
/// <param name="brushFill">The fill of the object brush.</param>
/// <param name="brushStroke">The stroke of the object brush.</param>
internal sealed class ViewportEdits(
    ICurrent<SectorServices> sectors,
    ICurrent<SectorGestures> gestures,
    ICurrent<AdjoiningRooms> adjoiningRooms,
    ICurrent<RoomMoves> roomMoves,
    ICurrent<RoomRebuild> rebuild,
    ICurrent<FaceTexturing> texturing,
    ICurrent<FaceTextureClicks> textureClicks,
    ICurrent<ObjectPlacement> placement,
    ICurrent<ObjectSelectionCommands> objects,
    ICurrent<ImportedGeometryFiles> geometryFiles,
    ICurrent<ObjectBrushFill> brushFill,
    ICurrent<ObjectBrushStroke> brushStroke)
{
    /// <summary>Gets what changes the heights and the splits of sectors.</summary>
    public SectorServices Sectors => sectors.Value;

    /// <summary>Gets the drags of the geometry tools.</summary>
    public SectorGestures Gestures => gestures.Value;

    /// <summary>Gets what makes the rooms of the portal digger.</summary>
    public AdjoiningRooms AdjoiningRooms => adjoiningRooms.Value;

    /// <summary>Gets what moves rooms.</summary>
    public RoomMoves RoomMoves => roomMoves.Value;

    /// <summary>Gets what builds the geometry of rooms again.</summary>
    public RoomRebuild Rebuild => rebuild.Value;

    /// <summary>Gets what puts textures on faces.</summary>
    public FaceTexturing Texturing => texturing.Value;

    /// <summary>Gets what turns, mirrors and picks the texture of a face.</summary>
    public FaceTextureClicks TextureClicks => textureClicks.Value;

    /// <summary>Gets what puts new objects on a sector.</summary>
    public ObjectPlacement Placement => placement.Value;

    /// <summary>Gets what selects objects.</summary>
    public ObjectSelectionCommands Objects => objects.Value;

    /// <summary>Gets what places imported geometry from files.</summary>
    public ImportedGeometryFiles GeometryFiles => geometryFiles.Value;

    /// <summary>Gets the fill of the object brush.</summary>
    public ObjectBrushFill BrushFill => brushFill.Value;

    /// <summary>Gets the stroke of the object brush.</summary>
    public ObjectBrushStroke BrushStroke => brushStroke.Value;
}
