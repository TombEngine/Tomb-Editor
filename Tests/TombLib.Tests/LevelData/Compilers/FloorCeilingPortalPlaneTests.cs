using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// A floor or ceiling portal is compiled as one or more quads, one per plane of the opening. Sectors of the opening that lie in one plane share a quad;
/// sectors with the same tilt at another height lie in another plane and get their own quad. The engines clip the adjoining room to these quads, so a
/// quad must lie in the surface of every sector it stands for. TombEngine then joins the quads of one opening into one flat quad: at the lowest point of
/// a floor opening and at the highest point of a ceiling opening. A TombEngine mirror on the opening gets one mirror plane per tilt of its sectors, since the
/// engine draws each reflected object once per mirror of the room.
/// </summary>
[TestClass]
[DoNotParallelize]
public class FloorCeilingPortalPlaneTests
{
    private const int Click = Level.FullClickHeight;

    // The room below the opening is this many clicks lower than the room above it.
    private const int LowerRoomDepth = 8;

    // The sectors of the opening, room coordinates in both rooms.
    private static readonly RectangleInt2 s_opening = new(1, 1, 3, 2);

    // The floor of the room above in clicks, by sector of the opening. Row 1 rises by one click per sector toward positive X in each sector, from 1, 0
    // and 4 clicks; row 2 is flat at 1, 0 and 2 clicks. The first sector of each row is neither the lowest nor the highest one.
    private static readonly int[,] s_baseClicks = { { 1, 0, 4 }, { 1, 0, 2 } };
    private static readonly int[] s_risePerSector = [1, 0];

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR2)]
    public void EverySectorOfAClassicFloorAndCeilingOpeningLiesOnOneOfItsPortalQuads(TRVersion.Game version)
    {
        var (upper, lower) = Compile(version, (compiler, upperRoom, lowerRoom) =>
        {
            var rooms = (Dictionary<Room, tr_room>)CompilerStateText.RequiredField(compiler, "_tempRooms");
            return (Quads(rooms[upperRoom].Portals), Quads(rooms[lowerRoom].Portals));
        });

        foreach (var (x, z) in Sectors())
        {
            AssertOnAQuad(upper, x, z, ceilingOffset: 0, $"The floor portal at sector {x}, {z}");
            AssertOnAQuad(lower, x, z, ceilingOffset: 1, $"The ceiling portal at sector {x}, {z}");
        }
    }

    [TestMethod]
    public void TombEngineFloorAndCeilingPortalsReachTheLowestAndTheHighestPointOfTheOpening()
    {
        var (upper, lower) = Compile(TRVersion.Game.TombEngine, (compiler, upperRoom, lowerRoom) =>
        {
            var rooms = (Dictionary<Room, TombEngineRoom>)CompilerStateText.RequiredField(compiler, "_tempRooms");
            return (rooms[upperRoom].Portals.Single(), rooms[lowerRoom].Portals.Single());
        });

        // Engine Y points down. The floor portal lies at the lowest point of the floor, the ceiling portal one unit above the highest point.
        var heights = Sectors().SelectMany(sector => new[] { FloorHeight(sector.X, sector.Z, sector.X), FloorHeight(sector.X, sector.Z, sector.X + 1) }).ToList();
        int lowest = heights.Min();
        int highest = heights.Max();

        Assert.IsTrue(upper.Vertices.All(vertex => vertex.Y == -lowest), $"The floor portal is at {upper.Vertices[0].Y}, the lowest point at {-lowest}.");
        Assert.IsTrue(lower.Vertices.All(vertex => vertex.Y == -highest - 1), $"The ceiling portal is at {lower.Vertices[0].Y}, the highest point at {-highest}.");
    }

    [TestMethod]
    public void ATombEngineFloorMirrorWithAStepInItHasOneMirrorPlanePerTilt()
    {
        List<TombEngineMirror> mirrors = Compile(TRVersion.Game.TombEngine, (compiler, upperRoom, _) =>
        {
            var roomIndices = (Dictionary<Room, int>)CompilerStateText.RequiredField(compiler, "_roomRemapping");
            var allMirrors = (List<TombEngineMirror>)CompilerStateText.RequiredField(compiler, "_mirrors");
            return allMirrors.Where(mirror => mirror.Room == roomIndices[upperRoom]).ToList();
        }, PortalEffectType.ClassicMirror);

        // Row 1 of the opening rises toward positive X, row 2 is flat: two tilts, each at three heights.
        Assert.AreEqual(2, mirrors.Count, $"Mirror planes: {string.Join("; ", mirrors.Select(mirror => mirror.Plane))}.");
        Assert.AreEqual(2, mirrors.Select(mirror => mirror.Plane with { W = 0.0f }).Distinct().Count(), "The two mirror planes have the same tilt.");

        // The flat mirror lies in the floor of the first flat sector of the opening (engine Y points down).
        TombEngineMirror flat = mirrors.Single(mirror => mirror.Plane.X == 0.0f && mirror.Plane.Z == 0.0f);
        Assert.AreEqual(-FloorHeight(s_opening.X0, s_opening.Y1, s_opening.X0), -flat.Plane.W / flat.Plane.Y);
    }

    private static IEnumerable<(int X, int Z)> Sectors()
        => Enumerable.Range(s_opening.Y0, s_opening.Y1 - s_opening.Y0 + 1).SelectMany(z => Enumerable.Range(s_opening.X0, s_opening.X1 - s_opening.X0 + 1).Select(x => (x, z)));

    // The floor of the room above in world units relative to the room, at a grid corner on the near (cornerX = x) or far (x + 1) side of sector x, z.
    private static int FloorHeight(int x, int z, int cornerX)
        => (s_baseClicks[z - s_opening.Y0, x - s_opening.X0] + (cornerX - x) * s_risePerSector[z - s_opening.Y0]) * Click;

    private static T Compile<T>(TRVersion.Game version, Func<LevelCompiler, Room, Room, T> read, PortalEffectType floorPortalEffect = PortalEffectType.None)
    {
        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder upper = builder.AddRoom("Upper", 5, 4);
            RoomBuilder lower = builder.AddRoom("Lower", 5, 4, new VectorInt3(0, -LowerRoomDepth * Click, 0), ceiling: LowerRoomDepth * Click);

            const int Depth = LowerRoomDepth * Click;

            foreach (var (x, z) in Sectors())
            {
                int low = FloorHeight(x, z, x);
                int high = FloorHeight(x, z, x + 1);

                upper.FloorCorners(x, z, low, high, high, low);
                lower.CeilingCorners(x, z, Depth + low, Depth + high, Depth + high, Depth + low);
            }

            upper.Portal(s_opening, PortalDirection.Floor, lower.Room).Effect = floorPortalEffect;
        }, version);

        Room upperRoom = level.ExistingRooms.Single(room => room.Name == "Upper");
        Room lowerRoom = level.ExistingRooms.Single(room => room.Name == "Lower");
        var results = new List<T>(1);

        CompiledLevel.Compile(level, compiler =>
        {
            results.Add(read(compiler, upperRoom, lowerRoom));
            return string.Empty;
        });

        return results.Count == 1 ? results[0] : throw new InvalidOperationException("The compile did not reach the rooms.");
    }

    private static List<Quad> Quads(List<tr_room_portal> portals)
        => [.. portals.Select(portal => new Quad([.. portal.Vertices.Select(vertex => new VectorInt3(vertex.X, vertex.Y, vertex.Z))]))];

    // Checks that a quad covers the sector and lies in its surface at all four corners. The surface of both rooms is the floor of the room above, which
    // is at the height of the room above (0); engine Y points down and a ceiling portal is one unit above the surface.
    private static void AssertOnAQuad(List<Quad> quads, int x, int z, int ceilingOffset, string message)
    {
        bool found = quads.Any(quad => quad.Covers(x, z) && new[] { x, x + 1 }.All(cornerX => new[] { z, z + 1 }.All(cornerZ =>
            quad.HeightAt(cornerX, cornerZ) == -FloorHeight(x, z, cornerX) - ceilingOffset)));

        Assert.IsTrue(found, $"{message} lies on none of the {quads.Count} portal quads: {string.Join("; ", quads)}.");
    }

    /// <summary>A compiled floor or ceiling portal: four corners of a rectangle of sectors, in a plane.</summary>
    private sealed record Quad(VectorInt3[] Vertices)
    {
        private int MinX => Vertices.Min(vertex => vertex.X);
        private int MaxX => Vertices.Max(vertex => vertex.X);
        private int MinZ => Vertices.Min(vertex => vertex.Z);
        private int MaxZ => Vertices.Max(vertex => vertex.Z);

        public bool Covers(int x, int z)
            => MinX <= x * Level.SectorSizeUnit && (x + 1) * Level.SectorSizeUnit <= MaxX && MinZ <= z * Level.SectorSizeUnit && (z + 1) * Level.SectorSizeUnit <= MaxZ;

        /// <summary>Gets the engine Y of the plane at a grid corner, from the corners of the rectangle.</summary>
        public double HeightAt(int x, int z)
        {
            int Y(int cornerX, int cornerZ) => Vertices.Single(vertex => vertex.X == cornerX && vertex.Z == cornerZ).Y;

            double atMin = Y(MinX, MinZ);
            double alongX = (Y(MaxX, MinZ) - atMin) / (MaxX - MinX);
            double alongZ = (Y(MinX, MaxZ) - atMin) / (MaxZ - MinZ);

            return atMin + (x * Level.SectorSizeUnit - MinX) * alongX + (z * Level.SectorSizeUnit - MinZ) * alongZ;
        }

        public override string ToString()
            => string.Join(" ", Vertices.Select(vertex => $"({vertex.X} {vertex.Y} {vertex.Z})"));
    }
}
