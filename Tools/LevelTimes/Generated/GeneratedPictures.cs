using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace LevelTimes.Generated;

/// <summary>Makes the textures of a generated level with their animated sets, and paints the faces of the rooms with them.</summary>
internal static class GeneratedPictures
{
    private const int Tile = 64;
    private const int PictureHeight = 8192;

    // The number of tiles that the faces of one room are painted with, and the number of rooms that share them.
    private const int TilesPerRoom = 14;
    private const int RoomsPerStyle = 6;

    /// <summary>Writes the level textures and adds them to the level, with bump levels, animated sets and, for TombEngine, the maps of some materials.</summary>
    public static void AddTextures(Level level, string folder, LevelSize size)
    {
        LevelSettings settings = level.Settings;
        var random = new Random(97);
        string pictures = Path.Combine(folder, "Textures");
        Directory.CreateDirectory(pictures);

        for (int i = 0; i < size.Textures; i++)
        {
            // Every third texture is a wide one.
            int width = i % 3 == 2 ? 512 : 256;
            string path = Path.Combine(pictures, $"texture{i:D2}.png");

            TexturePictures.ColoredTiles(width, PictureHeight, Tile, seed: 100 + i).SaveToFile(path);

            if (level.IsTombEngine && i % 3 == 0)
            {
                foreach (string map in (string[])["_N", "_S", "_R"])
                    TexturePictures.ColoredTiles(width, PictureHeight, Tile, seed: 200 + i).SaveToFile(Path.Combine(pictures, $"texture{i:D2}{map}.png"));
            }

            var texture = new LevelTexture(settings, settings.MakeRelative(path, VariableType.LevelDirectory));
            settings.Textures.Add(texture);

            if (i % 4 == 1)
            {
                for (int tile = 0; tile < TileCount(texture); tile += 3)
                    texture.SetBumpMappingLevel(tile % Columns(texture), tile / Columns(texture), (BumpMappingLevel)(1 + tile % 2));
            }
        }

        for (int i = 0; i < size.AnimatedSets; i++)
        {
            LevelTexture texture = settings.Textures[random.Next(settings.Textures.Count)];
            bool isRotated = i % 6 == 1;
            int first = random.Next(TileCount(texture) - 8);

            settings.AnimatedTextureSets.Add(new AnimatedTextureSet
            {
                Name = $"Set {i}",
                AnimationType = isRotated ? AnimatedTextureAnimationType.UVRotate : AnimatedTextureAnimationType.Frames,
                Fps = 15.0f,
                Frames = [.. Enumerable.Range(first, isRotated ? 1 : 8).Select(tile => Frame(texture, tile))]
            });
        }
    }

    /// <summary>Paints every face of the rooms: rooms of one style share their tiles, some turned, some cut in half, some animated, and a few see-through.</summary>
    public static void Paint(Level level)
    {
        var random = new Random(53);
        List<Room> rooms = level.ExistingRooms;

        foreach (Room room in rooms)
        {
            var style = new Random(random.Next(1 + rooms.Count / RoomsPerStyle));
            LevelTexture texture = level.Settings.Textures[style.Next(level.Settings.Textures.Count)];
            LevelTexture other = level.Settings.Textures[style.Next(level.Settings.Textures.Count)];
            int first = style.Next(TileCount(texture) - TilesPerRoom);

            foreach (RoomFace drawn in room.Drawn.SortedFaces)
            {
                if (!drawn.Id.TryGetSector(out SectorFaceIdentity face))
                    continue;

                int kind = random.Next(20);
                TextureArea area;

                if (kind == 0 && level.Settings.AnimatedTextureSets.Count > 0)
                    area = Area(level.Settings.AnimatedTextureSets[random.Next(level.Settings.AnimatedTextureSets.Count)].Frames[0]);
                else if (kind < 4)
                    area = Area(other, first % (TileCount(other) - TilesPerRoom) + random.Next(TilesPerRoom), height: Tile / 2);
                else
                    area = Area(texture, first + random.Next(TilesPerRoom), Tile);

                if (kind % 5 == 1)
                    area.Rotate(random.Next(1, 4));

                if (kind % 7 == 1)
                    area.Mirror();

                if (kind == 5)
                    area.BlendMode = BlendMode.Additive;

                room.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, area);
            }
        }
    }

    private static AnimatedTextureFrame Frame(LevelTexture texture, int tile)
    {
        TextureArea area = Area(texture, tile, Tile);

        return new AnimatedTextureFrame { Texture = texture, TexCoord0 = area.TexCoord0, TexCoord1 = area.TexCoord1, TexCoord2 = area.TexCoord2, TexCoord3 = area.TexCoord3 };
    }

    private static TextureArea Area(AnimatedTextureFrame frame)
        => new() { Texture = frame.Texture, TexCoord0 = frame.TexCoord0, TexCoord1 = frame.TexCoord1, TexCoord2 = frame.TexCoord2, TexCoord3 = frame.TexCoord3 };

    private static TextureArea Area(LevelTexture texture, int tile, int height)
    {
        float left = tile % Columns(texture) * Tile;
        float top = tile / Columns(texture) * Tile;

        return new TextureArea
        {
            Texture = texture,
            TexCoord0 = new Vector2(left, top + height),
            TexCoord1 = new Vector2(left, top),
            TexCoord2 = new Vector2(left + Tile, top),
            TexCoord3 = new Vector2(left + Tile, top + height)
        };
    }

    private static int Columns(LevelTexture texture) => texture.Image.Width / Tile;

    private static int TileCount(LevelTexture texture) => Columns(texture) * (texture.Image.Height / Tile);
}
