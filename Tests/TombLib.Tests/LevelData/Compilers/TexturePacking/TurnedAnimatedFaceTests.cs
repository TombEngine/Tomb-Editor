using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.TexturePacking;

/// <summary>
/// A face can show a frame of an animation, or a part of one, turned and mirrored. In the compiled level each of its vertices has the same place in the texture as in the editor, on both sides of the face,
/// and in all frames.
/// </summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class TurnedAnimatedFaceTests
{
    private const float FrameSize = 64.0f;
    private const int FrameCount = 3;
    private const int ShownFrame = 1;

    private static readonly Rectangle2 s_frame = new(FrameSize, 0.0f, 2 * FrameSize, FrameSize);

    // Neither square nor in the middle of the frame, so that every turn puts it elsewhere.
    private static readonly Rectangle2 s_part = new(FrameSize + 8.0f, 16.0f, FrameSize + 40.0f, 32.0f);

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void EveryVertexShowsTheSamePlaceAsInTheEditor(TRVersion.Game version)
    {
        (Level level, Room room) = CreateLevel(version);
        Dictionary<FaceId, Look> painted = Paint(level, room);
        CompiledTextures textures = Compile(level, room);
        var wrong = new List<string>();

        foreach ((FaceId id, Look look) in painted)
        {
            Dictionary<Vector3, Vector2> editor = GetEditorCorners(room, id);
            CompiledFace[] sides = [.. textures.Faces.Where(face => editor.Keys.ToHashSet().SetEquals(face.Vertices))];

            Assert.AreEqual(look.DoubleSided && HasFaceForEachSide(level) ? 2 : 1, sides.Length, $"{id}, {look}");

            foreach (CompiledFace side in sides)
            {
                int[]? sequence = textures.Sequences.SingleOrDefault(frames => frames.Contains(side.TexInfo));

                Assert.IsNotNull(sequence, $"{id}, {look}: the face is animated.");
                Assert.AreEqual(FrameCount, sequence.Length);
                Assert.AreEqual(side.TexInfo, sequence[ShownFrame], "It starts with the frame that the editor shows.");

                for (int frame = 0; frame < FrameCount; frame++)
                {
                    var offset = new Vector2((frame - ShownFrame) * FrameSize, 0.0f);

                    if (!side.Vertices.Zip(textures.Corners[sequence[frame]]).All(corner => Vector2.Distance(editor[corner.First] + offset, corner.Second) < 0.01f))
                        wrong.Add($"{id}, {look}, frame {frame}");
                }
            }
        }

        Assert.AreEqual(0, wrong.Count, "Corners at another place: " + string.Join(Environment.NewLine, wrong.Take(10)));
        Assert.AreEqual(8, textures.Sequences.Length, "One for each shape, whole or in part, mirrored or not: the turned faces share it.");
    }

    // The engines that cannot draw a face from both sides get two faces.
    private static bool HasFaceForEachSide(Level level)
        => level.Settings.GameVersion == TRVersion.Game.TombEngine || !level.Settings.Engine.LevelFileEngine.Textures.HasDoubleSidedFaces;

    private static Dictionary<Vector3, Vector2> GetEditorCorners(Room room, FaceId id)
    {
        Assert.IsTrue(room.Drawn.TryGet(id, out RoomFace face));

        var corners = new Dictionary<Vector3, Vector2>();

        for (int i = 0; i < room.Drawn.CornersOfVertices(face).Length; i++)
            corners[room.Drawn.Positions[face.FirstVertex + i]] = room.Drawn.TextureCoordinates[face.FirstVertex + i];

        return corners;
    }

    // Paints the floor and the ceiling with every look, the quads and the triangles each in turn.
    private static Dictionary<FaceId, Look> Paint(Level level, Room room)
    {
        Look[] looks =
        [
            .. from part in new[] { false, true }
               from mirrored in new[] { false, true }
               from doubleSided in new[] { false, true }
               from turn in Enumerable.Range(0, 4)
               select new Look(part, mirrored, turn, doubleSided)
        ];

        var painted = new Dictionary<FaceId, Look>();
        SectorFaceIdentity[] faces = [.. room.Drawn.SectorFaces()];

        foreach (Sector sector in room.Sectors)
        {
            foreach (SectorFace face in sector.GetFaceTextures().Keys.ToArray())
                sector.SetFaceTexture(face, TextureArea.None);
        }

        foreach (var side in faces.Where(static face => face.Face.IsFloor() || face.Face.IsCeiling()).GroupBy(static face => face.Face.IsFloor()))
        {
            foreach (var shape in side.GroupBy(face => room.GetFaceShape(face.Position.X, face.Position.Y, face.Face)))
            {
                bool isTriangle = shape.Key == FaceShape.Triangle;
                int count = 0;

                foreach (SectorFaceIdentity face in shape)
                {
                    Look look = looks[count++ % looks.Length];
                    room.Sectors[face.Position.X, face.Position.Y].SetFaceTexture(face.Face, look.GetArea(level.Settings.Textures[^1], isTriangle));
                    painted.Add(new FaceId(face.Position.X, face.Position.Y, face.Face), look);
                }

                Assert.IsTrue(count >= looks.Length, $"{count} faces of the shape {shape.Key} are too few for all looks.");
            }
        }

        room.BuildGeometry();
        return painted;
    }

    private static CompiledTextures Compile(Level level, Room room)
    {
        CompiledRooms compiled = CompiledRooms.Of(level);
        object manager = CompilerStateText.RequiredField(compiled.Compiler, "_textureInfoManager");
        var animations = (TextureAnimations)CompilerStateText.RequiredField(manager, "_animations");

        // Animations with equal pictures share their areas once these are on their pages.
        Dictionary<int, Vector2[]> corners = animations.Shown.SelectMany(static animation => animation.Frames).DistinctBy(static frame => frame.TexInfoIndex)
            .ToDictionary(static frame => frame.TexInfoIndex, static frame => frame.AbsCoord);

        if (manager is TombEngineTexInfoManager tombEngineManager)
        {
            TombEngineRoom tombEngineRoom = compiled.TombEngine(room);

            return new CompiledTextures(
                [.. tombEngineRoom.Polygons.Select(face => new CompiledFace([.. face.Indices.Select(index => GetRoomPosition(tombEngineRoom.Vertices[index].Position))], face.TextureId))],
                [.. tombEngineManager.AnimatedTextures.Select(static sequence => sequence.Value.Select(static frame => (int)frame).ToArray())],
                corners);
        }

        tr_room classicRoom = compiled.Classic(room);

        return new CompiledTextures(
            [.. classicRoom.Quads.Select(face => CreateFace(face.Vertices, face.Texture)), .. classicRoom.Triangles.Select(face => CreateFace(face.Vertices, face.Texture))],
            [.. ((TexInfoManager)manager).AnimatedTextures.Select(static sequence => sequence.Value.Select(static frame => (int)frame).ToArray())],
            corners);

        // Without the bit for a face that shows both sides.
        CompiledFace CreateFace(ushort[] vertices, ushort texture)
            => new([.. vertices.Select(index => classicRoom.Vertices[index].Position).Select(vertex => GetRoomPosition(new Vector3(vertex.X, vertex.Y, vertex.Z)))], texture & 0x7FFF);

        Vector3 GetRoomPosition(Vector3 position)
            => new(position.X, -position.Y - room.WorldPos.Y, position.Z);
    }

    // A room with a slope across half of its sectors, whose floor and ceiling are split into triangles there.
    private static (Level Level, Room Room) CreateLevel(TRVersion.Game version)
    {
        Room? room = null;

        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder hall = builder.AddRoom("Hall", 10, 10);
            room = hall.Room;

            for (int x = 1; x <= 4; x++)
            {
                for (int z = 1; z <= 8; z++)
                {
                    hall.FloorCorners(x, z, 256, 0, 0, 0);
                    hall.CeilingCorners(x, z, Room.DefaultHeight - 256, Room.DefaultHeight, Room.DefaultHeight, Room.DefaultHeight);
                }
            }
        }, version);

        Assert.IsNotNull(room);

        var texture = new MemoryTexture(level.Settings, "animated.png", TexturePictures.ColoredTiles(256, 256, 16, seed: 5));
        var set = new AnimatedTextureSet { Name = "Frames", AnimationType = AnimatedTextureAnimationType.Frames, Fps = 6.0f };

        for (int i = 0; i < FrameCount; i++)
        {
            Rectangle2 frame = s_frame + new Vector2((i - ShownFrame) * FrameSize, 0.0f);
            set.Frames.Add(new AnimatedTextureFrame { Texture = texture, TexCoord0 = frame.TopLeft, TexCoord1 = frame.TopRight, TexCoord2 = frame.BottomRight, TexCoord3 = frame.BottomLeft });
        }

        level.Settings.Textures.Add(texture);
        level.Settings.AnimatedTextureSets.Clear();
        level.Settings.AnimatedTextureSets.Add(set);

        return (level, room);
    }

    // The positions of the vertices in the room and the texture info whose corners they get.
    private sealed record CompiledFace(Vector3[] Vertices, int TexInfo);

    // The faces of the room, the texture infos of each sequence, and the corners of these in the texture.
    private sealed record CompiledTextures(CompiledFace[] Faces, int[][] Sequences, IReadOnlyDictionary<int, Vector2[]> Corners);

    // How a face shows the second frame.
    private sealed record Look(bool Part, bool Mirrored, int Turn, bool DoubleSided)
    {
        public TextureArea GetArea(Texture texture, bool isTriangle)
        {
            Rectangle2 shown = Part ? s_part : s_frame;

            var area = new TextureArea
            {
                Texture = texture,
                TexCoord0 = shown.TopLeft,
                TexCoord1 = shown.TopRight,
                TexCoord2 = shown.BottomRight,
                TexCoord3 = isTriangle ? shown.BottomRight : shown.BottomLeft,
                ParentArea = Part ? s_frame : Rectangle2.Zero,
                DoubleSided = DoubleSided
            };

            if (Mirrored)
                area.Mirror(isTriangle);

            area.Rotate(Turn, isTriangle);
            return area;
        }
    }
}
