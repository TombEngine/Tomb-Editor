#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Makes the changes of sectors: first all shapes and added faces, then one build of each room that they reach, then the textures on the faces that the rooms show then.
/// </summary>
/// <param name="ids">Numbers the rooms.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="rebuild">Builds the rooms.</param>
/// <param name="addedFaces">Gives sectors their added faces.</param>
internal sealed class SectorChangeSteps(LevelIds ids, ILevelDocument document, EditorUndoManager history, RoomRebuild rebuild, AddedFaceSteps addedFaces)
{
    /// <summary>Makes the changes as one undo step.</summary>
    /// <param name="changes">The changes.</param>
    /// <param name="added">The changes of added faces.</param>
    /// <param name="missing">Gets the faces that have no place for their texture or their added faces.</param>
    /// <param name="unbuilt">The other rooms to build, which the edit added or changed in another way.</param>
    /// <returns>The rooms that were built, whose light is up to date.</returns>
    public IReadOnlyList<Room> Run(IReadOnlyList<SectorChangePlan> changes, IReadOnlyList<AddedFacesPlan> added, List<MissingFace> missing, IReadOnlySet<Room> unbuilt)
    {
        if (changes.Count == 0 && added.Count == 0)
            return Build([], unbuilt);

        IReadOnlyList<Room> built = [];

        history.RecordGeometry(changes.Select(static change => change.Room).Concat(added.Select(static change => change.Room)).Distinct(), () =>
        {
            // The faces of a room can depend on the shape of another one behind a portal.
            bool areFacesKnown = unbuilt.Count == 0 && changes.All(static change => change.Shape is null);
            IReadOnlyList<(AddedFacesPlan Plan, AddedFaceGroup? Before)> changed = addedFaces.Run(added, areFacesKnown, missing);

            built = Reshape(changes, unbuilt.Union(changed.Select(static change => change.Plan.Room)).ToHashSet());

            if (!areFacesKnown && addedFaces.TakeBackMissing(changed, missing) is { Count: > 0 } again)
                Build([], again);

            SetTextures(changes, missing);
        });

        return built;
    }

    private IReadOnlyList<Room> Reshape(IReadOnlyList<SectorChangePlan> changes, IReadOnlySet<Room> unbuilt)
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

        IReadOnlyList<Room> built = Build(areas, unbuilt);

        foreach (Room room in marked)
            document.AnnounceRoomSectorPropertiesChange(room);

        return built;
    }

    private IReadOnlyList<Room> Build(Dictionary<Room, RectangleInt2> areas, IReadOnlySet<Room> unbuilt)
        => areas.Count == 0 && unbuilt.Count == 0 ? [] : rebuild.RebuildAreas(areas, unbuilt);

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

    /// <summary>Finds the texture that a face gets.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The sector.</param>
    /// <param name="face">The face.</param>
    /// <param name="plan">The change.</param>
    /// <returns>The texture, or <see langword="null"/> when the face shows it already.</returns>
    public static TextureArea? FindNewTexture(Room room, VectorInt2 position, SectorFace face, FaceTexturePlan plan)
    {
        TextureArea texture = plan.Texture;

        if (!plan.IsFitted && texture.Texture is not null && !texture.TextureIsInvisible)
            FaceTextureFit.TryFit(room, position, face, texture, uvFixer: true, autocorrectCeiling: true, out texture);

        return room.GetSector(position).GetFaceTexture(face) == texture ? null : texture;
    }

    private static bool SetTexture(Room room, VectorInt2 position, SectorFace face, FaceTexturePlan plan)
    {
        Sector sector = room.GetSector(position);

        if (FindNewTexture(room, position, face, plan) is not { } texture || !sector.SetFaceTexture(face, texture))
            return false;

        room.Drawn.SetTexture(new FaceId(position.X, position.Y, face), sector.GetFaceTexture(face));
        return true;
    }
}
