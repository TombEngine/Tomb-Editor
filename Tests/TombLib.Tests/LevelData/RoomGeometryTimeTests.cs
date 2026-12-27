using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Tests.Infrastructure;
using TombLib.Utils;

namespace TombLib.Tests.LevelData;

/// <summary>
/// Measures how long the build, the relight and the picking of a room of 32 by 32 sectors take, to compare two versions of the code on one machine. Nothing is
/// asserted about the times, so a run has to be asked for: set <c>TOMBEDITOR_TIMES</c> to 1 and run this class alone, in a Release build for numbers that count.
/// </summary>
[TestClass]
[DoNotParallelize]
public class RoomGeometryTimeTests
{
    private const int Size = 32;
    private const int Click = Level.FullClickHeight;
    private const int WarmUps = 20;
    private const int Runs = 60;

    public required TestContext TestContext { get; set; }

    [TestMethod]
    public void TheTimesOfALargeRoom()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_TIMES") != "1")
            Assert.Inconclusive("The times are measured only when TOMBEDITOR_TIMES is 1.");

        Room room = CreateRoom();
        RoomGeometry geometry = room.RoomGeometry;
        var colors = new Vector3[geometry.VertexPositions.Count];
        Ray[] rays = [.. Rays()];
        int hits = 0;

        TestContext.WriteLine($"{geometry.VertexRangeLookup.Count} faces, {geometry.VertexPositions.Count} vertices, {room.Objects.OfType<LightInstance>().Count()} lights");
        Measure("Build", () => room.BuildGeometry());

        // A relight with many samples calculates only what changed since the last one, so the light of every vertex is measured apart from it.
        Measure("Light of every vertex", () => room.RoomLight.CalculateVertexColors(room, highQuality: false, colors));
        Measure("Light of every vertex in high quality", () => room.RoomLight.CalculateVertexColors(room, highQuality: true, colors));
        Measure("Relight of an unchanged room in high quality", () => room.RebuildLighting(highQualityLighting: true));

        Measure($"{rays.Length} picks", () => hits = rays.Count(ray => room.RoomPicker.RayIntersectsGeometry(ray) is not null));
        Measure("Build and the first pick", () =>
        {
            room.BuildGeometry();
            room.RoomPicker.RayIntersectsGeometry(rays[0]);
        });

        Assert.AreEqual(rays.Length, hits, "Every ray starts in the room and hits a face.");
    }

    // Steps, slopes, diagonal steps and walls all over the room, every face textured, and lights of the three common kinds.
    private static Room CreateRoom()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Large", Size, Size);

        for (int x = 1; x < Size - 1; x++)
        {
            for (int z = 1; z < Size - 1; z++)
            {
                int height = (x * 5 + z * 3) % 4 * Click;

                switch ((x + z * 7) % 9)
                {
                    case 0:
                        room.FloorCorners(x, z, height, height + Click, height, height);
                        break;

                    case 1:
                        room.FloorCorners(x, z, height + Click, height, height, height, DiagonalSplit.XpZn);
                        break;

                    case 2:
                        room.Floor(new RectangleInt2(x, z, x, z), height + 2 * Click).FloorSplit(x, z, new SectorSplit(height + Click));
                        break;

                    case 3 when z % 4 == 0:
                        room.Walls(new RectangleInt2(x, z, x, z));
                        break;

                    default:
                        room.Floor(new RectangleInt2(x, z, x, z), height).CeilingCorners(x, z, Room.DefaultHeight, Room.DefaultHeight - height, Room.DefaultHeight, Room.DefaultHeight);
                        break;
                }
            }
        }

        for (int i = 0; i < 12; i++)
        {
            LightType type = (i % 3) switch { 0 => LightType.Point, 1 => LightType.Spot, _ => LightType.Shadow };
            room.Add(new LightInstance(type) { Position = new Vector3((3 + i % 4 * 8) * 1024.0f, 2560.0f, (4 + i / 4 * 11) * 1024.0f), OuterRange = 8.0f, RotationX = -80.0f, Quality = LightQuality.High });
        }

        EveryShapeLevel.SetTexturesInMixedOrder(builder.Level, new TexturePictures.Picture(ImageC.CreateNew(256, 256)));
        builder.Build();

        return room.Room;
    }

    // From above every open sector to a point some sectors away, as the pointer picks in a view from above.
    private static IEnumerable<Ray> Rays()
    {
        for (int x = 1; x < Size - 1; x++)
        {
            for (int z = 1; z < Size - 1; z++)
            {
                var start = new Vector3((x + 0.37f) * 1024.0f, 2200.0f, (z + 0.61f) * 1024.0f);
                yield return new Ray(start, new Vector3(16.0f - x, -6.0f, 16.0f - z));
            }
        }
    }

    private void Measure(string name, Action action)
    {
        for (int i = 0; i < WarmUps; i++)
            action();

        var times = new List<double>(Runs);

        for (int i = 0; i < Runs; i++)
        {
            long start = Stopwatch.GetTimestamp();
            action();
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        times.Sort();
        TestContext.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{name}: median {times[Runs / 2]:0.000} ms, fastest {times[0]:0.000} ms"));
    }
}
