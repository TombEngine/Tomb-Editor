using System.Numerics;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.LevelProblems;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Wad;
using AddedFinding = TombEditor.Extensions.LevelFinding;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The level checks that extensions add: they run after those of the program, away from the UI thread, and one that throws, finds nonsense or never ends does not harm the others.
/// </summary>
[TestClass]
public sealed class ExtensionCheckTests
{
    [TestMethod]
    public void ACheckRunsAfterThoseOfTheProgram_WithItsNameAndItsProgress_AndNotOnTheUiThread()
    {
        var program = new HeldChecks("program");
        using var rig = new LevelChecksRig(before: program);
        using var goOn = new ManualResetEventSlim();
        int? thread = null;

        rig.Second.Add(new LevelCheck("b", "Names", static _ => Find()));
        rig.First.Add(new LevelCheck("z", "Doors", async run =>
        {
            thread = Environment.CurrentManagedThreadId;
            run.Progress.Report(new CommandProgress("Room\n3", 0.5));
            await Task.Run(goOn.Wait, run.CancellationToken);

            return [];
        })
        { Description = "Looks at the doors." });

        CollectionAssert.AreEqual(new[] { "program", "test.first/z", "test.second/b" }, rig.Problems.Checks.Select(static check => check.Id).ToArray());
        Assert.AreEqual(("First: Doors", "Looks at the doors.", "test.first"), (rig.Problems.Checks[1].Name.ToString(), rig.Problems.Checks[1].Description?.ToString(), rig.Problems.Checks[1].Extension));

        Task<LevelCheckEnd> run = rig.Problems.CheckAsync();
        Assert.IsNull(thread);
        program.Last.Find("a");
        rig.PumpUntil(() => rig.Problems.Running is { Number: 2, Progress: not null });
        Assert.AreEqual(("test.first/z", 3, "Room 3 50 %"), (rig.Problems.Running!.Check.Id, rig.Problems.Running.Count, rig.Problems.Running.Progress));
        Assert.AreNotEqual(Environment.CurrentManagedThreadId, thread);

        goOn.Set();
        Assert.AreEqual(LevelCheckEnd.Done, rig.WaitFor(run));
        Assert.AreEqual(2, rig.Problems.Findings!.Count, "One of the program and one of the other extension.");
        Assert.IsNull(rig.Problems.Checks[2].Description);
    }

    [TestMethod]
    public void AFindingNamesRoomsSectorsAndObjects_AndAnExtensionReadsTheSameBack()
    {
        using var rig = new LevelChecksRig();
        var wolf = new MoveableInstance { WadObjectId = new WadMoveableId(35), Position = new Vector3(1536, 0, 2560) };
        rig.Other.AddObject(rig.Room.Level, wolf);
        RoomId room = rig.Ids.GetId(rig.Room), other = rig.Ids.GetId(rig.Other);

        AddedFinding[] given =
        [
            new("door.name", MessageKind.Error, "The {0} door has no name.")
            {
                Suggestion = "Name it.",
                Place = new FindingPlace(room) { Sectors = new SectorArea(2, 3, 2, 1), Text = "Here" },
                OtherPlaces = [new FindingPlace(other) { Object = rig.Ids.GetId(wolf), Sectors = new SectorArea(1, 2, 1, 1), Text = "There" }]
            },
            new("sky", MessageKind.Information, "The level has no sky.")
        ];

        rig.First.Add(new LevelCheck("doors", "Doors", _ => Find(given)));
        Assert.AreEqual(LevelCheckEnd.Done, rig.Check());

        var finding = rig.Problems.Findings![0];
        Assert.AreEqual(("test.first/doors", "test.first/doors/door.name", LevelFindingSeverity.Error), (finding.Check, finding.Id, finding.Severity));
        Assert.AreEqual(("The {0} door has no name.", "Name it."), (finding.Message.ToString(), finding.Suggestion?.ToString()));
        Assert.AreEqual((rig.Room, new VectorInt2(2, 3), new RectangleInt2(2, 3, 3, 3)), (finding.Room, finding.Sector, finding.Area));
        CollectionAssert.AreEqual(new[] { rig.Other }, finding.OtherRooms.ToArray());
        Assert.AreEqual((rig.Other, new VectorInt2(1, 2), wolf), (finding.Places[1].Room, finding.Places[1].Sector, finding.Places[1].Object));
        Assert.IsNull(rig.Problems.Findings[1].Room);

        LevelCheckResult read = rig.WaitFor(rig.Second.ReadResultAsync())!;
        Assert.AreEqual((rig.Info.Revision, false, 2), (read.Revision, read.IsOutdated, read.Items.Count));
        Assert.AreEqual(("test.first/doors", "First: Doors", "test.first"), (read.Items[0].Check, read.Items[0].CheckTitle, read.Items[0].Extension));

        for (int i = 0; i < given.Length; i++)
        {
            Assert.AreEqual(given[i] with { OtherPlaces = [] }, read.Items[i].Finding with { OtherPlaces = [] });
            CollectionAssert.AreEqual(given[i].OtherPlaces.ToArray(), read.Items[i].Finding.OtherPlaces.ToArray());
        }
    }

    [TestMethod]
    [DataRow("throws")]
    [DataRow("throws at once")]
    [DataRow("cancels")]
    [DataRow("no list")]
    [DataRow("no finding")]
    [DataRow("bad code")]
    [DataRow("no text")]
    public void ACheckThatDoesSomethingWrongIsOneWarning_AndTheNextOneRuns(string what)
    {
        using var rig = new LevelChecksRig();

        rig.First.Add(new LevelCheck("bad", "Bad", async _ =>
        {
            await Task.Yield();

            return what switch
            {
                "throws" => throw new InvalidOperationException("Broken."),
                "cancels" => throw new OperationCanceledException("Nobody asked."),
                "no list" => null!,
                "no finding" => [null!],
                "bad code" => [new AddedFinding("No Code", MessageKind.Warning, "Text")],
                _ => [new AddedFinding("code", MessageKind.Warning, " ")]
            };
        }));

        if (what == "throws at once")
            rig.First.Add(new LevelCheck("worse", "Worse", static _ => throw new InvalidOperationException("Broken.")));

        rig.Second.Add(new LevelCheck("good", "Good", static _ => Find()));

        Assert.AreEqual(LevelCheckEnd.Done, rig.Check());
        StringAssert.StartsWith(rig.Found, "CheckFailed.test.first/bad ");
        StringAssert.EndsWith(rig.Found, " test.second/good/code");
        Assert.AreEqual((true, false), (rig.Logs.For("test.first").HasFailure, rig.Logs.For("test.second").HasFailure));
        Assert.AreEqual("test.first/bad", rig.Problems.Findings![0].Check);
    }

    [TestMethod]
    public void ACheckWithoutASignOfLifeIsLeftAlone_AndNotStartedAgainBeforeItHasEnded()
    {
        using var rig = new LevelChecksRig(patience: TimeSpan.FromMilliseconds(100));
        var end = new TaskCompletionSource<IReadOnlyList<AddedFinding>>();
        int starts = 0;
        CancellationToken token = default;

        rig.First.Add(new LevelCheck("deaf", "Deaf", run =>
        {
            starts++;
            token = run.CancellationToken;

            return starts == 1 ? end.Task : Find();
        }));

        rig.Second.Add(new LevelCheck("good", "Good", static _ => Find()));

        Assert.AreEqual(LevelCheckEnd.Done, rig.Check());
        Assert.AreEqual("CheckFailed.test.first/deaf test.second/good/code", rig.Found);
        StringAssert.Contains(rig.Problems.Findings![0].Message.ToString(), "It did not end");
        rig.PumpUntil(() => token.IsCancellationRequested);

        Assert.AreEqual(LevelCheckEnd.Done, rig.Check());
        Assert.AreEqual(1, starts);
        StringAssert.Contains(rig.Problems.Findings![0].Message.ToString(), "still busy");

        end.SetResult([]);
        Assert.AreEqual(LevelCheckEnd.Done, rig.Check());
        Assert.AreEqual(2, starts);
        Assert.AreEqual("test.first/deaf/code test.second/good/code", rig.Found);
    }

    [TestMethod]
    public void ACheckThatTellsItsProgressCanTakeLongerThanThePatience()
    {
        using var rig = new LevelChecksRig(patience: TimeSpan.FromSeconds(1));

        rig.First.Add(new LevelCheck("slow", "Slow", async run =>
        {
            for (int i = 0; i < 15; i++)
            {
                run.Progress.Report(new CommandProgress(null, double.NaN));
                await Task.Delay(100, run.CancellationToken);
            }

            return [];
        }));

        Assert.AreEqual(LevelCheckEnd.Done, rig.Check());
        Assert.AreEqual(string.Empty, rig.Found);
    }

    [TestMethod]
    [DataRow(LevelCheckEnd.Stopped)]
    [DataRow(LevelCheckEnd.Changed)]
    [DataRow(LevelCheckEnd.NothingOpen)]
    public void AStopEndsTheRunAtOnce_AndWhatTheCheckStillFindsGoesNowhere(LevelCheckEnd end)
    {
        using var rig = new LevelChecksRig();
        var found = new TaskCompletionSource<IReadOnlyList<AddedFinding>>();
        CancellationToken token = default;
        rig.First.Add(new LevelCheck("slow", "Slow", run =>
        {
            token = run.CancellationToken;

            return found.Task;
        }));

        Task<LevelCheckEnd> run = rig.Problems.CheckAsync();
        rig.PumpUntil(() => token.CanBeCanceled);

        if (end is LevelCheckEnd.Stopped)
            rig.Problems.Stop();
        else if (end is LevelCheckEnd.Changed)
            rig.Document.MarkChanged();
        else
            rig.Open(Level.CreateSimpleLevel());

        Assert.AreEqual(end, rig.WaitFor(run));
        rig.PumpUntil(() => token.IsCancellationRequested);

        found.SetResult([new AddedFinding("late", MessageKind.Error, "Late.")]);
        rig.Pump();
        Assert.IsNull(rig.Problems.Findings);
        Assert.IsFalse(rig.Logs.For("test.first").HasFailure, "A check that was stopped did nothing wrong.");
        Assert.IsNull(rig.WaitFor(rig.First.ReadResultAsync()));

        // The checks belong to the program, and the next level has them too.
        Assert.AreEqual(LevelCheckEnd.Done, rig.Check());
        Assert.AreEqual("test.first/slow/late", rig.Found);
    }

    [TestMethod]
    public void APlaceThatTheLevelDoesNotHaveIsLeftOut()
    {
        using var rig = new LevelChecksRig();
        RoomId room = rig.Ids.GetId(rig.Room);

        rig.First.Add(new LevelCheck("places", "Places", _ => Find(
            At(new FindingPlace(new RoomId(12345))),
            At(new FindingPlace(room) { Object = new ObjectId(12345), Sectors = new SectorArea(1, 1, 1, 1) }),
            At(new FindingPlace(room) { Sectors = new SectorArea(int.MaxValue, 0, int.MaxValue, 1) }),
            At(new FindingPlace(room) { Sectors = new SectorArea(rig.Room.NumXSectors, 0, 1, 1) }),
            At(new FindingPlace(room) { Sectors = new SectorArea(-1, 0, 2, 1) }),
            At(new FindingPlace(new RoomId(12345))) with { OtherPlaces = [FindingPlace.Of(room, 2, 2)] })));

        Assert.AreEqual(LevelCheckEnd.Done, rig.Check());
        var findings = rig.Problems.Findings!;
        Assert.AreEqual(6, findings.Count);
        Assert.IsNull(findings[0].Room);
        Assert.AreEqual((rig.Room, new VectorInt2(1, 1), null), (findings[1].Room, findings[1].Sector, findings[1].Object));

        for (int i = 2; i < 5; i++)
            Assert.AreEqual((rig.Room, null, null), (findings[i].Room, findings[i].Sector, findings[i].Area));

        Assert.AreEqual((rig.Room, new VectorInt2(2, 2), 0), (findings[5].Room, findings[5].Sector, findings[5].Places.Count));

        static AddedFinding At(FindingPlace place)
            => new("code", MessageKind.Warning, "Text") { Place = place };
    }

    [TestMethod]
    public void MoreFindingsThanTheListTakesAreCounted()
    {
        using var rig = new LevelChecksRig();
        rig.First.Add(new LevelCheck("many", "Many", static _ => Find([.. Enumerable.Repeat(new AddedFinding("code", MessageKind.Warning, new string('a', 5000)), 1007)])));

        Assert.AreEqual(LevelCheckEnd.Done, rig.Check());
        Assert.AreEqual(1001, rig.Problems.Findings!.Count);
        Assert.IsTrue(rig.Problems.Findings[0].Message.ToString().Length <= 300);
        Assert.AreEqual(("Added.More.test.first/many", "This check found 7 more problems, which are not in the list."), (rig.Problems.Findings[1000].Id, rig.Problems.Findings[1000].Message.ToString()));
    }

    [TestMethod]
    public void ACheckReadsTheLevel_AndIsMarkedAsWorkThatChangesNothing()
    {
        using var rig = new LevelChecksRig();
        bool? isReadOnly = null;

        rig.First.Add(new LevelCheck("rooms", "Rooms", async run =>
        {
            isReadOnly = rig.Runs.Current?.IsReadOnly;
            LevelContent content = (await ((IOpenLevel)rig.Info).ReadAsync(run.CancellationToken))!;

            return [.. content.Rooms.Select(static room => new AddedFinding("room", MessageKind.Information, room.Name) { Place = new FindingPlace(room.Id) })];
        }));

        // The run belongs to the command of an extension, and the check does not.
        using (rig.Runs.BeginCommand("A command", "test.second"))
            Assert.AreEqual(LevelCheckEnd.Done, rig.Check());

        Assert.AreEqual(true, isReadOnly);
        CollectionAssert.AreEqual(new[] { rig.Room, rig.Other }, rig.Problems.Findings!.Select(static finding => finding.Room).ToArray());
    }

    [TestMethod]
    public void ANameIsTakenOnce_AndHasTheLettersThatALevelCanKeep()
    {
        using var rig = new LevelChecksRig();
        rig.First.Add(new LevelCheck("names", "Names", static _ => Find()));
        rig.Second.Add(new LevelCheck("names", "Names", static _ => Find()));

        foreach (string name in new[] { "names", "", "Names", "a b", "a/b", new string('a', 65) })
            Assert.ThrowsException<ArgumentException>(() => rig.First.Add(new LevelCheck(name, "Title", static _ => Find())), name);

        Assert.ThrowsException<ArgumentException>(() => rig.First.Add(new LevelCheck("title", " ", static _ => Find())));
        Assert.AreEqual(2, rig.Problems.Checks.Count);
    }

    private static Task<IReadOnlyList<AddedFinding>> Find(params AddedFinding[] findings)
        => Task.FromResult<IReadOnlyList<AddedFinding>>(findings.Length > 0 ? findings : [new AddedFinding("code", MessageKind.Warning, "Text")]);
}
