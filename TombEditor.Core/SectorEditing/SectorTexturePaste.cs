#nullable enable

using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;

namespace TombEditor.SectorEditing;

/// <summary>
/// Works out what a paste of the textures of copied sectors changes in a room. It begins at the same sector as <see cref="SectorPaste"/>, but it also reaches the last row and the last column of the
/// room: the shape of these border walls cannot be pasted, while their faces have textures like all others.
/// </summary>
public static class SectorTexturePaste
{
    /// <summary>Works out what a paste changes and what it leaves out. Nothing changes yet (<see cref="FaceTextureCopy.Apply"/>).</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="corner">The sector that takes the first copied sector.</param>
    /// <param name="within">The sectors that the paste may change, or <see langword="null"/> for every sector of the room.</param>
    /// <param name="copied">The faces of each copied sector.</param>
    /// <returns>The plan. The faces of copied sectors that lie outside the room or outside <paramref name="within"/> do not count as left out.</returns>
    public static FaceTexturePlan Plan(Room room, VectorInt2 corner, SectorRegion? within, IReadOnlyList<DrawnFaceTexture>[,] copied)
    {
        var plan = new FaceTexturePlan();

        for (int x = 0; x < copied.GetLength(0); x++)
        {
            for (int z = 0; z < copied.GetLength(1); z++)
            {
                VectorInt2 target = corner + new VectorInt2(x, z);

                if (room.LocalArea.Contains(target) && (within is not { } region || region.Contains(target.X, target.Y)))
                    FaceTextureCopy.Plan(plan, copied[x, z], room, target.X, target.Y);
            }
        }

        return plan;
    }
}
