using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>
/// The level checks on levels built in code: the start of the level (no Lara, Lara missing from the wads, several Laras), bad portals (one-sided, disjointed, recursive, to a room
/// that is gone) and rooms that no chain of passable portals joins to Lara's room; and that a portal made the way the editor makes it passes, flip rooms included.
/// </summary>
[TestClass]
public class LevelChecksTests
{
    [TestMethod]
    public void ALevelWithoutLaraIsAnErrorOfTheLevel_AndTheReachabilityCheckThenFindsNothing()
    {
        Level level = FaceTextures.Fill(Connected(out _, out _).Build());

        IReadOnlyList<LevelFinding> findings = LevelChecks.Run(level);

        LevelFinding finding = findings.Single();
        Assert.AreEqual(LaraCheck.CheckId, finding.Check);
        Assert.AreEqual(LevelFindingSeverity.Error, finding.Severity);
        Assert.IsNull(finding.Room, "No Lara concerns the level, not a room.");
        Assert.IsNull(finding.Sector);
    }

    [TestMethod]
    public void AFaceWithoutATextureIsListedBeforeTheSeams()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Steps", 6, 3);
        room.Floor(new RectangleInt2(2, 1, 2, 1), 512);
        Level level = FaceTextures.Fill(builder.Build());
        room.Room.Sectors[4, 1].SetFaceTexture(SectorFace.Floor, TextureArea.None);

        string[] checks = [.. LevelChecks.Run(level).Select(static finding => finding.Check).Distinct()];

        CollectionAssert.AreEqual(new[] { LaraCheck.CheckId, UntexturedCheck.CheckId, SeamLevelCheck.CheckId }, checks);
    }

    [TestMethod]
    public void TheErrorsOfEveryCheckAreListedBeforeTheWarnings()
    {
        Level level = new LevelBuilder(TRVersion.Game.TR4).Level;

        IReadOnlyList<LevelFinding> findings = LevelChecks.Run(level, [new FixedCheck("first", LevelFindingSeverity.Warning, LevelFindingSeverity.Error), new FixedCheck("second", LevelFindingSeverity.Error)]);

        CollectionAssert.AreEqual(new[] { "first 1", "second 0", "first 0" }, findings.Select(static finding => finding.Message.ToString()).ToArray());
    }

    [TestMethod]
    public void LaraWhomNoLoadedWadHasIsAnErrorAtHerSector()
    {
        LevelBuilder builder = Connected(out RoomBuilder first, out _);
        PlaceLara(first, 2, 3);

        LevelFinding finding = new LaraCheck().Run(builder.Build()).Single();

        Assert.AreEqual(LevelFindingSeverity.Error, finding.Severity);
        Assert.AreSame(first.Room, finding.Room);
        Assert.AreEqual(new VectorInt2(2, 3), finding.Sector);
        StringAssert.Contains(finding.Message.ToString(), "no loaded wad has her");
    }

    [TestMethod]
    public void EveryLaraOfSeveralIsAWarningAtHerSector_AndOneLaraInTheWadsPasses()
    {
        LevelBuilder builder = Connected(out RoomBuilder first, out RoomBuilder second);
        InMemoryWad.AddLara(builder.Level.Settings);
        PlaceLara(first, 2, 3);

        Assert.AreEqual(0, LevelChecks.Run(FaceTextures.Fill(builder.Build())).Count, "One Lara, in the wads, in textured rooms joined by a portal that the editor made.");

        PlaceLara(second, 4, 1);
        LevelFinding[] findings = [.. new LaraCheck().Run(builder.Build())];

        Assert.AreEqual(2, findings.Length);
        Assert.IsTrue(findings.All(static finding => finding.Severity == LevelFindingSeverity.Warning));
        CollectionAssert.AreEqual(new[] { first.Room, second.Room }, findings.Select(static finding => finding.Room).ToArray());
        Assert.AreEqual(new VectorInt2(4, 1), findings[1].Sector);
    }

    // Older versions left such a portal behind when they enlarged a room, so the levels of users have some.
    [TestMethod]
    public void AWallPortalInsideItsRoomIsAnErrorOfThatRoom()
    {
        LevelBuilder builder = Rooms(out RoomBuilder first, out RoomBuilder second);
        first.Room.AddObjectAndSingularPortal(builder.Level, new PortalInstance(new RectangleInt2(4, 1, 4, 3), PortalDirection.WallPositiveX, second.Room));

        LevelFinding finding = new PortalCheck().Run(builder.Build()).First(finding => finding.Room == first.Room);

        Assert.AreEqual(LevelFindingSeverity.Error, finding.Severity);
        StringAssert.Contains(finding.Message.ToString(), "stands inside the room, not at its east wall");
    }

    [TestMethod]
    public void APortalThatTheEditorMadePassesFromBothSides_FlipRoomsIncluded()
    {
        LevelBuilder builder = Rooms(out RoomBuilder first, out RoomBuilder second);
        builder.AddFlipRoom(second.Room, 1);
        first.Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, second.Room);
        RoomBuilder upper = builder.AddRoom("Upper", 6, 5, new VectorInt3(0, 1024, 0));
        first.Portal(new RectangleInt2(1, 1, 2, 2), PortalDirection.Ceiling, upper.Room);

        Assert.AreEqual(0, new PortalCheck().Run(builder.Build()).Count());
    }

    [TestMethod]
    public void APortalWithNoPortalBackIsOneSided_AtItsFirstSector()
    {
        LevelBuilder builder = Rooms(out RoomBuilder first, out RoomBuilder second);
        first.Room.AddObjectAndSingularPortal(builder.Level, new PortalInstance(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, second.Room));

        LevelFinding finding = new PortalCheck().Run(builder.Build()).Single();

        Assert.AreEqual(LevelFindingSeverity.Error, finding.Severity);
        Assert.AreSame(first.Room, finding.Room);
        Assert.AreEqual(new VectorInt2(5, 1), finding.Sector);
        StringAssert.Contains(finding.Message.ToString(), "one-sided");
        StringAssert.Contains(finding.Message.ToString(), "3 of its 3 sectors");
    }

    [TestMethod]
    public void AFloorPortalWhoseSectorsFallOutsideTheOtherRoomIsDisjointed()
    {
        LevelBuilder builder = Rooms(out RoomBuilder first, out _);
        RoomBuilder below = builder.AddRoom("Below", 4, 4, new VectorInt3(3, -2048, 0));

        // The room below covers the world sectors 3 to 6 on X, so the sectors 1 and 2 of the portal fall outside it.
        first.Room.AddObjectAndSingularPortal(builder.Level, new PortalInstance(new RectangleInt2(1, 1, 3, 1), PortalDirection.Floor, below.Room));
        below.Room.AddObjectAndSingularPortal(builder.Level, new PortalInstance(new RectangleInt2(0, 1, 0, 1), PortalDirection.Ceiling, first.Room));

        LevelFinding finding = new PortalCheck().Run(builder.Build()).Single();

        Assert.AreSame(first.Room, finding.Room);
        Assert.AreEqual(new VectorInt2(1, 1), finding.Sector);
        StringAssert.Contains(finding.Message.ToString(), "disjointed");
        StringAssert.Contains(finding.Message.ToString(), "2 of its 3 sectors");
    }

    [TestMethod]
    public void AWallPortalIntoAWallPortalStraightBackIsRecursive()
    {
        LevelBuilder builder = Rooms(out RoomBuilder first, out RoomBuilder second);

        // The second room starts at the world sector 4, so its sector 1 is the world sector 5, where the portal of the first room is.
        first.Room.AddObjectAndSingularPortal(builder.Level, new PortalInstance(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, second.Room));
        second.Room.AddObjectAndSingularPortal(builder.Level, new PortalInstance(new RectangleInt2(1, 1, 1, 3), PortalDirection.WallNegativeX, first.Room));

        LevelFinding[] ofFirst = [.. new PortalCheck().Run(builder.Build()).Where(finding => finding.Room == first.Room)];

        Assert.IsTrue(ofFirst.Any(static finding => finding.Message.ToString().Contains("recursive", StringComparison.Ordinal) && finding.Sector == new VectorInt2(5, 1)),
            string.Join(Environment.NewLine, ofFirst.Select(static finding => finding.Message)));
    }

    [TestMethod]
    public void APortalToARoomThatIsGoneIsAnError()
    {
        LevelBuilder builder = Connected(out RoomBuilder first, out RoomBuilder second);
        builder.Build();
        builder.Level.Rooms[Array.IndexOf(builder.Level.Rooms, second.Room)] = null;

        LevelFinding finding = new PortalCheck().Run(builder.Level).Single();

        Assert.AreSame(first.Room, finding.Room);
        StringAssert.Contains(finding.Message.ToString(), "no longer in the level");
    }

    [TestMethod]
    public void ARoomThatNoPassablePortalJoinsToLarasRoomIsAWarning_AndTheMessageTellsSolidFacesFromNoPortal()
    {
        LevelBuilder builder = Rooms(out RoomBuilder first, out RoomBuilder second);
        RoomBuilder third = builder.AddRoom("Third", 6, 5, new VectorInt3(8, 0, 0));
        RoomBuilder island = builder.AddRoom("Island", 4, 4, new VectorInt3(30, 0, 30));
        builder.AddFlipRoom(island.Room, 1);
        InMemoryWad.AddLara(builder.Level.Settings);

        first.Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, second.Room);
        second.Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, third.Room, PortalOpacity.SolidFaces);
        PlaceLara(first, 2, 2);

        LevelFinding[] findings = [.. new ReachabilityCheck().Run(builder.Build())];

        CollectionAssert.AreEqual(new[] { third.Room, island.Room }, findings.Select(static finding => finding.Room).ToArray(), "The flip room of the island goes with it.");
        Assert.IsTrue(findings.All(static finding => finding.Severity == LevelFindingSeverity.Information && finding.Sector is null));
        StringAssert.Contains(findings[0].Message.ToString(), "solid faces");
        Assert.IsFalse(findings[1].Message.ToString().Contains("solid faces", StringComparison.Ordinal));
    }

    [TestMethod]
    public void RoomsThatAreCutOffTogetherAreOneFinding()
    {
        LevelBuilder builder = Connected(out RoomBuilder first, out _);
        RoomBuilder[] cutscene = [.. Enumerable.Range(0, 30).Select(index => builder.AddRoom($"Cutscene {index}", 6, 5, new VectorInt3(index * 4, 0, 20)))];
        RoomBuilder store = builder.AddRoom("Store", 4, 4, new VectorInt3(0, 0, 40));

        for (int i = 1; i < cutscene.Length; i++)
            cutscene[i - 1].Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, cutscene[i].Room);

        InMemoryWad.AddLara(builder.Level.Settings);
        PlaceLara(first, 2, 2);

        LevelFinding[] findings = [.. new ReachabilityCheck().Run(builder.Build())];

        CollectionAssert.AreEqual(new[] { cutscene[0].Room, store.Room }, findings.Select(static finding => finding.Room).ToArray());
        StringAssert.Contains(findings[0].Message.ToString(), "group of 30 rooms");
        StringAssert.Contains(findings[0].Message.ToString(), "'Cutscene 0'");
        StringAssert.Contains(findings[1].Message.ToString(), "to this room");
        CollectionAssert.AreEqual(cutscene.Select(static room => room.Room).ToArray(), findings[0].Rooms.ToArray());
        CollectionAssert.AreEqual(new[] { store.Room }, findings[1].Rooms.ToArray());
    }

    [TestMethod]
    public void ARaisedFloorBesideAWallIsASeamWarningOnTheWallWhoseEdgeItSplits()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Steps", 6, 3);
        room.Floor(new RectangleInt2(2, 1, 2, 1), 512);
        Level level = builder.Build();

        LevelFinding[] findings = [.. LevelChecks.Run(level).Where(static finding => finding.Check == SeamLevelCheck.CheckId)];

        Assert.AreEqual(4, findings.Length, "The walls of the border rows on both sides of the raised sector.");
        Assert.IsTrue(findings.All(finding => finding.Severity == LevelFindingSeverity.Information && finding.Room == room.Room), "Most seams are never seen, and a level can have hundreds.");
        CollectionAssert.Contains(findings.Select(static finding => finding.Sector).ToArray(), new VectorInt2(1, 0));
        Assert.IsTrue(findings.All(static finding => finding.Suggestion is not null));
    }

    [TestMethod]
    public void TheIdsOfTheChecksAreUnique_AndARunOfSomeChecksGivesOnlyTheirFindings()
    {
        Level level = Connected(out _, out _).Build();
        ILevelCheck portals = LevelChecks.Find("PORTALS") ?? throw new AssertFailedException("The portal check is found whatever the case.");

        Assert.AreEqual(LevelChecks.All.Count, LevelChecks.All.Select(static check => check.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.IsTrue(LevelChecks.All.All(static check => check.Name.ToString().Length > 0 && check.Description.ToString().Length > 0));
        Assert.AreEqual(0, LevelChecks.Run(level, [portals]).Count, "The missing Lara is a finding of another check.");
        Assert.IsNull(LevelChecks.Find("nothing"));
    }

    [TestMethod]
    public void ARunEndsBeforeTheNextCheckWhenItIsCancelled()
    {
        Level level = new LevelBuilder(TRVersion.Game.TR4).Level;
        using var cancellation = new CancellationTokenSource();
        var next = new YieldingCheck(cancellation);

        Assert.ThrowsException<OperationCanceledException>(() => LevelChecks.Run(level, [new CancellingCheck(cancellation), next], cancellation.Token));

        Assert.AreEqual(0, next.Found);
    }

    [TestMethod]
    public void ARunThatIsCancelledDuringTheLastCheckEndsWithoutFindings_AndACheckThatYieldsItsFindingsStopsBetweenThem()
    {
        Level level = new LevelBuilder(TRVersion.Game.TR4).Level;
        using var duringLast = new CancellationTokenSource();
        Assert.ThrowsException<OperationCanceledException>(() => LevelChecks.Run(level, [new CancellingCheck(duringLast)], duringLast.Token));

        using var betweenFindings = new CancellationTokenSource();
        var yielding = new YieldingCheck(betweenFindings);
        Assert.ThrowsException<OperationCanceledException>(() => LevelChecks.Run(level, [yielding], betweenFindings.Token));
        Assert.AreEqual(1, yielding.Found);
    }

    [TestMethod]
    public void ACheckThatThrowsLeavesTheFindingsOfTheOthers_AndIsAFindingItself()
    {
        Level level = new LevelBuilder(TRVersion.Game.TR4).Level;

        IReadOnlyList<LevelFinding> findings = LevelChecks.Run(level, [new ThrowingCheck(new InvalidOperationException("Broken.")), new ThrowingCheck(new OperationCanceledException("Stopped.")), new FixedCheck("last", LevelFindingSeverity.Error)]);

        Assert.AreEqual(1, findings.Count(static finding => finding.Check == "last"));

        LevelFinding[] failed = [.. findings.Where(static finding => finding.Check == "throwing")];
        Assert.AreEqual(2, failed.Length, "What a check found before it threw is left out.");
        Assert.AreEqual(LevelFindingSeverity.Warning, failed[0].Severity);
        StringAssert.Contains(failed[0].Message.ToString(), "Broken.");
    }

    [TestMethod]
    public void AFindingOfAnObjectNamesTheObject()
    {
        LevelBuilder builder = Connected(out RoomBuilder first, out _);
        PlaceLara(first, 2, 3);

        Assert.AreSame(first.Room.Objects.OfType<MoveableInstance>().Single(), new LaraCheck().Run(builder.Build()).Single().Object);
        Assert.IsNull(new LaraCheck().Run(new LevelBuilder(TRVersion.Game.TR4).Level).Single().Object, "No Lara is no object.");
    }

    // Two rooms that overlap by two sectors on X, with no portal yet.
    private static LevelBuilder Rooms(out RoomBuilder first, out RoomBuilder second)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        first = builder.AddRoom("First", 6, 5);
        second = builder.AddRoom("Second", 6, 5, new VectorInt3(4, 0, 0));

        return builder;
    }

    // The two rooms, joined by a wall portal that the editor made (both sides).
    private static LevelBuilder Connected(out RoomBuilder first, out RoomBuilder second)
    {
        LevelBuilder builder = Rooms(out first, out second);
        first.Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, second.Room);

        return builder;
    }

    private static void PlaceLara(RoomBuilder room, int x, int z)
        => room.Add(new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = new Vector3((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (z + 0.5f) * Level.SectorSizeUnit) });

    // A check without findings that the user cancels while it runs.
    private sealed class CancellingCheck(CancellationTokenSource cancellation) : ILevelCheck
    {
        public string Id => "cancelling";

        public FindingText Name => Id;

        public FindingText Description => Id;

        public IEnumerable<LevelFinding> Run(Level level)
        {
            cancellation.Cancel();

            return [];
        }
    }

    // A check that the user cancels while it looks for its first finding.
    private sealed class YieldingCheck(CancellationTokenSource cancellation) : ILevelCheck
    {
        public string Id => "yielding";

        public FindingText Name => Id;

        public FindingText Description => Id;

        public int Found { get; private set; }

        public IEnumerable<LevelFinding> Run(Level level)
        {
            cancellation.Cancel();

            for (int i = 0; i < 3; i++)
            {
                Found++;
                yield return new LevelFinding(Id, LevelFindingSeverity.Warning, null, null, "Found.", null);
            }
        }
    }

    // A check that throws after its first finding.
    private sealed class ThrowingCheck(Exception exception) : ILevelCheck
    {
        public string Id => "throwing";

        public FindingText Name => Id;

        public FindingText Description => Id;

        public IEnumerable<LevelFinding> Run(Level level)
        {
            yield return new LevelFinding(Id, LevelFindingSeverity.Error, null, null, "Found before.", null);

            throw exception;
        }
    }

    // A check whose findings have the given severities.
    private sealed class FixedCheck(string id, params LevelFindingSeverity[] severities) : ILevelCheck
    {
        public string Id => id;

        public FindingText Name => id;

        public FindingText Description => id;

        public IEnumerable<LevelFinding> Run(Level level)
            => severities.Select((severity, index) => new LevelFinding(id, severity, null, null, $"{id} {index}", null));
    }
}
