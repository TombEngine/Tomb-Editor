using System;
using System.Collections.Generic;
using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Core.Tests.Rendering.Emitters;

/// <summary>A level with painted rooms and a wad made in code: a small cross for each emitter, and sprites of fire, smoke, water and flies as the engine looks for them.</summary>
internal sealed class EmitterLevel
{
    private const int SpriteSize = 64;

    private readonly LevelBuilder _builder;
    private readonly TextureArea _stone;

    public EmitterLevel(TRVersion.Game game, bool hasSprites = true)
    {
        _builder = new LevelBuilder(game);
        Rules = Level.Settings.Engine.Objects.Emitters;

        var texture = new StoneTexture(Level.Settings);
        Level.Settings.Textures.Add(texture);
        _stone = new TextureArea { Texture = texture, TexCoord0 = new(0.0f, 0.0f), TexCoord1 = new(64.0f, 0.0f), TexCoord2 = new(64.0f, 64.0f), TexCoord3 = new(0.0f, 64.0f) };

        Level.Settings.Wads.Add(InMemoryWad.Create(CreateWad(hasSprites)));
    }

    public Level Level
        => _builder.Level;

    public EmitterRules Rules { get; }

    /// <summary>Gets the slot of an emitter.</summary>
    public uint GetSlot(EmitterKind kind)
    {
        foreach ((uint slot, EmitterKind own) in Rules.Slots)
        {
            if (own == kind)
                return slot;
        }

        throw new ArgumentException($"The engine has no {kind}.");
    }

    /// <summary>Adds a room with painted faces.</summary>
    public Room AddRoom(int sizeX, int sizeZ, VectorInt3 position = default, int ceiling = Room.DefaultHeight)
    {
        Room room = _builder.AddRoom($"Room {position}", sizeX, sizeZ, position, ceiling: ceiling).Room;
        room.Properties.AmbientLight = new Vector3(0.35f);
        Paint(room);
        return room;
    }

    /// <summary>Opens the floor of a room to the room below.</summary>
    /// <param name="upper">The upper room.</param>
    /// <param name="area">The sectors in the upper room.</param>
    /// <param name="lower">The lower room.</param>
    public void OpenFloor(Room upper, RectangleInt2 area, Room lower)
    {
        new RoomBuilder(Level, upper).Portal(area, PortalDirection.Floor, lower);
        Paint(upper);
        Paint(lower);
    }

    /// <summary>Makes the flip room of a room.</summary>
    public Room AddFlipRoom(Room room)
        => _builder.AddFlipRoom(room, 1).Room;

    /// <summary>Builds the faces of a room and paints all of them.</summary>
    public void Paint(Room room)
    {
        room.BuildGeometry();

        foreach (SectorFaceIdentity face in new List<SectorFaceIdentity>(room.Drawn.SectorFaces()))
            room.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, _stone);

        room.BuildGeometry();
    }

    /// <summary>Adds an emitter at a place that is measured from the corner of the room.</summary>
    public MoveableInstance Add(Room room, EmitterKind kind, Vector3 position, int ocb = 0, float rotationY = 0.0f)
    {
        var emitter = new MoveableInstance { WadObjectId = new WadMoveableId(GetSlot(kind)), Position = position, Ocb = (short)ocb, RotationY = rotationY };
        room.AddObject(Level, emitter);
        return emitter;
    }

    private Wad2 CreateWad(bool hasSprites)
    {
        var wad = new Wad2 { GameVersion = Level.Settings.GameVersion };

        foreach (uint slot in Rules.Slots.Keys)
        {
            var moveable = new WadMoveable(new WadMoveableId(slot));
            moveable.Bones.Add(new WadBone { Mesh = CreateCross() });
            wad.Moveables.Add(moveable.Id, moveable);
        }

        if (!hasSprites)
            return wad;

        foreach (uint slot in new HashSet<uint> { Rules.FireSprites, Rules.SparkSprites })
        {
            var sequence = new WadSpriteSequence(new WadSpriteSequenceId(slot));

            for (int frame = 0; frame < 4; frame++)
            {
                ImageC image = Rules.Style == EmitterStyle.Sprites ? CreateFlame(frame) : CreateCloud(frame);
                sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(image), Alignment = new RectangleInt2(-120, -480, 120, 32) });
            }

            wad.SpriteSequences.Add(sequence.Id, sequence);
        }

        // A splash and two streams, and a light and a dark fly.
        if (Rules.WaterfallSprites is { } waterfall)
            AddSequence(wad, waterfall, CreateCloud(0), CreateCloud(1), CreateCloud(2));

        if (Rules.FireflySprites is { } flies)
            AddSequence(wad, flies, CreateDot(), CreateDot());

        return wad;
    }

    private static void AddSequence(Wad2 wad, uint slot, params ImageC[] images)
    {
        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(slot));

        foreach (ImageC image in images)
            sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(image) });

        wad.SpriteSequences.Add(sequence.Id, sequence);
    }

    // A round fly on black, which has hardly more than a pixel in most pictures.
    private static ImageC CreateDot()
    {
        ImageC image = ImageC.CreateNew(16, 16);

        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                byte value = (byte)(Math.Clamp(1.5f - (new Vector2(x - 7.5f, y - 7.5f).Length() / 6.0f), 0.0f, 1.0f) * 255.0f);
                image.SetPixel(x, y, value, value, value, 255);
            }
        }

        return image;
    }

    // Three thin boxes along the axes, as the meshes of emitters often look.
    private static WadMesh CreateCross()
    {
        var mesh = new WadMesh();
        AddBox(mesh, new Vector3(90.0f, 8.0f, 8.0f), 230, 60, 60);
        AddBox(mesh, new Vector3(8.0f, 90.0f, 8.0f), 60, 210, 60);
        AddBox(mesh, new Vector3(8.0f, 8.0f, 90.0f), 80, 110, 240);
        return mesh;
    }

    private static void AddBox(WadMesh mesh, Vector3 half, byte red, byte green, byte blue)
    {
        ImageC color = ImageC.CreateNew(4, 4);
        color.Fill(new ColorC(red, green, blue));

        var texture = new TextureArea
        {
            Texture = new WadTexture(color), DoubleSided = true,
            TexCoord0 = new(0.0f, 0.0f), TexCoord1 = new(4.0f, 0.0f), TexCoord2 = new(4.0f, 4.0f), TexCoord3 = new(0.0f, 4.0f)
        };

        int first = mesh.VertexPositions.Count;

        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 position = half * new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner >> 2) * 2 - 1);
            mesh.VertexPositions.Add(position);
            mesh.VertexNormals.Add(Vector3.Normalize(position));
        }

        foreach ((int a, int b, int c, int d) in new[] { (0, 1, 3, 2), (4, 5, 7, 6), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5) })
            mesh.Polys.Add(new WadPolygon { Shape = WadPolygonShape.Quad, Index0 = first + a, Index1 = first + b, Index2 = first + c, Index3 = first + d, Texture = texture });
    }

    // A flame with a hard edge, whose tip sways.
    private static ImageC CreateFlame(int frame)
    {
        ImageC image = ImageC.CreateNew(32, SpriteSize);

        for (int y = 0; y < image.Height; y++)
        {
            float height = 1.0f - (y / (float)image.Height);
            float middle = 16.0f + (MathF.Sin((frame * 1.57f) + (height * 4.0f)) * 5.0f * height);
            float width = 13.0f * MathF.Sqrt(MathF.Max(1.0f - height, 0.0f)) * MathF.Min(height * 6.0f, 1.0f);

            for (int x = 0; x < image.Width; x++)
            {
                float edge = MathF.Abs(x - middle) / MathF.Max(width, 0.01f);

                if (edge < 1.0f)
                    image.SetPixel(x, y, 255, (byte)(240 - (edge * 160.0f)), (byte)MathF.Max(160 - (edge * 220.0f), 0.0f), 255);
            }
        }

        return image;
    }

    // A round cloud on black, which the additive blending shows. The later ones are smaller and more broken.
    private static ImageC CreateCloud(int frame)
    {
        ImageC image = ImageC.CreateNew(SpriteSize, SpriteSize);
        float radius = (SpriteSize / 2.0f) - (frame * 3.0f);

        for (int y = 0; y < SpriteSize; y++)
        {
            for (int x = 0; x < SpriteSize; x++)
            {
                float left = x - 31.5f, up = y - 31.5f;
                float angle = MathF.Atan2(up, left);
                float ripple = 1.0f + (0.14f * MathF.Sin((angle * 5.0f) + frame)) + (0.09f * MathF.Sin((angle * 9.0f) + (frame * 2.0f)));
                float distance = MathF.Sqrt((left * left) + (up * up)) / (radius * ripple);
                float light = MathF.Max(1.0f - distance, 0.0f) * (0.85f + (0.15f * MathF.Sin(x * 0.5f) * MathF.Sin((y * 0.4f) + frame)));
                byte value = (byte)(MathF.Min(light * 1.3f, 1.0f) * 255.0f);
                image.SetPixel(x, y, value, value, value, 255);
            }
        }

        return image;
    }

    // Reading a picture file needs Windows, so the test makes the picture.
    private sealed class StoneTexture : LevelTexture
    {
        public StoneTexture(LevelSettings settings)
            : base(settings, "stone.png")
        {
            ImageC image = ImageC.CreateNew(64, 64);

            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    bool isGap = y % 16 == 0 || (x + (y / 16 % 2 * 16)) % 32 == 0;
                    int value = isGap ? 22 : 52 + ((x * 7 + y * 13) % 11);
                    image.SetPixel(x, y, (byte)value, (byte)value, (byte)(value + 8), 255);
                }
            }

            image.FileName = "stone.png";
            Image = image;
        }
    }
}
