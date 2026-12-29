#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Engines;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Tells which rooms have faces that extensions added (<see cref="AddedFaceGroup"/>), and what a game shows differently of them: those that reach far out of their room, and parts of a texture that scrolls or plays a video.
/// </summary>
/// <remarks>The faces can be there on purpose, so nothing of it is an error. The first finding tells a builder who does not have the extension where the faces come from.</remarks>
public sealed class AddedFacesCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "addedFaces";

    // Half a sector.
    private const float MaxReach = Level.HalfSectorSizeUnit;

    // The coordinates of a face can lie a little inside of the picture.
    private const float TextureTolerance = 1.0f;

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name => "Added faces";

    /// <inheritdoc />
    public FindingText Description
        => "Added faces: rooms with faces without collision that an extension added to the sectors, as one information for each room. Those that reach more than half a sector out of the box of their room are warnings, "
            + "because the game can leave them out while the room itself is not in view. So are parts of a texture that scrolls or plays a video, because the game moves only a whole picture.";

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

        string names = string.Join(", ", faces.Select(entry => faces.Count == 1 ? $"'{entry.Key}'" : $"'{entry.Key}' ({entry.Value})"));
        string message = all == 1 ? $"This room has 1 face that was added by {names}." : $"This room has {all} faces that were added by {names}.";

        if (resting > 0)
            message += $" {resting} of them {(resting == 1 ? "is" : "are")} not drawn, because the sector does not have the face any more that they belong to.";

        return new LevelFinding(CheckId, LevelFindingSeverity.Information, room, null, message + " Nothing collides with them.", "\"Remove added faces\" in the Rooms menu removes them if they are not wanted.");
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

        VectorInt2[] sectors = [.. added.Faces.Where(IsFar).Select(static face => face.Sector).Distinct()];

        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, sectors[0],
            $"Faces that an extension added to {Describe(sectors)} reach more than half a sector out of the box of the room. The game can leave them out while the room itself is not in view.",
            "Keep added faces within half a sector around the room, or add them to a room that is nearer.");

        bool IsFar(AddedRoomFace face)
            => Enumerable.Range(face.FirstCorner, face.CornerCount).Any(corner => !IsInside(added.Corners[corner].Position));

        bool IsInside(Vector3 position)
            => position == Vector3.Clamp(position, minimum, maximum);
    }

    private static LevelFinding? FindParts(Room room, AnimatedTextureSet[] moving)
    {
        if (moving.Length == 0 || room.Added is not { } added)
            return null;

        VectorInt2[] sectors = [.. added.Faces.Where(IsPart).Select(static face => face.Sector).Distinct()];

        if (sectors.Length == 0)
            return null;

        return new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, sectors[0],
            $"Faces that an extension added to {Describe(sectors)} show parts of a texture that scrolls or plays a video. The game moves only a whole picture, so the parts stand still.",
            "Give the sector another texture, or remove the added faces there. The frames of a normal animation play on parts too.");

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

    private static string Describe(VectorInt2[] sectors)
        => sectors.Length == 1 ? $"sector ({sectors[0].X}, {sectors[0].Y})" : $"{sectors.Length} sectors, such as ({sectors[0].X}, {sectors[0].Y}),";
}
