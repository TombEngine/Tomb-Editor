#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Tells which rooms have faces that extensions added (<see cref="AddedFaceGroup"/>), and what a game shows differently of them: those that reach far out of their room, and parts of a texture that scrolls or plays a video.
/// </summary>
/// <remarks>The faces can be there on purpose, so nothing of it is an error. The first finding tells a builder who does not have the extension where the faces come from.</remarks>
public sealed class AddedFacesCheck : ILevelCheck
{
    private static readonly FindingFormat s_oneFace = new("AddedFaces.OneFace", "This room has 1 face that was added by {0}.") { Kind = "AddedFaces.Faces" };
    private static readonly FindingFormat s_faces = new("AddedFaces.Faces", "This room has {0} faces that were added by {1}.");
    private static readonly FindingFormat s_oneRests = new("AddedFaces.OneRests", "1 of them is not drawn, because the sector does not have the face any more that it belongs to.");
    private static readonly FindingFormat s_rest = new("AddedFaces.Rest", "{0} of them are not drawn, because the sectors do not have the faces any more that they belong to.");
    private static readonly FindingFormat s_noCollision = new("AddedFaces.NoCollision", "Nothing collides with added faces.");
    private static readonly FindingFormat s_remove = new("AddedFaces.Remove", "\"Remove added faces\" in the Rooms menu removes them if they are not wanted.");
    private static readonly FindingFormat s_farInSector = new("AddedFaces.FarInSector", "Added faces of sector ({0}, {1}) reach more than half a sector out of the box of the room. The game can leave them out while the room itself is not in view.");
    private static readonly FindingFormat s_farInSectors = new("AddedFaces.FarInSectors", "Added faces of {0} sectors reach more than half a sector out of the box of the room. The game can leave them out while the room itself is not in view.") { Kind = "AddedFaces.FarInSector" };
    private static readonly FindingFormat s_keepNear = new("AddedFaces.KeepNear", "Keep added faces within half a sector around the room, or add them to a room that is nearer.");
    private static readonly FindingFormat s_partsInSector = new("AddedFaces.PartsInSector", "Added faces of sector ({0}, {1}) show parts of a texture that scrolls or plays a video. The game moves only a whole picture, so the parts stand still.");
    private static readonly FindingFormat s_partsInSectors = new("AddedFaces.PartsInSectors", "Added faces of {0} sectors show parts of a texture that scrolls or plays a video. The game moves only a whole picture, so the parts stand still.") { Kind = "AddedFaces.PartsInSector" };
    private static readonly FindingFormat s_otherTexture = new("AddedFaces.OtherTexture", "Give the sector another texture, or remove the added faces there. The frames of a normal animation play on parts too.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "addedFaces";

    // Half a sector.
    private const float MaxReach = Level.HalfSectorSizeUnit;

    // The coordinates of a face can lie a little inside of the picture.
    private const float TextureTolerance = 1.0f;

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("AddedFaces.Name", "Added faces");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("AddedFaces.Description",
        "Looks for faces without collision that extensions added to rooms, and names the extensions. Those that reach far out of their room can vanish in the game, and parts of a texture that scrolls or plays a video stand still.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        TextureRules rules = level.Settings.Engine.Textures;
        AnimatedTextureSet[] moving = [.. level.Settings.AnimatedTextureSets.Where(set => MovesPictures(set, rules))];

        return level.ExistingRooms.Where(static room => room.Added is not null && !room.Properties.Hidden).SelectMany(room => Check(room, moving));
    }

    private static IEnumerable<LevelFinding> Check(Room room, AnimatedTextureSet[] moving)
    {
        if (CountFaces(room) is { } counted)
            yield return counted;

        if (FindFarCorners(room) is { } far)
            yield return far;

        if (FindParts(room, moving) is { } parts)
            yield return parts;
    }

    private static LevelFinding? CountFaces(Room room)
    {
        var faces = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int resting = 0;

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                foreach (AddedFaceGroup group in room.Sectors[x, z].Looks.AddedFaces)
                {
                    string name = group.ExtensionName.Length > 0 ? group.ExtensionName : group.ExtensionId;
                    faces[name] = faces.GetValueOrDefault(name) + group.Faces.Length;

                    if (!AddedRoomFaces.IsShown(room, x, z, group))
                        resting += group.Faces.Length;
                }
            }
        }

        int all = faces.Values.Sum();

        if (all == 0)
            return null;

        FindingText names = FindingText.List(faces.Select(entry => faces.Count == 1 ? $"'{entry.Key}'" : $"'{entry.Key}' ({entry.Value})"));
        List<FindingText> sentences = [all == 1 ? s_oneFace.With(names) : s_faces.With(all, names)];

        if (resting > 0)
            sentences.Add(resting == 1 ? s_oneRests : s_rest.With(resting));

        sentences.Add(s_noCollision);

        return new LevelFinding(CheckId, LevelFindingSeverity.Information, room, null, FindingText.List(sentences, separator: " "), s_remove) { Id = s_faces.Kind };
    }

    private static LevelFinding? FindFarCorners(Room room)
    {
        IReadOnlyList<Vector3> plain = room.Plain.Positions;

        if (room.Added is not { Bounds: { } bounds } added || plain.Count == 0)
            return null;

        Vector3 minimum = plain.Aggregate(Vector3.Min) - new Vector3(MaxReach);
        Vector3 maximum = plain.Aggregate(Vector3.Max) + new Vector3(MaxReach);

        if (IsInside(bounds.Minimum) && IsInside(bounds.Maximum))
            return null;

        return CreateWarning(room, added.Faces.Where(IsFar), s_farInSector, s_farInSectors, s_keepNear);

        bool IsFar(AddedRoomFace face)
            => Enumerable.Range(face.FirstCorner, face.CornerCount).Any(corner => !IsInside(added.Corners[corner].Position));

        bool IsInside(Vector3 position)
            => position == Vector3.Clamp(position, minimum, maximum);
    }

    private static LevelFinding? FindParts(Room room, AnimatedTextureSet[] moving)
    {
        if (moving.Length == 0 || room.Added is not { } added)
            return null;

        return CreateWarning(room, added.Faces.Where(IsPart), s_partsInSector, s_partsInSectors, s_otherTexture);

        bool IsPart(AddedRoomFace face)
        {
            TextureArea texture = added.TextureOf(face, out Rectangle2 whole);

            if (texture.Texture is null || texture.TextureIsInvisible)
                return false;

            return !IsSame(texture.GetRect(face.CornerCount == 3), whole) && moving.Any(set => set.Frames.Any(frame => frame.Texture == texture.Texture && IsSame(frame.Area, whole)));
        }
    }

    // A classic engine that knows one kind of scrolling plays all of them.
    private static bool MovesPictures(AnimatedTextureSet set, TextureRules rules)
        => (set.IsUvRotate && rules.Plays(AnimatedTextureAnimationType.UVRotate)) || (set.AnimationType == AnimatedTextureAnimationType.Video && rules.Plays(AnimatedTextureAnimationType.Video));

    private static bool IsSame(Rectangle2 first, Rectangle2 second)
        => IsNear(first.Start, second.Start) && IsNear(first.End, second.End);

    private static bool IsNear(Vector2 first, Vector2 second)
        => MathF.Abs(first.X - second.X) <= TextureTolerance && MathF.Abs(first.Y - second.Y) <= TextureTolerance;

    // One warning for the room, with a place for each sector.
    private static LevelFinding? CreateWarning(Room room, IEnumerable<AddedRoomFace> faces, FindingFormat inSector, FindingFormat inSectors, FindingFormat suggestion)
    {
        (VectorInt2 Sector, SectorFace Face)[] found = [.. faces.Select(static face => (face.Sector, face.Group.Target.Face)).Distinct()];

        if (found.Length == 0)
            return null;

        IReadOnlyList<LevelFindingPlace> places = LevelFindingPlace.OfSectors(found.Select(static face => (face.Sector, PlaceTexts.Face(face.Face))));
        VectorInt2 first = places is [{ Sector: { } sector }, ..] ? sector : found[0].Sector;

        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, first, places.Count == 0 ? inSector.With(first.X, first.Y) : inSectors.With(places.Count), suggestion)
        {
            Places = places
        };
    }
}
