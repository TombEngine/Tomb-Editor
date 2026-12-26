using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TestSupport;

/// <summary>A level with one animated texture set, whose frames lie side by side in a picture made in code, and rooms that are painted with them.</summary>
internal static class AnimatedLevel
{
    /// <summary>The edge of a frame, in pixels.</summary>
    public const int FrameSize = 64;

    /// <summary>The number of frames.</summary>
    public const int FrameCount = 3;

    /// <summary>Makes the level. Its room has quads and triangles on the floor and the ceiling.</summary>
    /// <param name="version">The engine.</param>
    /// <param name="type">The kind of the animation.</param>
    /// <returns>The level, with six frames a second.</returns>
    public static Level Create(TRVersion.Game version, AnimatedTextureAnimationType type = AnimatedTextureAnimationType.Frames)
    {
        var level = Level.CreateSimpleLevel(version);
        var texture = new PictureTexture(level.Settings, "animated.png", CreatePicture());
        level.Settings.Textures.Add(texture);

        var set = new AnimatedTextureSet { Name = "Frames", AnimationType = type, Fps = 6.0f };

        for (int i = 0; i < FrameCount; i++)
        {
            TextureArea frame = GetFrame(level, i);
            set.Frames.Add(new AnimatedTextureFrame { Texture = texture, TexCoord0 = frame.TexCoord0, TexCoord1 = frame.TexCoord1, TexCoord2 = frame.TexCoord2, TexCoord3 = frame.TexCoord3 });
        }

        level.Settings.AnimatedTextureSets.Clear();
        level.Settings.AnimatedTextureSets.Add(set);
        SplitSectors(level.Rooms[0]);

        return level;
    }

    /// <summary>Splits a few sectors of a room, so that its floor and its ceiling have triangles beside the quads.</summary>
    /// <param name="room">The room.</param>
    public static void SplitSectors(Room room)
    {
        room.Sectors[2, 2].Floor.XnZp = 256;
        room.Sectors[4, 3].Floor.XpZn = 512;
        room.Sectors[3, 3].Ceiling.XpZn = 4096;
        room.BuildGeometry();
    }

    /// <summary>Gets the texture area of a frame.</summary>
    /// <param name="level">The level.</param>
    /// <param name="number">The number of the frame. The one behind the last frame shows a picture that is not animated.</param>
    public static TextureArea GetFrame(Level level, int number)
    {
        float left = number * FrameSize;

        return new TextureArea
        {
            Texture = level.Settings.Textures[0],
            TexCoord0 = new(left, 0.0f),
            TexCoord1 = new(left + FrameSize, 0.0f),
            TexCoord2 = new(left + FrameSize, FrameSize),
            TexCoord3 = new(left, FrameSize)
        };
    }

    /// <summary>Paints all faces of a room, each one turned and mirrored in another way than the one before.</summary>
    /// <param name="room">The room.</param>
    /// <param name="texture">The texture.</param>
    public static void Paint(Room room, TextureArea texture)
    {
        int number = 0;

        foreach (SectorFaceIdentity face in GetFaces(room))
        {
            TextureArea lying = texture;
            bool isTriangle = room.GetFaceShape(face.Position.X, face.Position.Y, face.Face) == FaceShape.Triangle;

            if (isTriangle)
                lying.TexCoord3 = lying.TexCoord2;

            if (number / 4 % 2 == 1)
                lying.Mirror(isTriangle);

            lying.Rotate(number++ % 4, isTriangle);
            room.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, lying);
        }

        room.BuildGeometry();
    }

    private static IReadOnlyList<SectorFaceIdentity> GetFaces(Room room)
        => [.. room.RoomGeometry.VertexRangeLookup.Keys.OrderBy(static face => face.Position.X).ThenBy(static face => face.Position.Y).ThenBy(static face => face.Face)];

    // Each frame has colors of its own, and no line of it looks like another one. The fourth frame has none of the set.
    private static ImageC CreatePicture()
    {
        ImageC picture = ImageC.CreateNew(FrameSize * (FrameCount + 1), FrameSize * 2);

        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++)
            {
                int inside = x % FrameSize;
                byte slope = (byte)(40 + inside * 2);
                byte wave = (byte)(128 + 90 * Math.Sin(2.0 * Math.PI * (y % FrameSize) / FrameSize));

                (byte red, byte green, byte blue) = (x / FrameSize) switch
                {
                    0 => (wave, slope, (byte)20),
                    1 => ((byte)20, wave, slope),
                    2 => (slope, (byte)20, wave),
                    _ => (slope, slope, slope)
                };

                picture.SetPixel(x, y, red, green, blue, 255);
            }
        }

        return picture;
    }

    // Reading a picture file needs Windows, so the test hands over the picture.
    private sealed class PictureTexture : LevelTexture
    {
        public PictureTexture(LevelSettings settings, string path, ImageC image)
            : base(settings, path)
        {
            image.FileName = path;
            Image = image;
        }
    }
}
