using System.Buffers.Binary;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The sprites of a room in the level files of the games that draw them.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class RoomSpriteTests
{
    private const int MissingSequence = 9999;

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    public void TheFileOfARoom_HasItsSprites_EachWithAVertexOfItsOwn(TRVersion.Game version)
    {
        RoomFile file = Compile(version, Sprite(0, Vector3.One), Sprite(1, Vector3.One));

        CollectionAssert.AreEqual(new[] { (file.Vertices.Length - 2, 0), (file.Vertices.Length - 1, 1) }, file.Sprites);
        Assert.IsTrue(file.Vertices[^2..].All(static vertex => vertex.X == 1536 && vertex.Z == 1536));
        Assert.AreEqual(file.Size, file.SizeField, "The size of the geometry counts them.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR3X)]
    public void ASpriteThatNoWadHas_IsLeftOutWithAWarning(TRVersion.Game version)
    {
        SpriteInstance missing = Sprite(0, Vector3.One);
        missing.Sequence = MissingSequence;

        // The game reads the picture of a sprite without looking whether there is one.
        RoomFile file = Compile(version, missing, Sprite(1, Vector3.One));

        CollectionAssert.AreEqual(new[] { (file.Vertices.Length - 1, 1) }, file.Sprites);
        Assert.AreEqual(1, file.Warnings.Count(static text => text.Contains("not present in any of wads", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR3X)]
    public void TheTintOfASpriteInTr3_HasRedInItsHighBits_AsTheVerticesOfFacesHave(TRVersion.Game version)
    {
        Assert.AreEqual(0x7C00, Compile(version, Sprite(0, new Vector3(2.0f, 0.0f, 0.0f))).Vertices[^1].Color);
        Assert.AreEqual(0x001F, Compile(version, Sprite(0, new Vector3(0.0f, 0.0f, 2.0f))).Vertices[^1].Color);
    }

    private static SpriteInstance Sprite(int frame, Vector3 color)
        => new() { Sequence = (int)WadFixture.SpriteSequenceId, Frame = frame, Position = new Vector3(1536.0f, 256.0f, 1536.0f), Color = color };

    private static RoomFile Compile(TRVersion.Game version, params SpriteInstance[] sprites)
    {
        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder room = builder.AddRoom("Room", 4, 4);

            foreach (SpriteInstance sprite in sprites)
                room.Add(sprite);
        }, version);

        byte[] bytes = [];

        CompiledLevel compiled = CompiledLevel.Compile(level, compiler =>
        {
            var rooms = (Dictionary<Room, tr_room>)CompilerStateText.RequiredField(compiler, "_tempRooms");
            tr_room room = rooms.Values.Single();

            bytes = CompilerStateText.Written(writer =>
            {
                switch (level.Settings.Engine.LevelFileEngine.Version)
                {
                    case TRVersion.Game.TR1:
                        room.WriteTr1(writer);
                        break;

                    case TRVersion.Game.TR2:
                        room.WriteTr2(writer);
                        break;

                    default:
                        room.WriteTr3(writer);
                        break;
                }
            });

            return string.Empty;
        });

        return RoomFile.Read(bytes, level.Settings.Engine.LevelFileEngine.Version, compiled.Warnings);
    }

    // What the start of a room in a level file holds.
    private sealed record RoomFile((short X, short Z, int Color)[] Vertices, (int Vertex, int Texture)[] Sprites, int SizeField, int Size, IReadOnlyList<string> Warnings)
    {
        public static RoomFile Read(byte[] bytes, TRVersion.Game version, IReadOnlyList<string> warnings)
        {
            // Its place in the world stands before the geometry.
            const int Start = 16;

            int offset = Start + sizeof(int);
            int vertexSize = version switch { TRVersion.Game.TR1 => 8, _ => 12 };
            var vertices = new (short X, short Z, int Color)[Next()];

            for (int i = 0; i < vertices.Length; i++, offset += vertexSize)
                vertices[i] = ((short)At(offset), (short)At(offset + 4), At(offset + vertexSize - 2));

            // Faces with four and with three corners, and their textures.
            Skip(10);
            Skip(8);

            var sprites = new (int Vertex, int Texture)[Next()];

            for (int i = 0; i < sprites.Length; i++)
                sprites[i] = (Next(), Next());

            return new RoomFile(vertices, sprites, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(Start)), (offset - Start - sizeof(int)) / sizeof(ushort), warnings);

            int At(int place) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(place));

            int Next()
            {
                int value = At(offset);
                offset += sizeof(ushort);

                return value;
            }

            void Skip(int size)
            {
                int count = Next();
                offset += count * size;
            }
        }
    }
}
