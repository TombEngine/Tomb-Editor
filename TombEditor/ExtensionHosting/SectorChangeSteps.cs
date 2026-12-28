#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Makes the changes of sectors: first all shapes, then one build of each room that they reach, then the textures on the faces that the rooms show then.
/// </summary>
/// <param name="ids">Numbers the rooms.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="rebuild">Builds the rooms.</param>
internal sealed class SectorChangeSteps(LevelIds ids, ILevelDocument document, EditorUndoManager history, RoomRebuild rebuild)
{
    /// <summary>Makes the changes as one undo step.</summary>
    /// <param name="changes">The changes.</param>
    /// <param name="missing">Gets the faces that have no place for their texture.</param>
    /// <returns>The rooms that were built, whose light is up to date.</returns>
    public IReadOnlyList<Room> Run(IReadOnlyList<SectorChangePlan> changes, List<MissingFace> missing)
    {
        if (changes.Count == 0)
            return [];

        IReadOnlyList<Room> built = [];

        history.RecordGeometry(changes.Select(static change => change.Room).Distinct(), () =>
        {
            built = Reshape(changes);
            SetTextures(changes, missing);
        });

        return built;
    }

    private IReadOnlyList<Room> Reshape(IReadOnlyList<SectorChangePlan> changes)
    {
        var areas = new Dictionary<Room, RectangleInt2>();
        HashSet<Room> marked = [];

        foreach (SectorChangePlan change in changes)
        {
            if (change.Shape is not { } shape)
                continue;

            Sector sector = change.Room.GetSector(change.Position);

            if (HasOtherFaces(shape, sector))
            {
                var area = new RectangleInt2(change.Position, change.Position);

                areas[change.Room] = areas.TryGetValue(change.Room, out RectangleInt2 others) ? others.Union(area) : area;
            }

            if (shape.Type != sector.Type || shape.Flags != sector.Flags || shape.ForceFloorSolid != sector.ForceFloorSolid)
                marked.Add(change.Room);

            sector.CopyShapeFrom(shape);
        }

        IReadOnlyList<Room> built = areas.Count == 0 ? [] : rebuild.RebuildAreas(areas);

        foreach (Room room in marked)
            document.AnnounceRoomSectorPropertiesChange(room);

        return built;
    }

    // The flags alone change no face.
    private static bool HasOtherFaces(Sector shape, Sector sector)
    {
        SectorFlags flags = shape.Flags;

        shape.Flags = sector.Flags;

        bool isOther = !shape.HasSameShape(sector);

        shape.Flags = flags;
        return isOther;
    }

    private void SetTextures(IReadOnlyList<SectorChangePlan> changes, List<MissingFace> missing)
    {
        HashSet<Room> textured = [];

        foreach (SectorChangePlan change in changes)
        {
            foreach (FaceTexturePlan plan in change.Textures)
            {
                IReadOnlyList<SectorFace> faces = SectorFaces.Find(change.Room.Drawn, change.Position.X, change.Position.Y, plan.Face, plan.IsFitted);

                if (faces.Count == 0)
                    missing.Add(new MissingFace(ids.GetId(change.Room), change.Position.X, change.Position.Y, plan.Face));

                foreach (SectorFace face in faces)
                {
                    if (SetTexture(change.Room, change.Position, face, plan))
                        textured.Add(change.Room);
                }
            }
        }

        foreach (Room room in textured)
            document.AnnounceRoomTextureChange(room);
    }

    private static bool SetTexture(Room room, VectorInt2 position, SectorFace face, FaceTexturePlan plan)
    {
        Sector sector = room.GetSector(position);
        TextureArea texture = plan.Texture;

        if (!plan.IsFitted && texture.Texture is not null && !texture.TextureIsInvisible)
            FaceTextureFit.TryFit(room, position, face, texture, uvFixer: true, autocorrectCeiling: true, out texture);

        if (sector.GetFaceTexture(face) == texture || !sector.SetFaceTexture(face, texture))
            return false;

        room.Drawn.SetTexture(new FaceId(position.X, position.Y, face), sector.GetFaceTexture(face));
        return true;
    }
}
