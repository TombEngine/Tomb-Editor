#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.LevelData;

/// <summary>Copies the level settings that a room depends on to the settings of another level.</summary>
public static class DependentLevelSettings
{
    /// <summary>
    /// Copies the textures of a room, the animated texture sets that use them and the settings of its objects. The faces of the room show the textures of the destination afterwards when
    /// <see cref="CopyDependentLevelSettingsArgs.UnifyData"/> is set. A destination with no textures gets all textures and animated sets of the source.
    /// </summary>
    /// <param name="room">The room that goes to the other level.</param>
    /// <param name="args">The settings to copy from and to.</param>
    public static void Copy(Room room, CopyDependentLevelSettingsArgs args)
    {
        foreach (ObjectInstance instance in room.AnyObjects)
            instance.CopyDependentLevelSettings(args);

        if (args.DestinationLevelSettings.Textures.Count == 0)
        {
            args.DestinationLevelSettings.Textures.AddRange(args.SourceLevelSettings.Textures);
            args.DestinationLevelSettings.AnimatedTextureSets.AddRange(args.SourceLevelSettings.AnimatedTextureSets);
        }
        else if (args.UnifyData)
        {
            // The textures that came new to the destination, until the animated sets that show them are copied.
            var newTextures = new Queue<LevelTexture>();
            var copiedSets = new HashSet<AnimatedTextureSet>(ReferenceEqualityComparer.Instance);
            var textureRemap = new Cache<LevelTexture, LevelTexture>(32,
                sourceTexture =>
                {
                    foreach (LevelTexture destinationTexture in args.DestinationLevelSettings.Textures)
                        if (destinationTexture == sourceTexture || destinationTexture.Equals(sourceTexture))
                            return destinationTexture;

                    // Copy the texture
                    args.DestinationLevelSettings.Textures.Add(sourceTexture);
                    newTextures.Enqueue(sourceTexture);
                    return sourceTexture;
                });

            for (int z = 0; z < room.NumZSectors; ++z)
                for (int x = 0; x < room.NumXSectors; ++x)
                {
                    Sector sector = room.Sectors[x, z];
                    foreach (SectorFace face in sector.GetFaceTextures().Keys)
                    {
                        TextureArea textureArea = sector.GetFaceTexture(face);
                        var sourceTexture = textureArea.Texture as LevelTexture;
                        if (sourceTexture != null)
                        {
                            textureArea.Texture = textureRemap[sourceTexture]; // Remap source texture to destination texture.

                            // Copy animated texture sets. A set can bring further textures, which other sets show.
                            while (newTextures.TryDequeue(out LevelTexture? newTexture))
                            {
                                var setsToCopy = args.SourceLevelSettings.AnimatedTextureSets.Where(set => set.Frames.Any(frame => frame.Texture == newTexture));
                                foreach (AnimatedTextureSet setToCopy in setsToCopy)
                                {
                                    if (!copiedSets.Add(setToCopy))
                                        continue;

                                    AnimatedTextureSet newSet = setToCopy.Clone();
                                    foreach (AnimatedTextureFrame frame in newSet.Frames)
                                        frame.Texture = textureRemap[(LevelTexture)frame.Texture!]; // Remap source textures to destination textures.
                                    args.DestinationLevelSettings.AnimatedTextureSets.Add(newSet);
                                }
                            }

                            sector.SetFaceTexture(face, textureArea);
                        }
                    }
                }
        }
    }
}
