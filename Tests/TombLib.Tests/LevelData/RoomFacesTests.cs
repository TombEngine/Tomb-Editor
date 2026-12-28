using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.SectorEnums;
using TombLib.Tests.Infrastructure;
using TombLib.Utils;

namespace TombLib.Tests.LevelData;

/// <summary>
/// The face list of a room (<see cref="RoomFaces"/>): its two orders, the way from a name to a face, and the corners of a face with the texture that they show.
/// </summary>
[TestClass]
public sealed class RoomFacesTests
{
    [TestMethod]
    public void TheListHasItsFacesInTwoOrdersAndFindsThemByName()
    {
        foreach (Room room in CreateRooms())
        {
            RoomFaces faces = room.Drawn;
            int nextVertex = 0;

            for (int i = 0; i < faces.Faces.Count; i++)
            {
                RoomFace face = faces.Faces[i];

                Assert.AreEqual(i, face.Index, room.Name);
                Assert.AreEqual(nextVertex, face.FirstVertex, "The vertices of the faces lie behind each other.");
                Assert.IsTrue(faces.TryGet(face.Id, out RoomFace found) && found == face, $"{room.Name}, {face.Id}");
                nextVertex += face.VertexCount;
            }

            Assert.AreEqual(nextVertex, faces.Positions.Count, room.Name);
            CollectionAssert.AreEqual(faces.Faces.OrderBy(static face => face.Id).ToArray(), faces.SortedFaces.ToArray(), room.Name);
            Assert.IsFalse(faces.TryGet(new FaceId(0, 0, SectorFace.Floor), out _), "The corner of a room has no floor.");
        }
    }

    [TestMethod]
    public void TheVerticesOfAFaceAreItsCornersWithTheTextureThatTheCompilersWriteThere()
    {
        foreach (Room room in CreateRooms())
        {
            RoomFaces faces = room.Drawn;

            foreach (RoomFace face in faces.Faces)
            {
                ReadOnlySpan<byte> corners = faces.CornersOfVertices(face);
                TextureArea front = new WrittenRoomFace(face, faces.TextureOf(face)).FrontTexture;

                Assert.AreEqual(face.VertexCount, corners.Length, $"{room.Name}, {face.Id}");
                Assert.AreEqual(faces.CornerCount(face), corners.ToArray().Distinct().Count(), $"{room.Name}, {face.Id}");

                for (int i = 0; i < corners.Length; i++)
                {
                    int vertex = face.FirstVertex + i;
                    int corner = faces.Corner(face, corners[i]);

                    Assert.AreEqual(faces.Positions[corner], faces.Positions[vertex], $"{room.Name}, {face.Id}, vertex {i}");
                    Assert.AreEqual(front.GetTexCoord(corners[i]), faces.TextureCoordinates[vertex], $"{room.Name}, {face.Id}, vertex {i}");
                }
            }
        }
    }

    private static IEnumerable<Room> CreateRooms()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);

        EveryShapeLevel.Shape(builder);
        EveryShapeLevel.SetTexturesInMixedOrder(builder.Level, new TexturePictures.Picture(ImageC.CreateNew(256, 256)));
        return builder.Build().ExistingRooms;
    }
}
