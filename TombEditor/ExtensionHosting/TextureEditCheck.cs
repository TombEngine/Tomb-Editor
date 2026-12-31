#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the changes of animated textures and of the settings of texture files, and makes them in the settings that the level gets.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class TextureEditCheck(LevelSession session, LevelEditRefusals refusals)
{
    /// <summary>Checks new animated textures and writes them.</summary>
    /// <param name="textures">All of them.</param>
    /// <param name="next">The settings that the level gets.</param>
    /// <exception cref="LevelEditRefusedException">One of them is not possible.</exception>
    public void Apply(IReadOnlyList<AnimatedTexture> textures, LevelSettings next)
    {
        List<(AnimatedTexture Texture, AnimatedTextureSet Set)> left = [.. next.AnimatedTextureSets.Select(set => (AnimatedTextureValues.Read(set, next), set))];

        // One that the level has already keeps what extensions do not see of it.
        next.AnimatedTextureSets =
        [
            .. textures.Select(texture =>
            {
                int index = left.FindIndex(entry => AnimatedTextureValues.AreSame(entry.Texture, texture));

                if (index < 0)
                    return Create(texture, next);

                AnimatedTextureSet set = left[index].Set;

                left.RemoveAt(index);

                return set;
            })
        ];
    }

    /// <summary>Checks the new settings of a texture file and writes them.</summary>
    /// <param name="change">The change.</param>
    /// <param name="file">What was read for the change, or <see langword="null"/> when that is nothing.</param>
    /// <param name="next">The settings that the level gets.</param>
    /// <param name="targets">Knows what the changes of the edit are for.</param>
    /// <exception cref="LevelEditRefusedException">The texture cannot have one of them.</exception>
    public void Apply(ChangeTexture change, LoadedFile? file, LevelSettings next, EditTargets targets)
    {
        LevelTexture texture = next.Textures.Find(other => LevelTextures.IsFile(next, other.Path, change.FileName)) ?? throw refusals.Create("FileMissing", change.FileName);

        if (!targets.Take(texture.UniqueID))
            throw refusals.Create("FileTwice", change.FileName);

        bool splitsWidePages = change.Settings.SplitsWidePages ?? texture.Convert512PixelsToDoubleRows;
        bool isMagentaTransparent = change.Settings.IsMagentaTransparent ?? texture.ReplaceMagentaWithTransparency;

        if ((splitsWidePages, isMagentaTransparent) != (texture.Convert512PixelsToDoubleRows, texture.ReplaceMagentaWithTransparency))
        {
            // The same edit can give the level another game folder.
            if (file?.Resource is not LevelTexture loaded || !LevelTextures.IsFile(next, texture.Path, file.FullPath)
                || (loaded.Convert512PixelsToDoubleRows, loaded.ReplaceMagentaWithTransparency) != (splitsWidePages, isMagentaTransparent))
            {
                throw refusals.Create("FileMoved", change.FileName);
            }

            if (loaded.LoadException is { } problem)
                throw refusals.Create("FileUnreadable", change.FileName, problem.Message);

            texture.AssignFile(loaded);
        }

        // The squares belong to the level too, as long as they are not copied.
        texture.DetachTileMaps();

        if (change.Settings.BumpFile is { } bumpFile)
            texture.BumpPath = CheckBumpFile(bumpFile, file?.BumpMap, texture, next);

        foreach (TextureTile tile in change.Settings.Tiles ?? [])
            Write(tile, change.FileName, texture, next.Engine.Textures, targets);
    }

    private AnimatedTextureSet Create(AnimatedTexture texture, LevelSettings next)
    {
        if (AnimatedTextureKinds.FindType(texture.Kind) is not { } type || !next.Engine.Textures.Plays(type))
            throw refusals.Create("AnimatedKind", texture.Kind);

        var set = new AnimatedTextureSet { AnimationType = type, Name = string.IsNullOrEmpty(texture.Name) ? null : texture.Name };

        try
        {
            AnimatedTextureLimits.RequireFrameCount(texture.Frames.Count);
            AnimatedTextureLimits.SetSpeeds(set, texture.FramesPerSecond, texture.Rotation, texture.Direction, texture.CyclesPerSecond);

            foreach (AnimatedFrame frame in texture.Frames)
                AnimatedTextureLimits.RequireRepeat(frame.Repeat);
        }
        catch (ArgumentException problem)
        {
            throw refusals.Create("AnimatedValue", problem.Message);
        }

        set.Frames = [.. texture.Frames.Select(frame => Create(frame, next))];

        return set;
    }

    private AnimatedTextureFrame Create(AnimatedFrame frame, LevelSettings next)
    {
        string? file = frame.Texture.File;

        if (file is null || next.Textures.Find(other => other.IsAvailable && LevelTextures.IsFile(next, other.Path, file)) is not { } texture)
            throw refusals.Create("TextureMissing", file ?? string.Empty);

        // The level keeps its own textures and takes over the values of these copies.
        AnimatedTextureFrame made = AnimatedTextureValues.Create(frame, session.Level.Settings.Textures.Find(own => own.UniqueID == texture.UniqueID) ?? texture);
        Vector2[] corners = [made.TexCoord0, made.TexCoord1, made.TexCoord2, made.TexCoord3];

        if (!corners.All(corner => corner.X >= 0 && corner.X <= texture.Image.Width && corner.Y >= 0 && corner.Y <= texture.Image.Height))
            throw refusals.Create("TextureOutside", texture.Image.Width, texture.Image.Height);

        return made.Area.Size.X > 0 && made.Area.Size.Y > 0 ? made : throw refusals.Create("TextureEmpty");
    }

    private string CheckBumpFile(string path, LoadedPicture? picture, LevelTexture texture, LevelSettings next)
    {
        if (path.Length == 0 || LevelTextures.IsFile(next, texture.BumpPath, path))
            return path.Length == 0 ? string.Empty : texture.BumpPath;

        if (!next.Engine.Textures.HasBumpMaps)
            throw refusals.Create("NoSetup", nameof(TextureSettings.BumpFile));

        if (LevelFileLoads.GetStoredPath(next, path) is not { } stored)
            throw refusals.Create("FilePath", path);

        if (picture is null || !LevelTextures.IsFile(next, stored, picture.FullPath))
            throw refusals.Create("FileMoved", path);

        if (picture.Problem is { } problem)
            throw refusals.Create("FileUnreadable", path, problem);

        return picture.Size == texture.Image.Size ? stored : throw refusals.Create("BumpFileSize", texture.Image.Width, texture.Image.Height);
    }

    private void Write(TextureTile tile, string fileName, LevelTexture texture, TextureRules rules, EditTargets targets)
    {
        if (tile.X < 0 || tile.Y < 0 || tile.X >= Math.Min(texture.FootStepSoundWidth, texture.BumpMappingWidth) || tile.Y >= Math.Min(texture.FootStepSoundHeight, texture.BumpMappingHeight))
            throw refusals.Create("TileOutside", tile.X, tile.Y, fileName);

        if (!targets.Take((texture.UniqueID, tile.X, tile.Y)))
            throw refusals.Create("TileTwice", tile.X, tile.Y, fileName);

        if (tile.Footsteps is { } name && name != texture.GetFootStepSound(tile.X, tile.Y).ToString())
        {
            if (!rules.HasFootStepSounds || TextureSettingValues.FindFootsteps(name, rules) is not { } sound)
                throw refusals.Create("NoFootsteps", name);

            texture.SetFootStepSound(tile.X, tile.Y, sound);
        }

        if (tile.Bump is { } bump && bump != (int)texture.GetBumpMapLevel(tile.X, tile.Y))
        {
            var level = (BumpMappingLevel)bump;

            if (!rules.HasBumpMaps)
                throw refusals.Create("NoSetup", nameof(TextureTile.Bump));

            if (!Enum.IsDefined(level))
                throw refusals.Create("SettingRange", nameof(TextureTile.Bump), 0, (int)BumpMappingLevel.Level3);

            if (!string.IsNullOrEmpty(texture.BumpPath))
                throw refusals.Create("BumpFileThere", fileName);

            texture.SetBumpMappingLevel(tile.X, tile.Y, level);
        }
    }
}
