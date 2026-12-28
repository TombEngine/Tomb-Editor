using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombLib;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The undo step of a stroke or of a command that changes sectors again and again: it holds one copy of each room, which brings back what all the copies would.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class RepeatedSectorEditsTests
{
    private const int Click = 256;

    private static readonly FieldInfo s_undoEntries = GetField(typeof(LegacyUndoBridge), "_undoEntries");
    private static readonly FieldInfo s_stepsOfEntry = GetField(typeof(LegacyStepEntry), "_steps");
    private static readonly FieldInfo s_stepsOfStroke = GetField(typeof(HeldUndoStep), "_steps");

    [TestMethod]
    public void ALongStroke_HoldsOneCopyOfEachRoom_AndEscapeBuildsEachOnce()
    {
        using SectorEditRig rig = CreateRig();
        string before = rig.Save();
        var stroke = new GuidedStroke(rig.Base);

        for (int number = 0; number < 60; number++)
            Assert.AreEqual(LevelEditOutcomeKind.Applied, stroke.Apply(Raise(rig, number)).Kind, "An edit whose copy is not needed is a change as well.");

        CollectionAssert.AreEqual(new[] { "Hall Next Attic" }, Describe(GetSteps(stroke)));
        Assert.IsTrue(stroke.Stroke.Step.HasChanges);

        string[] built = Listen(rig, () => stroke.Strokes.Cancel(stroke.Stroke));

        CollectionAssert.AreEqual(new[] { "Hall", "Next", "Attic" }, built);
        Assert.AreEqual(before, rig.Save());
        stroke.End();
        Assert.IsFalse(rig.Base.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ManyEdits_AreUndoneAndDoneAgain_WithOneBuildOfEachRoom(bool isCommand)
    {
        using SectorEditRig rig = CreateRig();
        EditorUndoManager undo = rig.Base.Workspace.Undo;
        string before = rig.Save();

        Work(rig, isCommand, apply =>
        {
            for (int number = 0; number < 60; number++)
                Assert.AreEqual(LevelEditOutcomeKind.Applied, apply([Raise(rig, number)]).Kind);
        });

        string after = rig.Show();

        for (int round = 0; round < 2; round++)
        {
            CollectionAssert.AreEqual(new[] { "Hall Next Attic" }, Describe(GetSteps(undo).Single()));
            CollectionAssert.AreEqual(new[] { "Hall", "Next", "Attic" }, Listen(rig, undo.Undo));
            Assert.AreEqual(before, rig.Save());
            Assert.IsFalse(undo.UndoPossible);
            CollectionAssert.AreEqual(new[] { "Hall", "Next", "Attic" }, Listen(rig, undo.Redo));
            Assert.AreEqual(after, rig.Show());
            Assert.IsFalse(undo.RedoPossible);
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AfterAChangeOfSomethingElse_TheRoomIsCopiedAgain(bool isCommand)
    {
        using SectorEditRig rig = CreateRig();
        RoomId hall = rig.Base.IdOf(rig.Hall);
        string before = rig.Save();

        Work(rig, isCommand, apply =>
        {
            Do(Raise(rig, 0));
            Do(Raise(rig, 3));
            Do(new ChangeRoom(hall) { Name = "Dune" });
            Do(Raise(rig, 1));
            Do(Raise(rig, 6));
            Do(Raise(rig, 9));
            Do(Raise(rig, 4));
            Do(new ChangeObject(rig.Base.IdOf(rig.Base.Memo)) { Text = "Sand" }, Raise(rig, 12));
            Do(Raise(rig, 15), Raise(rig, 7));

            void Do(params LevelChange[] changes)
                => Assert.AreEqual(LevelEditOutcomeKind.Applied, apply(changes).Kind);
        });

        EditorUndoManager undo = rig.Base.Workspace.Undo;
        string after = rig.Show();

        CollectionAssert.AreEqual(new[] { "Dune", "RoomNameUndoInstance", "Next Dune", "EditorUndoRedoBatch", "Dune Next" }, Describe(GetSteps(undo).Single()));
        undo.Undo();
        Assert.AreEqual(before, rig.Save());
        undo.Redo();
        Assert.AreEqual(after, rig.Show());
        undo.Undo();
        Assert.AreEqual(before, rig.Save());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EachOfManyStrokesOrCommands_HoldsItsOwnCopy(bool isCommand)
    {
        using SectorEditRig rig = CreateRig();
        EditorUndoManager undo = rig.Base.Workspace.Undo;
        List<string> levels = [];

        for (int number = 0; number < 8; number++)
        {
            levels.Add(rig.Show());

            Work(rig, isCommand, apply =>
            {
                for (int edit = 0; edit < 10; edit++)
                    apply([Raise(rig, edit * 3)]);
            });
        }

        Assert.AreEqual(8, GetSteps(undo).Count);
        Assert.IsTrue(GetSteps(undo).All(static steps => Describe(steps) is ["Hall"]));

        foreach (string level in levels.AsEnumerable().Reverse())
        {
            undo.Undo();
            Assert.AreEqual(level, rig.Show());
        }
    }

    /// <summary>A build gives a new face the default texture, so the hall may not be built as it was before while the room behind its door is still as it became.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ARoomIsNotBuiltBesideShapesThatWereNeverThere(bool isCancelled)
    {
        using SectorEditRig rig = CreateRig();

        rig.Level.Settings.DefaultTexture = rig.Hall.GetSector(SectorEditRig.Flat).GetFaceTextures().Values.First();
        rig.Rebuild();

        string before = ShowTextures(rig);
        var behind = new ChangeSector(rig.Base.IdOf(rig.Next), SectorEditRig.DoorBehind.X, SectorEditRig.DoorBehind.Y) { Ceiling = new SurfaceChange { Heights = new CornerHeights(SectorEditRig.Height - (4 * Click)) } };

        Work(rig, isCommand: false, apply =>
        {
            foreach (ChangeSector change in new[] { Raise(rig, 0), behind })
                Assert.AreEqual(LevelEditOutcomeKind.Applied, apply([change]).Kind);
        }, isCancelled);

        if (!isCancelled)
        {
            Assert.AreNotEqual(before, ShowTextures(rig));
            rig.Base.Workspace.Undo.Undo();
        }

        Assert.AreEqual(before, ShowTextures(rig));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void RandomEditsOfSeveralRooms_AreTakenBack(bool hasDefaultTexture)
    {
        int applied = 0;

        for (int seed = 0; seed < 60; seed++)
        {
            var random = new Random(seed);
            using SectorEditRig rig = CreateRig();
            EditorUndoManager undo = rig.Base.Workspace.Undo;

            if (hasDefaultTexture)
            {
                rig.Level.Settings.DefaultTexture = rig.Hall.GetSector(SectorEditRig.Flat).GetFaceTextures().Values.First();
                rig.Rebuild();
            }

            for (int round = 0; round < 3; round++)
            {
                string before = rig.Show();
                string message = $"seed {seed}, round {round}";
                bool isCancelled = random.Next(2) == 0;
                bool isCommand = !isCancelled && random.Next(2) == 0;
                int objects = 0;

                Work(rig, isCommand, apply =>
                {
                    // Every room is copied before a build of another one can give it a texture.
                    LevelEditOutcome first = apply([Raise(rig, 0), Raise(rig, 1), Raise(rig, 2)]);

                    Assert.AreEqual(LevelEditOutcomeKind.Applied, first.Kind, first.Reason);

                    for (int count = random.Next(12); count > 0; count--)
                    {
                        if (random.Next(6) == 0)
                            applied += apply([new ChangeObject(rig.Base.IdOf(rig.Base.Memo)) { Text = $"{message}, {++objects}" }]).Kind == LevelEditOutcomeKind.Applied ? 1 : 0;
                        else
                            applied += apply([Change(rig, random)]).Kind == LevelEditOutcomeKind.Applied ? 1 : 0;
                    }
                }, isCancelled);

                if (isCancelled)
                {
                    Assert.AreEqual(before, rig.Show(), message);
                    continue;
                }

                string after = rig.Show();

                Assert.IsTrue(GetSteps(undo)[^1].Count <= (objects * 2) + 1, message);

                undo.Undo();
                Assert.AreEqual(before, rig.Show(), message);
                undo.Redo();
                Assert.AreEqual(after, rig.Show(), message);
            }
        }

        Console.WriteLine($"{applied} edits applied");
        Assert.IsTrue(applied > 400, "The edits did too little to tell anything.");
    }

    // Gets which faces have a texture, also those that no room draws now, which a save leaves out.
    private static string ShowTextures(SectorEditRig rig)
        => string.Join('\n', rig.Level.ExistingRooms.SelectMany(static room => room.Sectors.Cast<Sector>()).Select(static sector => string.Join(' ', sector.GetFaceTextures().Keys.Order())));

    private static SectorEditRig CreateRig()
    {
        var rig = new SectorEditRig();

        rig.Hall.Name = "Hall";

        return rig;
    }

    // Does the work of a stroke or of a command, which ends then.
    private static void Work(SectorEditRig rig, bool isCommand, Action<Func<LevelChange[], LevelEditOutcome>> work, bool isCancelled = false)
    {
        if (isCommand)
        {
            using ExtensionRun run = rig.Base.Services.GetRequiredService<ExtensionRuns>().BeginCommand("Dunes");

            work(rig.Apply);
            return;
        }

        var stroke = new GuidedStroke(rig.Base);

        work(stroke.Apply);

        if (isCancelled)
            stroke.Strokes.Cancel(stroke.Stroke);
        else
            stroke.Strokes.Release(stroke.Stroke);

        stroke.End();
    }

    // Raises a floor of the hall, of the room behind its door and of the attic by turns, higher each time.
    private static ChangeSector Raise(SectorEditRig rig, int number)
    {
        Room room = GetRoom(rig, number);
        int x = number % 3 == 0 ? 9 + (number / 3 % 4) : 2 + (number / 3 % 4);
        int z = number % 3 == 0 ? 12 : 5;

        return new ChangeSector(rig.Base.IdOf(room), x, z) { Floor = new SurfaceChange { Heights = new CornerHeights(room.Sectors[x, z].Floor.XnZp + 32) } };
    }

    private static ChangeSector Change(SectorEditRig rig, Random random)
    {
        Room room = GetRoom(rig, random.Next(3));
        int x = random.Next(4) == 0 ? random.Next(2) * (room.NumXSectors - 1) : random.Next(room.NumXSectors);
        int z = random.Next(room.NumZSectors);
        LevelSector read = rig.Read(room)[x, z];
        var change = new ChangeSector(rig.Base.IdOf(room), x, z);

        if (random.Next(3) > 0)
            change = change with { Floor = new SurfaceChange { Heights = new CornerHeights(random.Next(6) * Click, random.Next(6) * Click, random.Next(6) * Click, random.Next(6) * Click) } };

        if (random.Next(5) == 0 && read.Kind != LevelSectorKind.Border)
            change = change with { Kind = random.Next(2) == 0 ? LevelSectorKind.Wall : LevelSectorKind.Floor };

        if (random.Next(2) == 0)
            change = change with { Textures = [.. read.Faces.Where(_ => random.Next(2) == 0).Select(face => new FaceTexture(face.Face, PickedTexture.FromRectangle(rig.File, random.Next(4) * 32, random.Next(4) * 32, 32, 32)))] };

        return change;
    }

    private static Room GetRoom(SectorEditRig rig, int number)
        => new[] { rig.Hall, rig.Next, rig.Base.Attic }[number % 3];

    // Gets the names of the rooms that the editor hears of as built, in their order.
    private static string[] Listen(SectorEditRig rig, Action action)
    {
        IMessenger messenger = rig.Base.Services.GetRequiredService<IMessenger>();
        var listener = new object();
        List<string> built = [];

        messenger.Register<RoomGeometryChangedMessage>(listener, (_, message) => built.Add(message.Room.Name));
        action();
        messenger.UnregisterAll(listener);

        return [.. built];
    }

    // Gets the rooms that each step has a copy of, or the kinds of what it undoes.
    private static string[] Describe(List<List<UndoRedoInstance>> steps)
        => [.. steps.Select(static step => string.Join(' ', step.SelectMany(static instance => instance switch
        {
            RoomsGeometryUndoInstance rooms => rooms.Copies.Select(static copy => copy.Room!.Name),
            GeometryUndoInstance copy => [copy.Room!.Name],
            _ => [instance.GetType().Name]
        })))];

    private static List<List<UndoRedoInstance>> GetSteps(GuidedStroke stroke)
        => (List<List<UndoRedoInstance>>)s_stepsOfStroke.GetValue(stroke.Stroke.Step)!;

    private static List<List<List<UndoRedoInstance>>> GetSteps(EditorUndoManager undo)
        => [.. ((List<LegacyStepEntry>)s_undoEntries.GetValue(undo.Bridge)!).Select(static entry => (List<List<UndoRedoInstance>>)s_stepsOfEntry.GetValue(entry)!)];

    private static FieldInfo GetField(Type type, string name)
        => type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new AssertFailedException($"{type.Name} has no field {name}.");
}
