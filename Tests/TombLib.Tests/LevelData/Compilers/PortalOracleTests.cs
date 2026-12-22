using System.Collections.Concurrent;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// Checks the compiled portals of the Portals level of the compile goldens against what the engines do with a portal. An engine draws the room beyond a
/// portal only when the portal faces the camera: TRX and the original TR3 and TR4 code draw it when the dot product of the stored normal and the vector
/// from the camera to the first corner is negative, TombEngine when the dot product of the normal and the vector from the first corner to the camera is
/// not negative. So a portal must face exactly the cameras in front of the plane of its four corners, on the side of the room that owns it, and it must
/// lie in the surface of the sectors it stands for.
/// </summary>
[TestClass]
[DoNotParallelize]
public class PortalOracleTests
{
    private const int SectorSize = (int)Level.SectorSizeUnit;

    private static readonly ConcurrentDictionary<TRVersion.Game, CompiledPortals> s_compiled = new();

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, "Hub", "West")]
    [DataRow(TRVersion.Game.TR1, "Hub", "East")]
    [DataRow(TRVersion.Game.TR1, "Hub", "South")]
    [DataRow(TRVersion.Game.TR1, "Hub", "North")]
    [DataRow(TRVersion.Game.TR1, "North", "Hub")]
    [DataRow(TRVersion.Game.TR4, "Hub", "West")]
    [DataRow(TRVersion.Game.TR4, "West", "Hub")]
    [DataRow(TRVersion.Game.TR4, "Hall", "Pit")]
    [DataRow(TRVersion.Game.TR4, "Hall", "RampX")]
    [DataRow(TRVersion.Game.TR4, "Hall", "RampXZ")]
    [DataRow(TRVersion.Game.TR2, "Hall", "Pit")]
    [DataRow(TRVersion.Game.TR5, "Hall", "RampXZ")]
    [DataRow(TRVersion.Game.TR1X, "Hall", "RampXZ")]
    [DataRow(TRVersion.Game.TombEngine, "Hub", "West")]
    [DataRow(TRVersion.Game.TombEngine, "Hub", "East")]
    [DataRow(TRVersion.Game.TombEngine, "Hub", "South")]
    [DataRow(TRVersion.Game.TombEngine, "Hub", "North")]
    [DataRow(TRVersion.Game.TombEngine, "South", "Hub")]
    [DataRow(TRVersion.Game.TombEngine, "Hall", "RampX")]
    [DataRow(TRVersion.Game.TombEngine, "Hall", "RampXZ")]
    [DataRow(TRVersion.Game.TR4, "Pit", "Hall")]
    [DataRow(TRVersion.Game.TR4, "RampX", "Hall")]
    [DataRow(TRVersion.Game.TR4, "RampXZ", "Hall")]
    [DataRow(TRVersion.Game.TR3, "RampXZ", "Hall")]
    [DataRow(TRVersion.Game.TRNG, "RampX", "Hall")]
    [DataRow(TRVersion.Game.TombEngine, "RampX", "Hall")]
    [DataRow(TRVersion.Game.TombEngine, "RampXZ", "Hall")]
    [DataRow(TRVersion.Game.TombEngine, "Hall", "Pit")]
    [DataRow(TRVersion.Game.TombEngine, "Pit", "Hall")]
    public void APortalFacesExactlyTheCamerasInFrontOfItsCorners(TRVersion.Game version, string roomName, string adjoiningRoomName)
    {
        foreach (CompiledPortal portal in Compiled(version).Between(roomName, adjoiningRoomName))
        {
            VectorInt3 front = portal.FrontNormal();
            var wrong = Cameras(portal)
                .Select(camera => (Camera: camera, Side: Dot(front, camera - portal.Corners[0])))
                .Where(sample => sample.Side != 0 && portal.FacesCamera(sample.Camera) != sample.Side > 0)
                .Take(4)
                .ToList();

            Assert.AreEqual(0, wrong.Count, $"{version}: the portal {portal} faces the cameras behind it or turns away from the cameras in front of it, as at "
                + string.Join(", ", wrong.Select(sample => $"{sample.Camera} ({(sample.Side > 0 ? "in front" : "behind")})")) + ".");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, "Hall", "Pit")]
    [DataRow(TRVersion.Game.TR4, "Hall", "RampX")]
    [DataRow(TRVersion.Game.TR4, "Hall", "RampXZ")]
    [DataRow(TRVersion.Game.TR4, "Pit", "Hall")]
    [DataRow(TRVersion.Game.TR4, "RampX", "Hall")]
    [DataRow(TRVersion.Game.TR4, "RampXZ", "Hall")]
    [DataRow(TRVersion.Game.TR2, "RampX", "Hall")]
    [DataRow(TRVersion.Game.TR2, "Pit", "Hall")]
    [DataRow(TRVersion.Game.TR3X, "Hall", "Pit")]
    [DataRow(TRVersion.Game.TombEngine, "Hall", "Pit")]
    [DataRow(TRVersion.Game.TombEngine, "Hall", "RampX")]
    [DataRow(TRVersion.Game.TombEngine, "Hall", "RampXZ")]
    [DataRow(TRVersion.Game.TombEngine, "Pit", "Hall")]
    [DataRow(TRVersion.Game.TombEngine, "RampX", "Hall")]
    [DataRow(TRVersion.Game.TombEngine, "RampXZ", "Hall")]
    public void EveryOpenPartOfAFloorOrCeilingOpeningIsCoveredByAPortal(TRVersion.Game version, string roomName, string adjoiningRoomName)
    {
        CompiledPortals compiled = Compiled(version);
        Room room = compiled.Room(roomName);
        List<CompiledPortal> portals = compiled.Between(roomName, adjoiningRoomName);
        PortalInstance opening = room.Portals.Single(portal => portal.AdjoiningRoom.Name == adjoiningRoomName);
        bool isCeiling = opening.Direction == PortalDirection.Ceiling;

        foreach (VectorInt2 sector in Sectors(opening.Area))
        {
            foreach (VectorInt3[] part in OpenParts(room, sector, isCeiling))
            {
                // TombEngine joins the quads of an opening with several planes into one level quad, at or below every point of a floor opening and at or
                // above every point of a ceiling opening.
                bool covered = portals.Any(portal => portal.Covers(sector, room) && (portal.IsJoined
                    ? part.All(corner => isCeiling ? portal.Corners[0].Y <= corner.Y - 1 : portal.Corners[0].Y >= corner.Y)
                    : part.All(corner => portal.HeightAt(corner.X, corner.Z) == corner.Y - (isCeiling ? 1 : 0))));

                Assert.IsTrue(covered, $"{version}: the open part {string.Join(" ", part)} of sector {sector} of {roomName} lies on none of its portals: "
                    + string.Join("; ", portals) + ".");
            }
        }
    }

    // TRX does not trust the normal of a floor or ceiling portal: it computes the normal of the first three corners, keeps the sign of the stored Y part
    // and replaces the stored normal when the two differ, with the warning "Fixed room %d, portal normal %d" (M_ComputePortalNormal,
    // level/sections/rooms.c). The original TR3 and TR4 code use the stored normal as it is, so it has to be the one TRX computes.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    public void EveryClassicPortalHasTheNormalTrxComputesFromItsCorners(TRVersion.Game version)
    {
        CompiledPortals compiled = Compiled(version);
        var fixedByTrx = compiled.All.Where(portal => TrxNormal(portal) != portal.Normal).Select(portal => $"{portal} (TRX: {TrxNormal(portal)})").ToList();

        Assert.AreEqual(0, fixedByTrx.Count, $"{version}: TRX replaces the normal of " + string.Join("; ", fixedByTrx) + ".");
    }

    // TombEngine reflects in the plane of a mirror (Matrix::CreateReflection of the plane it reads, LoadMirrors in level.cpp), so the plane must hold
    // the corners of the portal it is made from.
    [TestMethod]
    [DataRow("Hall", "RampXZ")]
    [DataRow("Hub", "East")]
    [DataRow("RampX", "Hall")]
    public void ATombEngineMirrorLiesInThePlaneOfItsPortal(string roomName, string adjoiningRoomName)
    {
        CompiledPortals compiled = Compiled(TRVersion.Game.TombEngine);
        TombEngineMirror mirror = compiled.MirrorsOf(roomName).Single();

        foreach (CompiledPortal portal in compiled.Between(roomName, adjoiningRoomName))
        {
            foreach (VectorInt3 corner in portal.Corners)
            {
                float distance = mirror.Plane.X * corner.X + mirror.Plane.Y * corner.Y + mirror.Plane.Z * corner.Z + mirror.Plane.W;
                Assert.AreEqual(0.0f, distance, $"The mirror plane {mirror.Plane} of {roomName} misses the corner {corner} of its portal {portal}.");
            }
        }
    }

    // TRX puts a point at or below the floor of a portal sector into the room below and a point above its ceiling into the room above
    // (Room_GetSector), and along X and Z a point belongs to the sector it is in. A camera one unit inside the room that owns a level portal sees it, and
    // a camera one unit inside the other room does not; otherwise the room beyond flickers while the camera stands on the boundary. TombEngine draws a
    // portal also when the camera is in its plane, so there only the first half holds.
    [TestMethod]
    [DataRow(TRVersion.Game.TR4, "Hub", "West")]
    [DataRow(TRVersion.Game.TR4, "Hub", "East")]
    [DataRow(TRVersion.Game.TR4, "Hub", "South")]
    [DataRow(TRVersion.Game.TR4, "Hub", "North")]
    [DataRow(TRVersion.Game.TR4, "Hall", "Pit")]
    [DataRow(TRVersion.Game.TR4, "Pit", "Hall")]
    [DataRow(TRVersion.Game.TR1X, "West", "Hub")]
    [DataRow(TRVersion.Game.TR1X, "Pit", "Hall")]
    [DataRow(TRVersion.Game.TombEngine, "Hub", "West")]
    [DataRow(TRVersion.Game.TombEngine, "Hub", "North")]
    [DataRow(TRVersion.Game.TombEngine, "Hall", "Pit")]
    [DataRow(TRVersion.Game.TombEngine, "Pit", "Hall")]
    public void APortalFacesACameraOneUnitInsideTheRoomThatOwnsIt(TRVersion.Game version, string roomName, string adjoiningRoomName)
    {
        CompiledPortals compiled = Compiled(version);
        Room room = compiled.Room(roomName);
        List<CompiledPortal> portals = compiled.Between(roomName, adjoiningRoomName);
        PortalInstance opening = room.Portals.Single(portal => portal.AdjoiningRoom.Name == adjoiningRoomName);

        foreach ((VectorInt3 inside, VectorInt3 outside) in BoundaryCameras(room, opening))
        {
            CompiledPortal? portal = portals.FirstOrDefault(candidate => candidate.IsJoined
                || (candidate.Contains(inside) && candidate.Contains(outside) && (candidate.Direction is not (PortalDirection.Floor or PortalDirection.Ceiling) || candidate.IsLevel)));
            Assert.IsNotNull(portal, $"{version}: no portal of {roomName} stands where the camera {inside} crosses into {adjoiningRoomName}.");

            Assert.IsTrue(portal.FacesCamera(inside), $"{version}: the portal {portal} turns away from the camera {inside} inside {roomName}.");

            if (!portal.IsTombEngine)
                Assert.IsFalse(portal.FacesCamera(outside), $"{version}: the portal {portal} faces the camera {outside} inside {adjoiningRoomName}.");
        }
    }

    private static CompiledPortals Compiled(TRVersion.Game version)
        => s_compiled.GetOrAdd(version, CompiledPortals.Of);

    // Cameras on a grid around a portal: up to three sectors beyond its corners on X and Z and two sectors above and below them, at odd offsets, so
    // few of them lie in the plane of a sloped portal.
    private static IEnumerable<VectorInt3> Cameras(CompiledPortal portal)
    {
        const int Margin = 3 * SectorSize;
        const int Step = 192;

        int minX = portal.Corners.Min(corner => corner.X) - Margin, maxX = portal.Corners.Max(corner => corner.X) + Margin;
        int minY = portal.Corners.Min(corner => corner.Y) - 2 * SectorSize, maxY = portal.Corners.Max(corner => corner.Y) + 2 * SectorSize;
        int minZ = portal.Corners.Min(corner => corner.Z) - Margin, maxZ = portal.Corners.Max(corner => corner.Z) + Margin;

        for (int x = minX + 37; x <= maxX; x += Step)
        {
            for (int y = minY + 11; y <= maxY; y += Step / 2)
            {
                for (int z = minZ + 53; z <= maxZ; z += Step)
                    yield return new VectorInt3(x, y, z);
            }
        }
    }

    // The parts of a sector of a floor or ceiling opening that are open, each as its corners in engine coordinates (world units, Y down, the surface
    // itself): the whole sector when its surface is flat or one plane, else the triangles the room connection opens.
    private static IEnumerable<VectorInt3[]> OpenParts(Room room, VectorInt2 sector, bool isCeiling)
    {
        Room.RoomConnectionType type = (isCeiling ? room.GetCeilingRoomConnectionInfo(sector) : room.GetFloorRoomConnectionInfo(sector)).AnyType;
        SectorSurface surface = isCeiling ? room.Sectors[sector.X, sector.Y].Ceiling : room.Sectors[sector.X, sector.Y].Floor;

        if (type == Room.RoomConnectionType.NoPortal)
            yield break;

        if (surface.DiagonalSplit != DiagonalSplit.None)
            throw new InvalidOperationException("The portal level has no diagonal steps in an opening.");

        VectorInt3 Corner(SectorEdge edge, int dx, int dz)
            => new(room.WorldPos.X + (sector.X + dx) * SectorSize, -(room.WorldPos.Y + surface.GetHeight(edge)), room.WorldPos.Z + (sector.Y + dz) * SectorSize);

        VectorInt3 xnZn = Corner(SectorEdge.XnZn, 0, 0), xpZn = Corner(SectorEdge.XpZn, 1, 0), xnZp = Corner(SectorEdge.XnZp, 0, 1), xpZp = Corner(SectorEdge.XpZp, 1, 1);
        bool full = type == Room.RoomConnectionType.FullPortal;

        if (SectorSurface.IsQuad2(surface.XnZp, surface.XpZp, surface.XpZn, surface.XnZn))
            yield return [xnZn, xpZn, xnZp, xpZp];
        else if (surface.SplitDirectionIsXEqualsZ)
        {
            if (full || type == Room.RoomConnectionType.TriangularPortalXnZp)
                yield return [xnZn, xnZp, xpZp];

            if (full || type == Room.RoomConnectionType.TriangularPortalXpZn)
                yield return [xnZn, xpZn, xpZp];
        }
        else
        {
            if (full || type == Room.RoomConnectionType.TriangularPortalXnZn)
                yield return [xnZn, xpZn, xnZp];

            if (full || type == Room.RoomConnectionType.TriangularPortalXpZp)
                yield return [xpZn, xnZp, xpZp];
        }
    }

    // Pairs of cameras one unit apart across the boundary of a portal, the first inside the room that owns it: at the middle of every sector of a wall
    // opening, halfway between the floor and the ceiling, and at the middle of every level sector of a floor or ceiling opening.
    private static IEnumerable<(VectorInt3 Inside, VectorInt3 Outside)> BoundaryCameras(Room room, PortalInstance opening)
    {
        const int HalfSector = SectorSize / 2;

        foreach (VectorInt2 sector in Sectors(opening.Area))
        {
            int x = room.WorldPos.X + sector.X * SectorSize, z = room.WorldPos.Z + sector.Y * SectorSize;
            Sector inner = room.Sectors[sector.X, sector.Y];

            switch (opening.Direction)
            {
                case PortalDirection.Floor or PortalDirection.Ceiling:
                    SectorSurface surface = opening.Direction == PortalDirection.Floor ? inner.Floor : inner.Ceiling;

                    if (!surface.IsQuad || surface.XnZn != surface.XpZp || surface.XpZn != surface.XnZp || surface.XnZn != surface.XpZn)
                        continue;

                    // On the shared surface a point belongs to the room below.
                    int y = -(room.WorldPos.Y + surface.XnZn);
                    VectorInt3 onSurface = new(x + HalfSector, y, z + HalfSector), aboveSurface = new(x + HalfSector, y - 1, z + HalfSector);

                    yield return opening.Direction == PortalDirection.Floor ? (aboveSurface, onSurface) : (onSurface, aboveSurface);
                    break;

                default:
                    VectorInt2 inward = opening.Direction switch
                    {
                        PortalDirection.WallNegativeX => new VectorInt2(1, 0),
                        PortalDirection.WallPositiveX => new VectorInt2(-1, 0),
                        PortalDirection.WallNegativeZ => new VectorInt2(0, 1),
                        _ => new VectorInt2(0, -1)
                    };

                    // The first unit of the room's own sector next to the wall sector, and the last unit of the wall sector.
                    Sector next = room.Sectors[sector.X + inward.X, sector.Y + inward.Y];
                    int middleY = -(room.WorldPos.Y + (next.Floor.Max + next.Ceiling.Min) / 2);
                    int insideX = inward.X > 0 ? x + SectorSize : inward.X < 0 ? x - 1 : x + HalfSector;
                    int insideZ = inward.Y > 0 ? z + SectorSize : inward.Y < 0 ? z - 1 : z + HalfSector;
                    var inside = new VectorInt3(insideX, middleY, insideZ);

                    yield return (inside, new VectorInt3(insideX - inward.X, middleY, insideZ - inward.Y));
                    break;
            }
        }
    }

    // M_ComputePortalNormal of TRX: the cross product of the first two edges from the first corner, divided by the greatest common divisor of its
    // parts and turned to the sign of the stored Y part; a wall portal (Y part zero) keeps its normal.
    private static VectorInt3 TrxNormal(CompiledPortal portal)
    {
        if (portal.Normal.Y == 0)
            return portal.Normal;

        VectorInt3 first = portal.Corners[1] - portal.Corners[0], second = portal.Corners[2] - portal.Corners[0];
        long x = (long)first.Y * second.Z - (long)first.Z * second.Y;
        long y = (long)first.Z * second.X - (long)first.X * second.Z;
        long z = (long)first.X * second.Y - (long)first.Y * second.X;
        long divisor = long.Max(1, Gcd(Gcd(Math.Abs(x), Math.Abs(y)), Math.Abs(z)));
        int sign = Math.Sign(y) == Math.Sign(portal.Normal.Y) ? 1 : -1;

        return new VectorInt3((int)(sign * x / divisor), (int)(sign * y / divisor), (int)(sign * z / divisor));
    }

    private static long Gcd(long first, long second)
        => second == 0 ? first : Gcd(second, first % second);

    private static IEnumerable<VectorInt2> Sectors(RectangleInt2 area)
    {
        for (int z = area.Y0; z <= area.Y1; z++)
        {
            for (int x = area.X0; x <= area.X1; x++)
                yield return new VectorInt2(x, z);
        }
    }

    private static long Dot(VectorInt3 first, VectorInt3 second)
        => (long)first.X * second.X + (long)first.Y * second.Y + (long)first.Z * second.Z;

    /// <summary>A compiled portal of a room in world coordinates (engine Y points down), with the editor direction of the portal it stands for.</summary>
    private sealed record CompiledPortal(string Adjoining, PortalDirection Direction, VectorInt3 Normal, VectorInt3[] Corners, bool IsTombEngine, bool IsJoined)
    {
        /// <summary>Gets whether the engine draws the room beyond for a camera at a point.</summary>
        public bool FacesCamera(VectorInt3 camera)
            => IsTombEngine ? Dot(Normal, camera - Corners[0]) >= 0 : Dot(Normal, Corners[0] - camera) < 0;

        /// <summary>Gets the normal of the plane of the first three corners, pointing into the room that owns the portal.</summary>
        public VectorInt3 FrontNormal()
        {
            VectorInt3 first = Corners[1] - Corners[0], second = Corners[2] - Corners[0];
            var normal = new VectorInt3(first.Y * second.Z - first.Z * second.Y, first.Z * second.X - first.X * second.Z, first.X * second.Y - first.Y * second.X);
            bool pointsInward = Direction switch
            {
                PortalDirection.Floor => normal.Y < 0,
                PortalDirection.Ceiling => normal.Y > 0,
                PortalDirection.WallNegativeX => normal.X > 0,
                PortalDirection.WallPositiveX => normal.X < 0,
                PortalDirection.WallNegativeZ => normal.Z > 0,
                _ => normal.Z < 0
            };

            return pointsInward ? normal : new VectorInt3(-normal.X, -normal.Y, -normal.Z);
        }

        /// <summary>Gets whether all four corners are at one height.</summary>
        public bool IsLevel
            => Corners.All(corner => corner.Y == Corners[0].Y);

        /// <summary>Gets whether the rectangle of the portal on X and Z holds a sector of a room.</summary>
        public bool Covers(VectorInt2 sector, Room room)
        {
            int x = room.WorldPos.X + sector.X * SectorSize, z = room.WorldPos.Z + sector.Y * SectorSize;
            return Corners.Min(corner => corner.X) <= x && x + SectorSize <= Corners.Max(corner => corner.X)
                && Corners.Min(corner => corner.Z) <= z && z + SectorSize <= Corners.Max(corner => corner.Z);
        }

        /// <summary>Gets whether a point lies within the box of the four corners.</summary>
        public bool Contains(VectorInt3 point)
        {
            static bool Within(int value, IEnumerable<int> bounds)
                => bounds.Min() - 1 <= value && value <= bounds.Max() + 1;

            return Within(point.X, Corners.Select(corner => corner.X)) && Within(point.Y, Corners.Select(corner => corner.Y)) && Within(point.Z, Corners.Select(corner => corner.Z));
        }

        /// <summary>Gets the engine Y of the plane of a floor or ceiling portal at a point on X and Z, from its corners.</summary>
        public double HeightAt(int x, int z)
        {
            int minX = Corners.Min(corner => corner.X), maxX = Corners.Max(corner => corner.X);
            int minZ = Corners.Min(corner => corner.Z), maxZ = Corners.Max(corner => corner.Z);
            int Y(int cornerX, int cornerZ) => Corners.Single(corner => corner.X == cornerX && corner.Z == cornerZ).Y;

            double atMin = Y(minX, minZ);
            return atMin + (x - minX) * (double)(Y(maxX, minZ) - atMin) / (maxX - minX) + (z - minZ) * (double)(Y(minX, maxZ) - atMin) / (maxZ - minZ);
        }

        public override string ToString()
            => $"to {Adjoining}: normal {Normal}, corners {string.Join(" ", Corners)}";
    }

    /// <summary>The portals of every room of the Portals level compiled for one game version.</summary>
    private sealed class CompiledPortals
    {
        private readonly Level _level;
        private readonly Dictionary<string, List<CompiledPortal>> _portals;
        private readonly Dictionary<string, List<TombEngineMirror>> _mirrors;

        private CompiledPortals(Level level, Dictionary<string, List<CompiledPortal>> portals, Dictionary<string, List<TombEngineMirror>> mirrors)
        {
            _level = level;
            _portals = portals;
            _mirrors = mirrors;
        }

        public static CompiledPortals Of(TRVersion.Game version)
        {
            Level level = CompileLevels.Build("Portals", version);
            var portals = new Dictionary<string, List<CompiledPortal>>();
            var mirrors = new Dictionary<string, List<TombEngineMirror>>();

            CompiledLevel.Compile(level, compiler =>
            {
                var indices = (Dictionary<Room, int>)CompilerStateText.RequiredField(compiler, "_roomRemapping");
                var names = indices.ToDictionary(pair => pair.Value, pair => pair.Key.Name);

                foreach (Room room in level.ExistingRooms)
                    portals[room.Name] = Read(compiler, room, names);

                // The mirrors are in world coordinates already.
                if (compiler is LevelCompilerTombEngine)
                {
                    var compiledMirrors = (List<TombEngineMirror>)CompilerStateText.RequiredField(compiler, "_mirrors");

                    foreach (Room room in level.ExistingRooms)
                        mirrors[room.Name] = compiledMirrors.Where(mirror => mirror.Room == indices[room]).ToList();
                }

                return string.Empty;
            });

            return new CompiledPortals(level, portals, mirrors);
        }

        public IEnumerable<CompiledPortal> All
            => _portals.Values.SelectMany(portals => portals);

        public List<TombEngineMirror> MirrorsOf(string roomName)
            => _mirrors[roomName];

        public Room Room(string name)
            => _level.ExistingRooms.Single(room => room.Name == name);

        public List<CompiledPortal> Between(string roomName, string adjoiningRoomName)
        {
            List<CompiledPortal> portals = _portals[roomName].Where(portal => portal.Adjoining == adjoiningRoomName).ToList();
            return portals.Count > 0 ? portals : throw new InvalidOperationException($"The room {roomName} has no portal to {adjoiningRoomName}.");
        }

        private static List<CompiledPortal> Read(LevelCompiler compiler, Room room, Dictionary<int, string> names)
        {
            PortalDirection DirectionTo(string adjoining)
                => room.Portals.First(portal => portal.AdjoiningRoom.Name == adjoining).Direction;

            VectorInt3 World(int x, int y, int z)
                => new(room.WorldPos.X + x, y, room.WorldPos.Z + z);

            if (compiler is LevelCompilerTombEngine)
            {
                var rooms = (Dictionary<Room, TombEngineRoom>)CompilerStateText.RequiredField(compiler, "_tempRooms");
                var openings = room.Portals.Select(portal => portal.AdjoiningRoom.Name).ToList();

                return [.. rooms[room].Portals.Select(portal =>
                {
                    string adjoining = names[portal.AdjoiningRoom];
                    VectorInt3[] corners = [.. portal.Vertices.Select(vertex => World(vertex.X, vertex.Y, vertex.Z))];
                    bool joined = portal.Direction is PortalDirection.Floor or PortalDirection.Ceiling && corners.All(corner => corner.Y == corners[0].Y)
                        && Sectors(room.Portals.Single(opening => opening.AdjoiningRoom.Name == adjoining).Area).Any(sector => !IsLevel(room, sector, portal.Direction));

                    return new CompiledPortal(adjoining, DirectionTo(adjoining), portal.Normal, corners, IsTombEngine: true, joined);
                })];
            }

            var classicRooms = (Dictionary<Room, tr_room>)CompilerStateText.RequiredField(compiler, "_tempRooms");

            return [.. classicRooms[room].Portals.Select(portal =>
            {
                string adjoining = names[portal.AdjoiningRoom];
                VectorInt3[] corners = [.. portal.Vertices.Select(vertex => World(vertex.X, vertex.Y, vertex.Z))];
                return new CompiledPortal(adjoining, DirectionTo(adjoining), new VectorInt3(portal.Normal.X, portal.Normal.Y, portal.Normal.Z), corners,
                    IsTombEngine: false, IsJoined: false);
            })];
        }

        private static bool IsLevel(Room room, VectorInt2 sector, PortalDirection direction)
        {
            SectorSurface surface = direction == PortalDirection.Ceiling ? room.Sectors[sector.X, sector.Y].Ceiling : room.Sectors[sector.X, sector.Y].Floor;
            return surface.XnZn == surface.XpZn && surface.XpZn == surface.XnZp && surface.XnZp == surface.XpZp;
        }
    }
}
