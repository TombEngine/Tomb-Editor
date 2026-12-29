using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Immutable;
using System.Numerics;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.LevelProblems;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.Tests.LevelProblems;

/// <summary>
/// The list of the problems of a level session: empty until the checks are asked to run, kept when a run is cancelled, outdated from the first change of the level after a run began, and gone with its level; and the way
/// to a problem, also when its object, its sector or its room is gone.
/// </summary>
[TestClass]
public sealed class LevelProblemListTests
{
    [TestMethod]
    public void ALevelIsNotCheckedBeforeItIsAskedFor_AndACheckFindsItsProblems()
    {
        using var rig = new Rig();

        Assert.IsNull(rig.Problems.Findings);
        Assert.IsFalse(rig.Problems.IsOutdated);

        List<string> started = [];
        rig.Problems.Check(check => started.Add(check.Id));

        CollectionAssert.AreEqual(rig.Problems.Checks.Select(static check => check.Id).ToArray(), started);
        CollectionAssert.Contains(rig.Problems.Findings!.Select(static finding => finding.Check).ToArray(), LaraCheck.CheckId);
        Assert.AreEqual(1, rig.Announced.Count);
        Assert.IsFalse(rig.Problems.IsOutdated);
    }

    [TestMethod]
    public void TheChecksOfTheEditorAreAllOfThem_TheOneOfTheWayThroughTheLevelIncluded()
    {
        using var rig = new Rig();

        CollectionAssert.AreEqual(LevelChecks.All.ToArray(), rig.Problems.Checks.ToArray());
        CollectionAssert.Contains(rig.Problems.Checks.Select(static check => check.Id).ToArray(), PlayabilityCheck.CheckId);
    }

    [TestMethod]
    public void ACheckThatIsRegisteredBesidesIsRunToo()
    {
        using var rig = new Rig(static services => services.AddSingleton<ILevelCheck>(new OwnCheck()));

        rig.Problems.Check();

        Assert.AreEqual(OwnCheck.OwnId, rig.Problems.Checks[^1].Id);
        Assert.IsTrue(rig.Problems.Findings!.Any(static finding => finding.Check == OwnCheck.OwnId));
        Assert.IsTrue(rig.Problems.Findings!.Any(static finding => finding.Check == LaraCheck.CheckId));
    }

    [TestMethod]
    public void TheFirstChangeAfterACheckMakesTheListOutdated_AndASaveDoesNot()
    {
        using var rig = new Rig();

        rig.Document.MarkChanged();
        rig.Problems.Check();
        rig.Document.MarkSaved();

        Assert.IsFalse(rig.Problems.IsOutdated);
        Assert.AreEqual(1, rig.Announced.Count);

        rig.Document.Announce(new RoomGeometryChangedMessage(rig.Room));
        rig.Document.Announce(new RoomGeometryChangedMessage(rig.Room));

        Assert.IsTrue(rig.Problems.IsOutdated);
        Assert.IsNotNull(rig.Problems.Findings, "What was found stays in the list.");
        Assert.AreEqual(2, rig.Announced.Count, "The second change tells nothing new.");

        rig.Problems.Check();

        Assert.IsFalse(rig.Problems.IsOutdated);
    }

    [TestMethod]
    public void AChangeWhileTheChecksRunMakesTheirListOutdated()
    {
        using var rig = new Rig();

        rig.Problems.Check(check =>
        {
            if (check.Id == SoundCheck.CheckId)
                rig.Document.MarkChanged();
        });

        Assert.IsTrue(rig.Problems.IsOutdated);
    }

    [TestMethod]
    public void ACancelledCheckLeavesTheListAsItWas()
    {
        using var rig = new Rig();
        rig.Problems.Check();
        IReadOnlyList<LevelFinding>? before = rig.Problems.Findings;

        Assert.ThrowsException<OperationCanceledException>(() => rig.Problems.Check(null, new CancellationToken(canceled: true)));

        // Too late for the last check to start, and still in time for the list.
        using var stop = new CancellationTokenSource();
        Assert.ThrowsException<OperationCanceledException>(() => rig.Problems.Check(check =>
        {
            if (check == rig.Problems.Checks[^1])
                stop.Cancel();
        }, stop.Token));

        Assert.AreSame(before, rig.Problems.Findings);
        Assert.AreEqual(1, rig.Announced.Count);
    }

    [TestMethod]
    public void AMessageIsIgnoredInTheLevelOrInOneRoom_AndTheRoomComesFirst()
    {
        using var rig = new Rig();
        LevelFinding here = Finding(rig.Room, null) with { Message = s_format };
        LevelFinding there = Finding(rig.Other, null) with { Message = s_format };
        LevelFinding ofLevel = Finding(null, null) with { Message = s_format };

        rig.Problems.SetIgnored(new IgnoredFindingsState(IgnoredFindings.None, Rooms(rig.Other, "room")));

        Assert.IsNull(rig.Problems.FindIgnored(here));
        Assert.IsNull(rig.Problems.FindIgnored(ofLevel));
        Assert.AreEqual(new IgnoredFinding(InRoom: true, "room"), rig.Problems.FindIgnored(there));

        // A room that is not named keeps what it has.
        rig.Problems.SetIgnored(new IgnoredFindingsState(IgnoredFindings.None.Add(s_format.Key, "level"), Rooms(rig.Room, string.Empty)));

        Assert.AreEqual(new IgnoredFinding(InRoom: true, string.Empty), rig.Problems.FindIgnored(here));
        Assert.AreEqual(new IgnoredFinding(InRoom: true, "room"), rig.Problems.FindIgnored(there));
        Assert.AreEqual(new IgnoredFinding(InRoom: false, "level"), rig.Problems.FindIgnored(ofLevel));
        Assert.IsNull(rig.Problems.FindIgnored(Finding(rig.Room, null)), "A text without an id cannot be ignored.");
    }

    [TestMethod]
    public void AProblemOfSeveralRoomsComesBackWhenItReachesAnotherRoom()
    {
        using var rig = new Rig();
        LevelFinding here = Finding(rig.Room, null) with { Message = s_format };

        rig.Problems.SetIgnored(new IgnoredFindingsState(IgnoredFindings.None, Rooms(rig.Room, "room")));
        Assert.IsNotNull(rig.Problems.FindIgnored(here));
        Assert.IsNull(rig.Problems.FindIgnored(here with { OtherRooms = [rig.Other] }));

        rig.Problems.SetIgnored(new IgnoredFindingsState(IgnoredFindings.None, Rooms(rig.Other, string.Empty)));
        Assert.AreEqual(new IgnoredFinding(InRoom: true, "room"), rig.Problems.FindIgnored(here with { OtherRooms = [rig.Other] }));
    }

    [TestMethod]
    public void TheFailureOfACheckIsIgnoredWithoutThatOfAnother()
    {
        using var rig = new Rig(static services => services.AddSingleton<ILevelCheck>(new FailingCheck("a")).AddSingleton<ILevelCheck>(new FailingCheck("b")));

        rig.Problems.Check();
        LevelFinding[] failures = [.. rig.Problems.Findings!.Where(static finding => finding.Check is "a" or "b")];
        rig.Problems.SetIgnored(new IgnoredFindingsState(IgnoredFindings.None.Add(failures[0].Id!, string.Empty), new Dictionary<Room, ImmutableSortedDictionary<string, string>>()));

        Assert.AreEqual("CheckFailed.a", failures[0].Id);
        Assert.IsNotNull(rig.Problems.FindIgnored(failures[0]));
        Assert.IsNull(rig.Problems.FindIgnored(failures[1]));
    }

    [TestMethod]
    public void AnIgnoredMessageIsAChangeToSave_ButTheListStaysAsUpToDateAsItWas()
    {
        using var rig = new Rig();
        rig.Problems.Check();
        rig.Document.MarkSaved();

        rig.Problems.SetIgnored(new IgnoredFindingsState(IgnoredFindings.None.Add(s_format.Key, string.Empty), Rooms(rig.Room, string.Empty)));

        Assert.IsTrue(rig.Document.HasUnsavedChanges);
        Assert.IsFalse(rig.Problems.IsOutdated);
        Assert.AreEqual(2, rig.Announced.Count);

        rig.Document.MarkChanged();
        Assert.IsTrue(rig.Problems.IsOutdated);
        Assert.AreEqual(3, rig.Announced.Count);

        rig.Problems.SetIgnored(new IgnoredFindingsState(IgnoredFindings.None, Rooms(rig.Room, string.Empty)));
        Assert.IsTrue(rig.Problems.IsOutdated);
        Assert.AreEqual(4, rig.Announced.Count);
    }

    [TestMethod]
    public void AnotherLevelStartsUnchecked_AndTheListOfTheClosedOneSaysNothingMore()
    {
        using var rig = new Rig();
        ILevelProblemList closed = rig.Problems;
        closed.Check();

        rig.Open(Level.CreateSimpleLevel());
        closed.Check();

        Assert.IsNull(rig.Problems.Findings);
        Assert.AreEqual(1, rig.Announced.Count);
    }

    [TestMethod]
    public void TheProblemOfAnObjectSelectsIt_AndShowsTheSectorWhereItIsNow()
    {
        using var rig = new Rig();
        var camera = new CameraInstance { Position = Center(2, 3) };
        rig.Other.AddObject(rig.Level, camera);
        LevelFinding finding = Finding(rig.Other, new VectorInt2(2, 3)) with { Object = camera };

        camera.Position = Center(4, 5) + new Vector3(0.0f, 300.0f, 0.0f);

        Assert.IsTrue(rig.Navigation.GoTo(finding));
        Assert.AreSame(rig.Other, rig.Selection.Room);
        Assert.AreSame(camera, rig.Selection.Object);
        Assert.AreEqual("sector 4 5 at 300", rig.View.Requests.Last());
    }

    [TestMethod]
    public void TheCameraLooksBetweenTheFloorAndTheCeilingOfASector_AndAtTheMiddleOfTheRoomInAWall()
    {
        using var rig = new Rig();
        Sector sector = rig.Other.Sectors[2, 3];
        sector.Floor.XnZp = sector.Floor.XpZp = sector.Floor.XnZn = sector.Floor.XpZn = 1024;
        sector.Ceiling.XnZp = sector.Ceiling.XpZp = sector.Ceiling.XnZn = sector.Ceiling.XpZn = 2048;

        rig.Navigation.GoTo(Finding(rig.Other, new VectorInt2(2, 3)));
        Assert.AreEqual("sector 2 3 at 1536", rig.View.Requests.Last());

        rig.Navigation.GoTo(Finding(rig.Other, new VectorInt2(0, 3)));
        Assert.AreEqual("sector 0 3", rig.View.Requests.Last());
    }

    [TestMethod]
    public void AProblemWithoutAnObjectLeavesNoObjectSelected()
    {
        using var rig = new Rig();
        var camera = new CameraInstance { Position = Center(2, 3) };
        rig.Other.AddObject(rig.Level, camera);
        LevelFinding ofCamera = Finding(rig.Other, new VectorInt2(2, 3)) with { Object = camera };

        foreach (VectorInt2? sector in new VectorInt2?[] { new VectorInt2(3, 3), null })
        {
            rig.Navigation.GoTo(ofCamera);
            Assert.AreSame(camera, rig.Selection.Object);

            rig.Navigation.GoTo(Finding(rig.Room, sector));
            Assert.AreSame(rig.Room, rig.Selection.Room);
            Assert.IsNull(rig.Selection.Object, "The object of the other room would be deleted out of sight.");
        }
    }

    [TestMethod]
    public void TheProblemOfAnObjectThatIsGoneSelectsItsSector_AndOfASectorThatIsGoneTheRoom()
    {
        using var rig = new Rig();
        var camera = new CameraInstance { Position = Center(2, 3) };
        rig.Other.AddObject(rig.Level, camera);
        LevelFinding finding = Finding(rig.Other, new VectorInt2(2, 3)) with { Object = camera };
        rig.Other.RemoveObject(rig.Level, camera);

        Assert.IsTrue(rig.Navigation.GoTo(finding));
        Assert.IsNull(rig.Selection.Object);
        Assert.AreEqual((new VectorInt2(2, 3), new VectorInt2(2, 3)), (rig.Selection.Sectors.Start, rig.Selection.Sectors.End));
        Assert.AreEqual($"sector 2 3 at {rig.Other.GetLocalCenter().Y}", rig.View.Requests.Last());

        rig.Selection.ClearSectors();

        Assert.IsTrue(rig.Navigation.GoTo(Finding(rig.Other, new VectorInt2(2, 300))));
        Assert.IsFalse(rig.Selection.Sectors.Valid);
        Assert.AreEqual("reset False", rig.View.Requests.Last());
    }

    [TestMethod]
    public void AProblemOfTheLevelOrOfARoomThatIsGoneHasNoPlace()
    {
        using var rig = new Rig();
        Room deleted = rig.Other;
        rig.Level.Rooms[Array.IndexOf(rig.Level.Rooms, deleted)] = null;

        Assert.IsFalse(rig.Navigation.GoTo(Finding(null, null)));
        Assert.IsFalse(rig.Navigation.GoTo(Finding(deleted, new VectorInt2(1, 1))));
        Assert.AreSame(rig.Room, rig.Selection.Room);
    }

    private static readonly FindingFormat s_format = new("Test.Message", "Something is wrong.");

    private static Dictionary<Room, ImmutableSortedDictionary<string, string>> Rooms(Room room, string note)
        => new() { [room] = IgnoredFindings.None.Add(s_format.Key, note) };

    private static LevelFinding Finding(Room? room, VectorInt2? sector)
        => new("check", LevelFindingSeverity.Warning, room, sector, "Something is wrong.", null);

    private static Vector3 Center(int x, int z)
        => new((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (z + 0.5f) * Level.SectorSizeUnit);

    private sealed class OwnCheck : ILevelCheck
    {
        public const string OwnId = "own";

        public string Id => OwnId;

        public FindingText Name => "Own check";

        public FindingText Description => "Finds one problem.";

        public IEnumerable<LevelFinding> Run(Level level)
            => [new LevelFinding(OwnId, LevelFindingSeverity.Error, null, null, "Something is wrong.", null)];
    }

    private sealed class FailingCheck(string id) : ILevelCheck
    {
        public string Id => id;

        public FindingText Name => id;

        public FindingText Description => id;

        public IEnumerable<LevelFinding> Run(Level level)
            => throw new InvalidOperationException("It fails.");
    }

    // A level of two rooms in a session of the registrations of the editor, with a 3D view attached to the camera requests.
    private sealed class Rig : IDisposable
    {
        private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
        private readonly ServiceProvider _services;

        public Rig(Action<IServiceCollection>? configure = null)
        {
            var services = new ServiceCollection();

            services.AddSingleton(_settingsHost.Settings);
            services.AddTombEditorLevelProblems();
            configure?.Invoke(services);
            _services = services.AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorViewport().AddTombEditorRoomNavigation()
                .AddTombEditorLighting().AddTombEditorDocuments()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
            _ = _services.GetRequiredService<CameraRequests>().Attach(View);
            _services.GetRequiredService<IMessenger>().Register<Rig, LevelProblemsChangedMessage>(this, static (rig, message) => rig.Announced.Add(message));

            Other = new Room(Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.One, "Other");
            Level.Rooms[1] = Other;
            Open(Level);
        }

        public Level Level { get; } = Level.CreateSimpleLevel();

        public Room Room => Level.Rooms[0];

        public Room Other { get; }

        public List<LevelProblemsChangedMessage> Announced { get; } = [];

        public RecordingCameraView View { get; } = new();

        public ILevelProblemList Problems => Get<ILevelProblemList>();

        public LevelProblemNavigation Navigation => Get<LevelProblemNavigation>();

        public ILevelDocument Document => Get<ILevelDocument>();

        public ISelectionService Selection => Get<ISelectionService>();

        public void Open(Level level)
            => _ = _services.GetRequiredService<ILevelOpener>().Open(level);

        public void Dispose()
        {
            _services.Dispose();
            _settingsHost.Dispose();
        }

        private T Get<T>() where T : notnull
            => _services.GetRequiredService<ILevelSessionHost>().Current!.Services.GetRequiredService<T>();
    }
}
