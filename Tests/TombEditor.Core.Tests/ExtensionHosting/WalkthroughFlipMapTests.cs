using System.Numerics;
using TestSupport;
using TombEditor.Extensions;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The walk through a level whose rooms turn, and the places on bridges, which are there in every version of the rooms.
/// </summary>
[TestClass]
public sealed class WalkthroughFlipMapTests
{
    private const int BridgeHeight = 512;

    [TestMethod]
    public void ARoomCountsTheSectorsOfBothVersionsOnce()
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        RoomBuilder flipped = level.Builder.AddFlipRoom(level.East.Room, 1);
        level.East.Walls(new RectangleInt2(1, 1, 3, 3));
        AddFlip(level.West, 3, 3, TriggerTargetType.FlipMap, 1);

        // She gets only into the flip room, which is open everywhere.
        WalkthroughRoom room = Walk(rig, level).Rooms.Single(found => found.Id == rig.Ids.GetId(level.East.Room));
        Assert.AreEqual((18, 18, 1), (room.PlaceCount, room.ReachedCount, room.Step));

        // There she turns it back.
        AddFlip(flipped, 5, 2, TriggerTargetType.FlipOff, 1);
        Walkthrough back = Walk(rig, level);
        room = back.Rooms.Single(found => found.Id == rig.Ids.GetId(level.East.Room));
        Assert.IsTrue(back.Places.Any(place => place.Place.Room == rig.Ids.GetId(level.East.Room) && place.Step == 2), "She is in both versions.");
        Assert.AreEqual((18, 18, 1), (room.PlaceCount, room.ReachedCount, room.Step));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ARoomThatIsAllWallsAtTheStartIsListed(bool isTurned)
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        level.Builder.AddFlipRoom(level.East.Room, 1);
        level.East.Walls(new RectangleInt2(1, 1, 6, 3));

        if (isTurned)
            AddFlip(level.West, 3, 3, TriggerTargetType.FlipMap, 1);

        WalkthroughRoom room = Walk(rig, level).Rooms.Single(found => found.Id == rig.Ids.GetId(level.East.Room));

        Assert.AreEqual((18, isTurned ? 18 : 0, isTurned ? 1 : null, true), (room.PlaceCount, room.ReachedCount, room.Step, room.IsJoined));
    }

    [TestMethod]
    public void APlaceOnABridgeComesOnce_AlsoWhenOtherRoomsTurn()
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        AddBridge(level, level.West, 4, 3);
        AddBridge(level, level.West, 5, 3);
        level.Builder.AddFlipRoom(level.East.Room, 1).Floor(new RectangleInt2(3, 3, 3, 3), 256);
        AddFlip(level.West, 3, 1, TriggerTargetType.FlipMap, 1);

        Walkthrough found = Walk(rig, level);

        ReachedPlace[] onBridges = [.. found.Places.Where(static place => place.Place.Height is not null)];
        CollectionAssert.AreEquivalent(new[] { 4, 5 }.Select(x => new ReachedPlace(rig.Place(level.West.Room, x, 3) with { Height = BridgeHeight }, 0)).ToArray(), onBridges);

        WalkthroughRoom west = found.Rooms.Single(room => room.Id == rig.Ids.GetId(level.West.Room));
        Assert.AreEqual((found.Places.Count(place => place.Place.Room == west.Id), 20), (west.ReachedCount, west.PlaceCount));
    }

    [TestMethod]
    public void TheCountsOfTheRoomsAreThoseOfThePlaces()
    {
        using var rig = new WaysRig();
        int both = 0;

        for (int seed = 0; seed < 60; seed++)
        {
            (TwoRooms level, Dictionary<RoomId, RoomId> baseRooms) = CreateRandom(rig, seed);
            Walkthrough found = Walk(rig, level);
            _ = WalkthroughTests.AssertSaysTheSame(rig, level.Level, found);
            CollectionAssert.AllItemsAreUnique(found.Places.Select(static place => place.Place).ToArray());

            foreach (WalkthroughRoom room in found.Rooms)
            {
                ReachedPlace[] places = [.. found.Places.Where(place => baseRooms.GetValueOrDefault(place.Place.Room, place.Place.Room) == room.Id)];

                Assert.AreEqual(places.Select(static place => (place.Place.X, place.Place.Z, place.Place.Height)).Distinct().Count(), room.ReachedCount, $"{seed}");
                Assert.AreEqual(places.Length == 0 ? null : places.Min(static place => place.Step), room.Step, $"{seed}");
                Assert.IsTrue(room.ReachedCount <= room.PlaceCount, $"{seed}: {room.ReachedCount} of {room.PlaceCount}");
                both += places.Select(static place => place.Place.Room).Distinct().Count() > 1 ? 1 : 0;
            }
        }

        Assert.IsTrue(both > 10, $"She was in both versions of only {both} rooms.");
    }

    [TestMethod]
    public void AFlipMapThatIsOnAtTheStartCanBeTurnedOff()
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        RoomBuilder flipped = level.Builder.AddFlipRoom(level.West.Room, 3);
        flipped.Walls(new RectangleInt2(5, 1, 5, 3));
        var options = new WalkthroughOptions { FlipMapsOn = [3] };
        Assert.IsNull(StepOfEast());

        AddFlip(flipped, 3, 3, TriggerTargetType.FlipOff, 3);
        Assert.AreEqual(1, StepOfEast());

        int? StepOfEast()
            => Walk(rig, level, options).Rooms.Single(room => room.Id == rig.Ids.GetId(level.East.Room)).Step;
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, false, true)]
    [DataRow(TRVersion.Game.TR2, false, true)]
    [DataRow(TRVersion.Game.TR3, false, true)]
    [DataRow(TRVersion.Game.TR2X, false, true)]
    [DataRow(TRVersion.Game.TR2X, true, false)]
    [DataRow(TRVersion.Game.TR4, false, false)]
    public void WhereAFlipMapTurnsAllRooms_AnyNumberOfARoomStandsForAll(TRVersion.Game game, bool useGroups, bool turnsAll)
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create(game);
        level.Level.Settings.TrxUseAlternateGroups = useGroups;
        RoomBuilder west = level.Builder.AddFlipRoom(level.West.Room, 1), east = level.Builder.AddFlipRoom(level.East.Room, 2);
        west.Walls(new RectangleInt2(5, 1, 5, 3));
        east.Walls(new RectangleInt2(4, 1, 4, 3));
        AddFlip(west, 3, 3, TriggerTargetType.FlipOff, 1);

        Walkthrough found = Walk(rig, level, new WalkthroughOptions { FlipMapsOn = [1] });

        RoomId atStart = rig.Ids.GetId(turnsAll ? east.Room : level.East.Room);
        CollectionAssert.AreEquivalent(new[] { rig.Ids.GetId(west.Room), atStart }, found.Rooms.Select(static room => room.Id).ToArray());
        Assert.AreEqual(1, found.Rooms.Single(room => room.Id == atStart).Step, "The trigger turned the wall away.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    public void ANumberThatNoRoomHasHasNoEffect(TRVersion.Game game)
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create(game);
        level.Builder.AddFlipRoom(level.West.Room, 1);
        level.West.Walls(new RectangleInt2(5, 1, 5, 3));

        // It needs the code bits that no trigger sets.
        AddFlip(level.West, 3, 3, TriggerTargetType.FlipOn, 5);

        Assert.IsNull(Walk(rig, level, new WalkthroughOptions { FlipMapsOn = [5] }).Rooms.Single(room => room.Id == rig.Ids.GetId(level.East.Room)).Step);
    }

    [TestMethod]
    [DataRow("off", true)]
    [DataRow("on", true)]
    [DataRow("all walls", true)]
    [DataRow("all walls beside a warning", true)]
    [DataRow("off", false)]
    [DataRow("on", false)]
    [DataRow("all walls", false)]
    [DataRow("all walls beside a warning", false)]
    public void ARoomThatTurnsIsDoubtfulWhenAPushedBlockMayLeadThere(string what, bool hasBlock)
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        level.West.Walls(new RectangleInt2(5, 1, 5, 3));
        RoomBuilder flipped = level.Builder.AddFlipRoom(level.East.Room, 1);
        flipped.Floor(new RectangleInt2(4, 2, 4, 2), 256);

        if (hasBlock)
            level.Add("PUSHABLE_OBJECT1", level.West, 3, 1);

        // The trigger lies behind the wall as well.
        if (what.StartsWith("all walls", StringComparison.Ordinal))
        {
            level.East.Walls(new RectangleInt2(1, 1, 6, 3));
            AddFlip(level.West, 6, 2, TriggerTargetType.FlipMap, 1);
        }

        if (what.EndsWith("warning", StringComparison.Ordinal))
            level.Add("KEY_ITEM1", level.West, 6, 3);

        Walkthrough found = Walk(rig, level, new WalkthroughOptions { FlipMapsOn = what == "on" ? [1] : [] });
        WalkthroughRoom room = found.Rooms.Single(room => room.Id == rig.Ids.GetId(what == "on" ? flipped.Room : level.East.Room));

        Assert.AreEqual((0, true, hasBlock), (room.ReachedCount, room.IsJoined, room.IsDoubtful));
        Assert.IsFalse(found.Rooms.Single(room => room.Id == rig.Ids.GetId(level.West.Room)).IsDoubtful);
        Assert.IsTrue(found.Places.All(place => place.Place.Room == rig.Ids.GetId(level.West.Room)), "The second play adds no places.");
    }

    [TestMethod]
    public void ALinkCanNameEitherVersionOfARoom()
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        level.AddDoor();
        RoomBuilder flipped = level.Builder.AddFlipRoom(level.West.Room, 3);
        level.West.Walls(new RectangleInt2(4, 1, 4, 1));

        foreach (Room named in new[] { level.West.Room, flipped.Room })
        {
            var link = new WalkthroughLink(rig.Place(named, 4, 1), rig.Place(level.East.Room, 5, 1));

            Assert.AreEqual(0, Walk(rig, level, new WalkthroughOptions { FlipMapsOn = [3], Links = [link] }).Rooms.Single(room => room.Id == rig.Ids.GetId(level.East.Room)).Step, named.Name);
        }

        // In the base room the wall is there.
        WalkthroughOptions off = new() { Links = [new WalkthroughLink(rig.Place(level.West.Room, 4, 1), rig.Place(level.East.Room, 5, 1))] };
        Assert.AreEqual("InWall", rig.WaitFor(rig.Lara.WalkThroughAsync(off)).Reason);
    }

    [TestMethod]
    public void ObjectsOfAFlipRoomAreListedOnceItsFlipMapComesOn_AndItsSecretsAlways()
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        RoomBuilder flipped = level.Builder.AddFlipRoom(level.East.Room, 1);
        level.Add("KEY_ITEM1", flipped, 3, 3);
        level.Add("KEY_HOLE1", flipped, 4, 3);
        level.Add("DOOR_TYPE1", flipped, 6, 2, 270.0f);
        TwoRooms.AddTrigger(flipped, 4, 2, TriggerType.Trigger, TriggerTargetType.Secret, new TriggerParameterUshort(1));
        Assert.AreEqual((0, 0, 0, 1), Count());

        AddFlip(level.West, 3, 3, TriggerTargetType.FlipMap, 1);
        Assert.AreEqual((1, 1, 1, 1), Count());

        (int, int, int, int) Count()
        {
            Walkthrough found = Walk(rig, level);

            return (found.Items.Count, found.Locks.Count, found.Doors.Count, found.Secrets.Count);
        }
    }

    [TestMethod]
    public void AnItemOnABridgeHasTheHeightOfThePlace()
    {
        using var rig = new WaysRig();
        TwoRooms level = TwoRooms.Create();
        AddBridge(level, level.West, 4, 3);
        level.Add("SMALLMEDI_ITEM", level.West, 4, 3).Position += new Vector3(0, BridgeHeight, 0);
        level.Add("BIGMEDI_ITEM", level.West, 4, 3);
        level.Add("FLARE_INV_ITEM", level.West, 5, 3);

        Walkthrough found = Walk(rig, level);

        LevelPlace floor = rig.Place(level.West.Room, 4, 3);
        CollectionAssert.AreEquivalent(new[] { floor with { Height = BridgeHeight }, floor, floor with { X = 5 } }, found.Items.Select(static item => item.Place).ToArray());
        Assert.IsTrue(found.Places.Contains(new ReachedPlace(floor with { Height = BridgeHeight }, 0)), "It is the place where she stands.");
    }

    private static Walkthrough Walk(WaysRig rig, TwoRooms level, WalkthroughOptions? options = null)
    {
        rig.Sessions.Open(level.Builder.Build());
        WalkthroughOutcome outcome = rig.WaitFor(rig.Lara.WalkThroughAsync(options));
        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);

        return outcome.Walkthrough!;
    }

    // Both rooms turn, with walls, bridges and triggers anywhere.
    private static (TwoRooms Level, Dictionary<RoomId, RoomId> BaseRooms) CreateRandom(WaysRig rig, int seed)
    {
        var random = new Random(seed);
        TwoRooms level = TwoRooms.Create();
        RoomBuilder[] rooms = [level.West, level.East, level.Builder.AddFlipRoom(level.West.Room, 1), level.Builder.AddFlipRoom(level.East.Room, 2)];

        foreach (RoomBuilder room in rooms)
        {
            int x = random.Next(3, 6);

            if (random.Next(2) == 0)
                room.Walls(new RectangleInt2(x, 1, x, random.Next(1, 4)));

            if (random.Next(2) == 0)
                room.Floor(new RectangleInt2(random.Next(3, 6), 1, 6, 2), random.Next(-3, 3) * 256);

            for (int i = 0; i < 2; i++)
            {
                TriggerTargetType target = random.Next(3) == 0 ? TriggerTargetType.FlipOff : TriggerTargetType.FlipMap;
                AddFlip(room, random.Next(1, 7), random.Next(1, 4), target, random.Next(1, 3));
            }

            AddBridge(level, room, random.Next(1, 7), random.Next(1, 4));
        }

        return (level, new Dictionary<RoomId, RoomId> { [rig.Ids.GetId(rooms[2].Room)] = rig.Ids.GetId(rooms[0].Room), [rig.Ids.GetId(rooms[3].Room)] = rig.Ids.GetId(rooms[1].Room) });
    }

    private static TriggerInstance AddFlip(RoomBuilder room, int x, int z, TriggerTargetType target, int flipMap)
        => TwoRooms.AddTrigger(room, x, z, TriggerType.Trigger, target, new TriggerParameterUshort((ushort)flipMap));

    private static void AddBridge(TwoRooms level, RoomBuilder room, int x, int z)
    {
        MoveableInstance bridge = level.Add("BRIDGE_FLAT", room, x, z);
        bridge.Position = bridge.Position with { Y = BridgeHeight };
    }
}
