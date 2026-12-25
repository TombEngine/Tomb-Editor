using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Utils;

namespace TombEditor.Texturing;

/// <summary>The search for the sectors of a level that have a face with a texture of some kind.</summary>
public static class TextureSearch
{
    private static readonly SectorFace[] s_faces = Enum.GetValues<SectorFace>();

    /// <summary>Finds the sectors with a face that a search matches. Only the faces that the geometry of a room has count.</summary>
    /// <param name="rooms">The rooms to search. Their geometry must be built.</param>
    /// <param name="settings">The settings of the level of the rooms, for its default texture and the largest face of its engine.</param>
    /// <param name="type">What to look for.</param>
    /// <param name="texture">The texture that the searches for a match compare with, in its canonical turn (<see cref="TextureArea.GetCanonicalTexture"/>).</param>
    /// <param name="maxFaces">How many matching faces are enough; the search stops soon after. A broken face counts once for each thing that is wrong with it.</param>
    /// <param name="isCut">Whether the search stopped before it saw every face.</param>
    /// <returns>The sectors, each once, in no order: the rooms are searched in parallel.</returns>
    public static IReadOnlyList<(Room Room, VectorInt2 Sector)> Find(
        IEnumerable<Room> rooms, LevelSettings settings, TextureSearchType type, TextureArea texture, uint maxFaces, out bool isCut)
    {
        var found = new ConcurrentBag<(Room Room, VectorInt2 Sector)>();

        ParallelLoopResult run = Parallel.ForEach(rooms, (room, state) =>
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    Sector sector = room.Sectors[x, z];

                    foreach (SectorFace face in s_faces)
                    {
                        if (!CanHave(sector, face) || !room.IsFaceDefined(x, z, face))
                            continue;

                        for (int i = CountMatches(type, sector.GetFaceTexture(face), texture, settings); i > 0; i--)
                            found.Add((room, new VectorInt2(x, z)));

                        if (found.Count > maxFaces)
                        {
                            state.Break();
                            return;
                        }
                    }
                }
            }
        });

        isCut = !run.IsCompleted;

        return [.. found.Distinct()];
    }

    // Rules out what a sector cannot have without a look into the geometry.
    private static bool CanHave(Sector sector, SectorFace face)
    {
        if (face.IsNonWall() && sector.IsAnyWall)
            return false;

        return face switch
        {
            SectorFace.Floor_Triangle2 => !sector.Floor.IsQuad,
            SectorFace.Ceiling_Triangle2 => !sector.Ceiling.IsQuad,
            _ => true
        };
    }

    private static int CountMatches(TextureSearchType type, TextureArea onFace, TextureArea texture, LevelSettings settings)
    {
        if (type == TextureSearchType.Broken)
            return CountFaults(onFace, settings.Engine.Textures.MaxFaceSpan);

        bool matches = type switch
        {
            TextureSearchType.Empty => onFace == TextureArea.None || onFace == settings.DefaultTexture,
            TextureSearchType.Invisible => onFace == TextureArea.Invisible,
            TextureSearchType.ExactMatch => onFace.GetCanonicalTexture(onFace.TextureIsTriangle) == texture,
            TextureSearchType.PartialMatch => onFace.Texture == texture.Texture && onFace.GetRect().Intersects(texture.GetRect()),
            TextureSearchType.TextureSet => onFace.Texture == texture.Texture,
            _ => false
        };

        return matches ? 1 : 0;
    }

    private static int CountFaults(TextureArea texture, float maxSpan)
    {
        if (texture.TextureIsInvisible)
            return 0;

        int faults = 0;

        if (texture.AreTriangleCoordsOutOfBounds(maxSpan) || texture.AreQuadCoordsOutOfBounds(maxSpan))
            faults++;

        if (texture.TextureIsUnavailable)
            faults++;

        if (!texture.TextureIsTriangle && texture.QuadArea == texture.TriangleArea)
            faults++;

        if (texture.TextureIsDegenerate)
            faults++;

        return faults;
    }
}
