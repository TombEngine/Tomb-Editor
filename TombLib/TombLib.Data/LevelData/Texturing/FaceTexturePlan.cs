#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>What a copy of textures from sector to sector (<see cref="FaceTextureCopy"/>) changes in a room, and what it leaves out.</summary>
public sealed class FaceTexturePlan
{
    private readonly List<(SectorFaceIdentity Face, TextureArea Texture)> _writes = [];

    /// <summary>Gets the faces that get another texture than they have, with that texture.</summary>
    public IReadOnlyList<(SectorFaceIdentity Face, TextureArea Texture)> Writes => _writes;

    /// <summary>Gets the number of copied faces that the room does not draw.</summary>
    public int NotDrawn { get; internal set; }

    /// <summary>Gets the number of copied faces whose texture the level does not have.</summary>
    public int WithoutTexture { get; internal set; }

    internal void Add(SectorFaceIdentity face, in TextureArea texture)
        => _writes.Add((face, texture));
}
