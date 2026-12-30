using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Diagnostics;
using System.Numerics;
using TestSupport;
using TombEditor.LevelProblems;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.LevelProblems;

/// <summary>The real checks read a level while it is really changed, again and again and at any moment: nothing breaks, no run over a changed level is believed, and a run that nobody disturbs finds what it always does.</summary>
[TestClass]
public sealed class LevelCheckStressTests
{
    private const int Rounds = 40;

    [TestMethod]
    public async Task RealEditsWhileTheRealChecksRead_NeverGiveAFindingOfAChangedLevel()
    {
        using var dedicated = new DedicatedThreadDispatcher("LevelCheckStressTests");
        IUiDispatcher thread = dedicated;
        using var rig = await thread.InvokeAsync(() => new LevelProblemsRig(services => services.AddSingleton(thread)));
        Level level = PlayableLevel.Build(3, penned: true);
        await thread.InvokeAsync(() => rig.Open(level));

        // With the same number, the same edits come in the same order. When they come differs from run to run.
        var random = new Random(4711);
        var edits = new Edits(level, random);
        TimeSpan whole = await TimeOf(rig.Problems);
        int stopped = 0;

        for (int round = 0; round < Rounds; round++)
        {
            Task<LevelCheckEnd> run = rig.Problems.CheckAsync();
            WaitFor(random.NextDouble() * whole);

            bool wasOver = await thread.InvokeAsync(() =>
            {
                bool isOver = rig.Problems.Running is null;
                edits.Make();

                // The message comes when the edit is made, and the checks read on in between.
                WaitFor(TimeSpan.FromMilliseconds(random.NextDouble()));
                rig.Document.MarkChanged();

                return isOver;
            });

            LevelCheckEnd end = await run;
            Assert.AreEqual(wasOver ? LevelCheckEnd.Done : LevelCheckEnd.Changed, end, $"Round {round}, after {edits.Last}");
            stopped += wasOver ? 0 : 1;

            if (rig.Problems.Findings is { } findings)
                Assert.IsFalse(findings.Any(static finding => finding.Id?.StartsWith("CheckFailed", StringComparison.Ordinal) == true), $"Round {round}: {string.Join('\n', findings.Select(static finding => finding.Message))}");
        }

        Assert.IsTrue(stopped > Rounds / 4, $"Only {stopped} runs were disturbed.");

        // The level is whole: the checks find in the background what they find when nothing else goes on.
        Assert.AreEqual(LevelCheckEnd.Done, await rig.Problems.CheckAsync());
        CollectionAssert.AreEqual(TextsOf(LevelChecks.Run(level)), TextsOf(rig.Problems.Findings!));
    }

    private static async Task<TimeSpan> TimeOf(ILevelProblemList problems)
    {
        TimeSpan shortest = TimeSpan.MaxValue;

        // One run alone may be slowed by whatever else goes on, and then most edits would come after the end of theirs.
        for (int run = 0; run < 3; run++)
        {
            var watch = Stopwatch.StartNew();
            Assert.AreEqual(LevelCheckEnd.Done, await problems.CheckAsync());
            shortest = watch.Elapsed < shortest ? watch.Elapsed : shortest;
        }

        return shortest;
    }

    // A sleep is too long for the short ones.
    private static void WaitFor(TimeSpan time)
    {
        var watch = Stopwatch.StartNew();

        while (watch.Elapsed < time)
            Thread.Yield();
    }

    private static string[] TextsOf(IReadOnlyList<LevelFinding> findings)
        => [.. findings.Select(static finding => $"{finding.Severity} {finding.Room} {finding.Sector} {finding.Message}")];

    // Changes of every kind of thing that the checks go through: sectors, geometry, objects, triggers, portals, the size of a room, and the rooms themselves.
    private sealed class Edits(Level level, Random random)
    {
        public string Last { get; private set; } = "nothing";

        public void Make()
        {
            Action[] all = [Heights, Walls, Geometry, AddObject, RemoveObject, AddTrigger, RemoveTrigger, Portals, Size, AddRoom, RemoveRoom, Flip, Wads];
            Action edit = all[random.Next(all.Length)];

            Last = edit.Method.Name;
            edit();
        }

        private void Heights()
        {
            Room room = Any();
            new RoomBuilder(level, room).Floor(Area(room), 256 * random.Next(-8, 9));
            room.Rebuild(relight: false);
        }

        private void Walls()
        {
            Room room = Any();
            new RoomBuilder(level, room).Walls(Area(room));
            room.Rebuild(relight: false);
        }

        private void Geometry()
            => Any().Rebuild(relight: true);

        private void AddObject()
        {
            Room room = Any();

            foreach (string name in new[] { "SMALLMEDI_ITEM", "DOOR_TYPE1", "BAT", "KEY_ITEM1" })
                _ = PlayableLevel.Place(new RoomBuilder(level, room), name, random.Next(1, room.NumXSectors - 1), random.Next(1, room.NumZSectors - 1));
        }

        private void RemoveObject()
        {
            Room room = Any();

            if (room.Objects.OfType<MoveableInstance>().LastOrDefault(static moveable => moveable.WadObjectId != TombLib.Wad.WadMoveableId.Lara) is not { } moveable)
                return;

            level.DeleteTriggersForObject(moveable);
            room.RemoveObject(level, moveable);
        }

        private void AddTrigger()
        {
            Room room = Any();
            RectangleInt2 area = Area(room);
            room.AddObject(level, new TriggerInstance(area) { TargetType = TriggerTargetType.Secret, Target = new TriggerParameterUshort((ushort)random.Next(8)) });
        }

        private void RemoveTrigger()
        {
            Room room = Any();

            if (room.Triggers.FirstOrDefault() is { } trigger)
                room.RemoveObject(level, trigger);
        }

        // The way between two rooms goes, and comes back.
        private void Portals()
        {
            Room room = Any();

            if (room.Portals.FirstOrDefault() is not { } portal)
                return;

            var again = new PortalInstance(portal.Area, portal.Direction, portal.AdjoiningRoom);
            room.RemoveObject(level, portal);
            Thread.Yield();
            room.AddObject(level, again);
        }

        private void Size()
        {
            Room room = Any(static room => !room.Portals.Any() && !room.Alternated);
            RoomArea.Resize(room, level, new RectangleInt2(0, 0, random.Next(5, 20), random.Next(5, 20)));
            room.Rebuild(relight: false);
        }

        private void AddRoom()
        {
            var room = new Room(level, random.Next(5, 20), random.Next(5, 20), Vector3.One, "New") { Position = new VectorInt3(random.Next(200, 400), 0, random.Next(200, 400)) };
            level.AssignRoomToFree(room);
            room.Rebuild(relight: false);
        }

        private void RemoveRoom()
        {
            if (level.ExistingRooms.Count > 11)
                level.DeleteRoom(Any(static room => !room.Portals.Any()));
        }

        private void Flip()
        {
            Room room = Any(static room => !room.Portals.Any() && !room.Alternated);
            Room flipped = RoomCopy.Create(room, level, static instance => instance.CopyToAlternateRooms);
            level.AssignRoomToFree(flipped);
            (room.AlternateGroup, room.AlternateRoom, flipped.AlternateGroup, flipped.AlternateBaseRoom) = (1, flipped, 1, room);
            (flipped.AlternateBaseRoom, flipped.AlternateGroup, room.AlternateRoom, room.AlternateGroup) = (null, -1, null, -1);
        }

        private void Wads()
        {
            ReferencedWad wad = level.Settings.Wads[^1];
            level.Settings.Wads.Remove(wad);
            level.Settings.Wads.Add(wad);
        }

        private Room Any()
            => level.ExistingRooms[random.Next(level.ExistingRooms.Count)];

        // A room for the edits that the rooms of the level are too joined for.
        private Room Any(Func<Room, bool> fits)
        {
            if (level.ExistingRooms.LastOrDefault(fits) is { } room)
                return room;

            AddRoom();

            return level.ExistingRooms.Last(fits);
        }

        private RectangleInt2 Area(Room room)
        {
            int x = random.Next(1, room.NumXSectors - 1);
            int z = random.Next(1, room.NumZSectors - 1);

            return new RectangleInt2(x, z, Math.Min(x + random.Next(3), room.NumXSectors - 2), Math.Min(z + random.Next(3), room.NumZSectors - 2));
        }
    }
}
