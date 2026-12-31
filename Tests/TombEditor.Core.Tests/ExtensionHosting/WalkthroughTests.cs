using TestSupport;
using TombEditor.Extensions;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.SectorEnums;
using LevelFinding = TombLib.LevelData.Analysis.Checks.LevelFinding;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The walk through the level as extensions read it: it says the same as the messages of the check "Playability".
/// </summary>
[TestClass]
public sealed class WalkthroughTests
{
    [TestMethod]
    public void ADoorWithAKeyIsOpenOneStepLater_AndTheRecordsNameEachOther()
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        MoveableInstance door = level.AddDoor(), key = level.Add("KEY_ITEM2", level.West, 4, 1), hole = level.AddKeyHole(door, "KEY_HOLE2", 3, 3), medipack = level.Add("SMALLMEDI_ITEM", level.East, 4, 2);
        TriggerInstance finish = TwoRooms.AddTrigger(level.East, 5, 3, TriggerType.Trigger, TriggerTargetType.FinishLevel, new TriggerParameterUshort(0));
        rig.Sessions.Open(level.Level);

        Walkthrough found = Walk(rig);

        Assert.AreEqual((rig.Info.Revision, rig.Place(level.West.Room, 2, 2), 1), (found.Revision, found.Start, found.LastStep));
        Assert.IsFalse(found.IsCutShort || found.MissesFlipMaps);

        WalkthroughLock used = found.Locks.Single();
        Assert.AreEqual((rig.Ids.GetId(hole), rig.Place(level.West.Room, 3, 3), "KEY_ITEM2", 0, WalkthroughProblem.None), (used.Id, used.Place, used.Takes, used.Step, used.Problem));
        Assert.AreEqual(rig.Ids.GetId(key), used.Items.Single());
        Assert.AreEqual(used.Id, used.Triggers.Single().Device);

        WalkthroughDoor opened = found.Doors.Single();
        Assert.AreEqual((rig.Ids.GetId(door), rig.Place(level.West.Room, 6, 2), 1, WalkthroughProblem.None, null), (opened.Id, opened.Place, opened.Step, opened.Problem, opened.Needs));
        Assert.AreEqual((used.Id, 1, 1, 0, false), (opened.Openers.Single().Device, opened.Openers[0].SectorCount, opened.Openers[0].ReachedCount, opened.Openers[0].Step, opened.Openers[0].IsAssumed));
        Assert.IsFalse(opened.StartsOpen || opened.OpensByHand || opened.IsAssumed || opened.IsDoubtful);

        Assert.AreEqual(new WalkthroughItem(rig.Ids.GetId(key), rig.Place(level.West.Room, 4, 1), WalkthroughItemKind.Key) { Name = "KEY_ITEM2", Step = 0 }, found.Items.Single(static item => item.Kind == WalkthroughItemKind.Key));
        Assert.AreEqual(new WalkthroughItem(rig.Ids.GetId(medipack), rig.Place(level.East.Room, 4, 2), WalkthroughItemKind.Pickup) { Step = 1 }, found.Items.Single(static item => item.Kind == WalkthroughItemKind.Pickup));
        Assert.AreEqual(new WalkthroughTrigger(rig.Ids.GetId(finish), rig.Place(level.East.Room, 5, 3)) { Step = 1 }, found.Finishes.Single());

        // The places are those of the rooms, with their steps.
        foreach (WalkthroughRoom room in found.Rooms)
        {
            ReachedPlace[] places = [.. found.Places.Where(place => place.Place.Room == room.Id)];
            Assert.AreEqual((room.PlaceCount, room.ReachedCount, room.Id == rig.Ids.GetId(level.West.Room) ? 0 : 1), (places.Length, places.Length, room.Step));
            Assert.AreEqual(room.Step, places.Min(static place => place.Step));
        }

        Assert.AreEqual(2, found.Rooms.Count);
    }

    [TestMethod]
    [DataRow("behind the door", WalkthroughProblem.ItemNotReached)]
    [DataRow("nowhere", WalkthroughProblem.ItemNotInLevel)]
    [DataRow("no trigger", WalkthroughProblem.NoTrigger)]
    [DataRow("trigger behind the door", WalkthroughProblem.TriggerNotReached)]
    [DataRow("code bits", WalkthroughProblem.CodeBitsMissing)]
    [DataRow("no wad", WalkthroughProblem.NotInWads)]
    [DataRow("switch without a wad", WalkthroughProblem.DeviceNotInWads)]
    public void ADoorThatStaysShutTellsWhy_LikeTheMessages(string what, WalkthroughProblem problem)
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        MoveableInstance door = level.Add("DOOR_TYPE1", level.West, 6, 2, 270.0f, isInWads: what != "no wad");

        switch (what)
        {
            case "behind the door":
                level.Add("KEY_ITEM1", level.East, 3, 2);
                level.AddKeyHole(door, "KEY_HOLE1", 3, 3);
                break;

            case "nowhere":
                level.AddKeyHole(door, "KEY_HOLE1", 3, 3);
                break;

            case "trigger behind the door":
                TwoRooms.AddTrigger(level.East, 3, 3, TriggerType.Trigger, TriggerTargetType.Object, door);
                break;

            case "code bits":
                TwoRooms.AddTrigger(level.West, 3, 3, TriggerType.Trigger, TriggerTargetType.Object, door).CodeBits = 0x07;
                break;

            case "switch without a wad":
                TwoRooms.AddTrigger(level.West, 3, 3, TriggerType.Switch, TriggerTargetType.Object, level.Add("SWITCH_TYPE1", level.West, 3, 3, isInWads: false));
                TwoRooms.AddTrigger(level.West, 3, 3, TriggerType.Trigger, TriggerTargetType.Object, door);
                break;
        }

        rig.Sessions.Open(level.Level);
        Walkthrough found = Walk(rig);
        WalkthroughDoor shut = found.Doors.Single();

        Assert.AreEqual((problem, null), (shut.Problem, shut.Step));
        Assert.AreEqual(what is "behind the door" or "nowhere" ? "KEY_ITEM1" : null, shut.Needs);
        AssertSaysTheSame(rig, level.Level, found);

        // A door that the game does not have is in nobody's way.
        Assert.AreEqual(what == "no wad", found.Rooms.Single(room => room.Id == rig.Ids.GetId(level.East.Room)).Step is not null);
    }

    [TestMethod]
    public void TheRecordsSayTheSameAsTheMessages_InLevelsOfAllKinds()
    {
        using var rig = new WaysRig();
        int problems = 0, doubts = 0;

        foreach (string name in PathfindingLevels.Names)
        {
            Level level = PathfindingLevels.Build(name, TRVersion.Game.TR4);

            if (LaraStart.Of(level) is null)
                level.ExistingRooms.First().AddObject(level, new MoveableInstance { Position = new System.Numerics.Vector3(1536, 0, 1536) });

            rig.Sessions.Open(level);

            if (rig.WaitFor(rig.Lara.WalkThroughAsync()).Walkthrough is { } found)
                AssertSaysTheSame(rig, level, found);
        }

        for (int seed = 0; seed < 60; seed++)
        {
            Level level = CreateRandom(seed);
            rig.Sessions.Open(level);
            Walkthrough found = Walk(rig);
            (int told, int untold) = AssertSaysTheSame(rig, level, found);
            problems += told;
            doubts += untold;
        }

        Assert.IsTrue(problems > 100 && doubts > 50, $"{problems} problems and {doubts} doubts say little.");
    }

    [TestMethod]
    public void AWayThatOnlyAPushedBlockOpensIsDoubtful_AndItsPlacesAreNotReached()
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        MoveableInstance key = level.Add("KEY_ITEM1", level.East, 4, 2);
        level.West.Walls(new RectangleInt2(5, 1, 5, 3));
        level.Add("PUSHABLE_OBJECT1", level.West, 3, 3);
        rig.Sessions.Open(level.Level);

        Walkthrough found = Walk(rig);

        WalkthroughRoom east = found.Rooms.Single(room => room.Id == rig.Ids.GetId(level.East.Room));
        Assert.AreEqual((null, 0, true, true), (east.Step, east.ReachedCount, east.IsJoined, east.IsDoubtful));
        Assert.AreEqual((rig.Ids.GetId(key), null, true), (found.Items.Single().Id, found.Items.Single().Step, found.Items.Single().IsDoubtful));
        Assert.IsTrue(found.Places.All(place => place.Place.Room == rig.Ids.GetId(level.West.Room)), "The second play of the check goes on in the same places.");
        AssertSaysTheSame(rig, level.Level, found);
    }

    [TestMethod]
    public void WhatTheExtensionVouchesForCounts()
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        MoveableInstance door = level.AddDoor();
        RoomBuilder flipped = level.Builder.AddFlipRoom(level.West.Room, 3);
        flipped.Walls(new RectangleInt2(4, 1, 4, 3));
        rig.Sessions.Open(level.Builder.Build());
        RoomId east = rig.Ids.GetId(level.East.Room);
        var link = new WalkthroughLink(rig.Place(level.West.Room, 4, 3), rig.Place(level.East.Room, 5, 1));

        Assert.IsNull(StepOf(null, east));
        Assert.IsNull(StepOf(new WalkthroughOptions(), east));
        Assert.AreEqual(0, StepOf(new WalkthroughOptions { OpenDoors = [rig.Ids.GetId(door)] }, east));
        Assert.AreEqual(0, StepOf(new WalkthroughOptions { Links = [link] }, east));
        Assert.IsNull(StepOf(new WalkthroughOptions { Links = [new WalkthroughLink(link.To, link.From)] }, east), "She gets to no place where it begins.");
        Assert.IsNull(StepOf(new WalkthroughOptions { FlipMapsOn = [7] }, east), "There is no such flip map.");

        // The flip map puts a wall before the open door and where the way begins.
        Assert.IsNull(StepOf(new WalkthroughOptions { OpenDoors = [rig.Ids.GetId(door)], Links = [link], FlipMapsOn = [3] }, east));
        Assert.AreEqual(0, StepOf(new WalkthroughOptions { FlipMapsOn = [3] }, rig.Ids.GetId(flipped.Room)));

        // Neither does a way end in the wall.
        LevelPlace wall = rig.Place(flipped.Room, 4, 3);
        var intoWall = new WalkthroughLink(rig.Place(level.West.Room, 3, 3), rig.Place(level.West.Room, 4, 3));
        Assert.IsFalse(Walk(new WalkthroughOptions { Links = [intoWall], FlipMapsOn = [3] }).Places.Any(place => place.Place == wall));

        int? StepOf(WalkthroughOptions? options, RoomId room)
            => Walk(options).Rooms.Single(found => found.Id == room).Step;

        Walkthrough Walk(WalkthroughOptions? options)
            => rig.WaitFor(rig.Lara.WalkThroughAsync(options)).Walkthrough!;
    }

    [TestMethod]
    public void WhatCannotBeAnsweredIsRefusedWithAReason()
    {
        using var rig = new WaysRig();
        AssertRefused(RefusalKind.NothingOpen, "NoLevel", null);

        var empty = new LevelBuilder(TRVersion.Game.TombEngine);
        empty.AddRoom("Room", 5, 5);
        rig.Sessions.Open(empty.Build());
        AssertRefused(RefusalKind.NotPossible, "NoStart", null);

        TwoRooms walled = TwoRooms.Create();
        walled.West.Walls(new RectangleInt2(2, 2, 2, 2));
        rig.Sessions.Open(walled.Builder.Build());
        AssertRefused(RefusalKind.NotPossible, "NoStart", null);

        TwoRooms level = TwoRooms.Create();
        rig.Sessions.Open(level.Level);
        LevelPlace place = rig.Place(level.West.Room, 1, 1);
        AssertRefused(RefusalKind.NotPossible, "NoObject", new WalkthroughOptions { OpenDoors = [new ObjectId(12345)] });
        AssertRefused(RefusalKind.NotPossible, "NoPlace", new WalkthroughOptions { Links = [new WalkthroughLink(place, default)] });
        AssertRefused(RefusalKind.NotPossible, "NoPlace", new WalkthroughOptions { Links = [new WalkthroughLink(place with { X = 8 }, place)] });
        AssertRefused(RefusalKind.NotPossible, "InWall", new WalkthroughOptions { Links = [new WalkthroughLink(place, place with { X = 0 })] });

        void AssertRefused(RefusalKind refusal, string reason, WalkthroughOptions? options)
        {
            WalkthroughOutcome outcome = rig.WaitFor(rig.Lara.WalkThroughAsync(options));

            Assert.AreEqual((OutcomeKind.Refused, refusal, reason, null), (outcome.Kind, outcome.Refusal, outcome.Reason, outcome.Walkthrough));
        }
    }

    [TestMethod]
    public void TheListsOfTheOptionsAreReadBeforeTheCallReturns()
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        RoomId east = rig.Ids.GetId(level.East.Room);
        List<ObjectId> doors = [rig.Ids.GetId(level.AddDoor())];
        List<WalkthroughLink> links = [new WalkthroughLink(rig.Place(level.West.Room, 1, 1), rig.Place(level.East.Room, 5, 1))];
        List<int> flipMaps = [3];
        RoomBuilder flipped = level.Builder.AddFlipRoom(level.West.Room, 3);
        rig.Sessions.Open(level.Builder.Build());

        Task<WalkthroughOutcome>[] walks = [Start(new WalkthroughOptions { OpenDoors = doors }), Start(new WalkthroughOptions { Links = links }), Start(new WalkthroughOptions { FlipMapsOn = flipMaps })];
        doors.Clear();
        links.Clear();
        flipMaps.Clear();

        Assert.AreEqual(0, StepOf(walks[0], east));
        Assert.AreEqual(0, StepOf(walks[1], east));
        Assert.AreEqual(0, StepOf(walks[2], rig.Ids.GetId(flipped.Room)));

        // Another thread asks as well, and changes its list before the UI thread gets to the question.
        Task<WalkthroughOutcome> Start(WalkthroughOptions options)
            => Task.Run(() => (Walk: rig.Lara.WalkThroughAsync(options), 0)).GetAwaiter().GetResult().Walk;

        int? StepOf(Task<WalkthroughOutcome> walk, RoomId room)
            => rig.WaitFor(walk).Walkthrough!.Rooms.SingleOrDefault(found => found.Id == room)?.Step;
    }

    [TestMethod]
    public void AListThatIsMissingIsAnError()
    {
        using var rig = new WaysRig();
        rig.Sessions.Open(TwoRooms.Create().Level);

        AssertError("OpenDoors", new WalkthroughOptions { OpenDoors = null! });
        AssertError("Links", new WalkthroughOptions { Links = null! });
        AssertError("FlipMapsOn", new WalkthroughOptions { FlipMapsOn = null! });

        void AssertError(string list, WalkthroughOptions options)
        {
            var error = Assert.ThrowsException<ArgumentException>(() => rig.WaitFor(rig.Lara.WalkThroughAsync(options)));

            StringAssert.Contains(error.Message, list);
            Assert.AreEqual("options", error.ParamName);
        }
    }

    [TestMethod]
    [DataRow("edit")]
    [DataRow("choice")]
    [DataRow("other level")]
    [DataRow("cancel")]
    public void OnlyAChangeOfTheLevelOrACancelMeanwhileEndsIt(string what)
    {
        using var rig = new WaysRig();
        using var cancellation = new CancellationTokenSource();
        Level level = PlayableLevel.Build(4);
        rig.Sessions.Open(level);
        Task<WalkthroughOutcome> walk = rig.Lara.WalkThroughAsync(cancellationToken: cancellation.Token);
        Assert.IsFalse(walk.IsCompleted);

        switch (what)
        {
            case "edit":
                rig.RaiseFloor(level.ExistingRooms.First(), 9, 1, 256);
                break;

            case "choice":
                rig.Document.MarkChoiceChanged();
                break;

            case "other level":
                rig.Sessions.Open(PlayableLevel.Build(2));
                break;

            default:
                cancellation.Cancel();
                rig.WaitForCancel(walk);
                break;
        }

        if (what != "cancel")
        {
            WalkthroughOutcome outcome = rig.WaitFor(walk);
            Assert.AreEqual(what == "choice" ? (OutcomeKind.Done, null) : (OutcomeKind.Refused, RefusalKind.Changed), (outcome.Kind, outcome.Refusal));
        }

        Assert.AreEqual(rig.Info.Revision, Walk(rig).Revision);
    }

    private static Walkthrough Walk(WaysRig rig)
    {
        WalkthroughOutcome outcome = rig.WaitFor(rig.Lara.WalkThroughAsync());
        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);

        return outcome.Walkthrough!;
    }

    /// <summary>Makes the places of the warnings and of the missed pickups anew from the records alone. Gives how many were compared, and how many are doubtful.</summary>
    internal static (int Told, int Untold) AssertSaysTheSame(WaysRig rig, Level level, Walkthrough found)
    {
        LevelFinding[] findings = [.. new PlayabilityCheck().Run(level)];
        var told = new List<string>();

        told.AddRange(found.Locks.Where(static hole => IsTold(hole.Problem, hole.IsDoubtful)).Select(static hole => Describe(hole.Place)));
        told.AddRange(found.Doors.Where(static door => IsTold(door.Problem, door.IsDoubtful)).Select(static door => Describe(door.Place)));
        told.AddRange(found.Shortages.Select(shortage => Describe(found.Locks.First(hole => hole.Takes == shortage.Item && hole.Problem != WalkthroughProblem.NotInWads && hole.Triggers.Count > 0).Place)));

        if (!found.IsCutShort)
        {
            told.AddRange(found.Items.Where(static item => item is { Step: null, IsInWads: true, IsDoubtful: false } && item.Kind != WalkthroughItemKind.Pickup).Select(static item => Describe(item.Place)));
            told.AddRange(found.Secrets.Where(static secret => secret is { Step: null, IsDoubtful: false }).Select(static secret => Describe(secret.Place)));
            told.AddRange(found.Rooms.Where(static room => room is { ReachedCount: 0, IsJoined: true, IsDoubtful: false }).Select(static room => room.Id.ToString()));

            if (found.Finishes.Count > 0 && found.Finishes.All(static finish => finish is { Step: null, IsDoubtful: false }))
                told.Add(Describe(found.Finishes[0].Place));
        }

        string[] messages = [.. findings.Where(static finding => finding.Severity == LevelFindingSeverity.Warning).Select(Place)];
        CollectionAssert.AreEquivalent(messages, told, $"{string.Join('\n', findings.Select(static finding => finding.Message))}\n\n{string.Join('\n', told)}");

        // A note names the pickups of a room.
        string[] pickups = [.. findings.Where(static finding => finding is { Severity: LevelFindingSeverity.Information, Object: not null }).SelectMany(finding => finding.Places.Count > 0 ? finding.Places.Select(static place => place.Object!) : [finding.Object!])
            .Select(pickup => rig.Ids.GetId(pickup).ToString())];
        string[] missed = [.. found.Items.Where(static item => item is { Kind: WalkthroughItemKind.Pickup, Step: null, IsInWads: true, IsDoubtful: false }).Select(static item => item.Id.ToString())];

        if (!found.IsCutShort)
            CollectionAssert.AreEquivalent(pickups, missed);

        // The note about what is left out counts it.
        int untold = found.Locks.Count(static hole => hole.IsDoubtful) + found.Doors.Count(static door => door.IsDoubtful) + found.Secrets.Count(static secret => secret.IsDoubtful) + found.Rooms.Count(static room => room.IsDoubtful)
            + found.Items.Count(static item => item.IsDoubtful && item.Kind != WalkthroughItemKind.Pickup) + (found.Finishes.Any(static finish => finish.IsDoubtful) ? 1 : 0);
        string? note = findings.Select(static finding => finding.Message.ToString()).SingleOrDefault(static message => message.Contains(" not told, because Lara may get there", StringComparison.Ordinal));
        Assert.AreEqual(untold > 0, note is not null, note);

        if (note is not null)
            StringAssert.Contains(note, untold.ToString());

        return (told.Count, untold);

        string Place(LevelFinding finding)
            => finding.Sector is { } sector ? Describe(rig.Place(finding.Room!, sector.X, sector.Y)) : rig.Ids.GetId(finding.Room!).ToString();

        static bool IsTold(WalkthroughProblem problem, bool isDoubtful)
            => !isDoubtful && problem is not (WalkthroughProblem.None or WalkthroughProblem.NotJudged or WalkthroughProblem.NotInWads);

        static string Describe(LevelPlace place)
            => $"{place.Room} {place.X} {place.Z}";
    }

    // Rooms with doors, switches, holes, items and blocks anywhere, and triggers that name them.
    private static Level CreateRandom(int seed)
    {
        var random = new Random(seed);
        Level level = PlayableLevel.Build(2, penned: true);
        Room[] rooms = [.. level.ExistingRooms];
        string[] names = ["DOOR_TYPE1", "KEY_ITEM1", "KEY_ITEM2", "KEY_HOLE1", "KEY_HOLE2", "PUZZLE_ITEM1_COMBO1", "PUZZLE_HOLE1", "SMALLMEDI_ITEM", "SWITCH_TYPE1"];
        var added = new List<MoveableInstance>();

        // Without the switches that open them, the doors of the level keep her in a part of it.
        foreach (Room room in rooms.Where(_ => random.Next(2) == 0))
        {
            foreach (TriggerInstance trigger in room.Triggers.Where(static trigger => trigger.TriggerType == TriggerType.Switch).ToArray())
                trigger.TriggerType = TriggerType.Dummy;
        }

        for (int i = 0; i < 14; i++)
            added.Add(PlayableLevel.Place(new RoomBuilder(level, Pick(rooms)), Pick(names), random.Next(1, 11), random.Next(1, 11)));

        // What a block that can be pushed leads to is doubtful.
        if (seed % 2 == 0)
        {
            foreach (Room room in rooms)
                _ = PlayableLevel.Place(new RoomBuilder(level, room), "PUSHABLE_OBJECT1", 3, 5);
        }

        foreach (MoveableInstance device in added.Where(static item => item.WadObjectId.ToString(TRVersion.Game.TombEngine).Contains("HOLE")).ToArray())
        {
            if (random.Next(4) == 0)
                continue;

            AddTrigger(device.Room, device.SectorPosition.X, device.SectorPosition.Y, TriggerType.Key, TriggerTargetType.Object, device);
            AddTrigger(device.Room, device.SectorPosition.X, device.SectorPosition.Y, TriggerType.Trigger, TriggerTargetType.Object, Pick(added.ToArray()));
        }

        AddTrigger(Pick(rooms), random.Next(1, 11), random.Next(1, 11), TriggerType.Trigger, TriggerTargetType.FinishLevel, new TriggerParameterUshort(0));
        AddTrigger(Pick(rooms), random.Next(1, 11), random.Next(1, 11), TriggerType.Trigger, TriggerTargetType.Secret, new TriggerParameterUshort(1));

        return level;

        T Pick<T>(T[] from)
            => from[random.Next(from.Length)];

        void AddTrigger(Room room, int x, int z, TriggerType type, TriggerTargetType targetType, ITriggerParameter target)
            => TwoRooms.AddTrigger(new RoomBuilder(level, room), x, z, type, targetType, target);
    }
}
