using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombLib.Extensions;
using TombLib.LevelData;
using static TombEditor.Tests.ExtensionHosting.RoomEditRig;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// Changes of several kinds in one edit. Each test uses one level again and again, which every undo has to give back as it was.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EditCombinationsTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ChangesThatMeet_GoBackAndForthAsOne(TRVersion.Game version)
    {
        using RoomEditRig rig = Open(version);
        RoomId hall = rig.IdOf(rig.Hall);
        RoomId next = rig.IdOf(rig.Next);
        string before = Show(rig);
        var smaller = new ResizeRoom(hall, new SectorArea(0, 0, 10, 10)) { WithPortals = true, WithTriggers = true };
        var settings = new ChangeRoom(next) { IsLocked = true, Tags = ["mine"], Settings = new RoomSettings { AmbientLight = new Vector3(0.5f) } };

        // An object can be outside of its room, and the undo holds the rooms beside a changed one too.
        Assert.IsTrue(AreTaken(rig, before, smaller, new DeleteObject(rig.IdOf(rig.Base.Tree))), "deleted outside");
        Assert.IsTrue(AreTaken(rig, before, smaller, new AddObject(LevelObjectKind.Light, hall, From(rig.Hall, 12, 300, 12))), "added outside");
        Assert.IsTrue(AreTaken(rig, before, new ResizeRoom(hall, new SectorArea(0, 0, 20, 21)), settings), "settings beside");
        Assert.IsTrue(AreTaken(rig, before, new MoveRoom(hall, From(rig.Hall, 0, 0, -1)) { WithPortals = true }, settings), "settings behind a portal that goes");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 1)]
    [DataRow(TRVersion.Game.TombEngine, 2)]
    public void ChangesOfAnyKinds_GoBackAndForthAsOne(TRVersion.Game version, int seed)
    {
        using RoomEditRig rig = Open(version);
        var random = new Random(seed);
        string before = Show(rig);
        int taken = 0;

        for (int i = 0; i < 25; i++)
        {
            LevelChange[] changes = MakeChanges(rig);

            random.Shuffle(changes);
            taken += AreTaken(rig, before, changes[..4]) ? 1 : 0;
        }

        Assert.IsTrue(taken >= 8, $"Only {taken} edits were possible.");
    }

    [TestMethod]
    public void AListenerThatFails_LeavesNothingOfTheEdit()
    {
        using RoomEditRig rig = Open(TRVersion.Game.TR4);
        string before = Show(rig);
        int left = 0;

        Listen<ObjectChangedMessage>();
        Listen<RoomGeometryChangedMessage>();
        Listen<RoomListChangedMessage>();
        Listen<RoomPositionChangedMessage>();
        Listen<RoomPropertiesChangedMessage>();
        Listen<RoomSectorPropertiesChangedMessage>();

        for (int kind = 0; kind < MakeChanges(rig).Length; kind++)
        {
            // It fails at the first message, then at the second one and so on, until the edit has no more of them.
            for (int failing = 1; ; failing++)
            {
                LevelChange change = MakeChanges(rig)[kind];

                left = failing;

                LevelEditOutcome outcome = rig.Apply(change);

                if (left > 0)
                {
                    Assert.AreEqual(LevelEditOutcomeKind.Applied, outcome.Kind, $"{change} {outcome.Reason}");
                    left = 0;
                    rig.Undo.Undo();
                    break;
                }

                Assert.AreEqual((LevelEditOutcomeKind.Refused, "The change failed: The view is broken."), (outcome.Kind, outcome.Reason), change.ToString());
                SectorEditRig.AssertSame(before, Show(rig), $"{change}, message {failing}");
                Assert.IsFalse(rig.Undo.UndoPossible);
            }
        }

        void Listen<TMessage>() where TMessage : class
            => rig.Base.Services.GetRequiredService<IMessenger>().Register<TMessage>(this, (_, _) =>
            {
                if (--left == 0)
                    throw new InvalidOperationException("The view is broken.");
            });
    }

    private static RoomEditRig Open(TRVersion.Game version)
    {
        var rig = new RoomEditRig(version);

        rig.Base.Tree.Position = new Vector3(15.5f, 0, 15.5f) * SectorSize;

        return rig;
    }

    // The faces of a room can be those of its last build, which is not always after the last change beside it.
    private static string Show(RoomEditRig rig)
    {
        rig.Sectors.Rebuild();
        return rig.Show();
    }

    // Answers whether the edit was possible. What it does goes and comes as one step, and a refused one does nothing.
    private static bool AreTaken(RoomEditRig rig, string before, params LevelChange[] changes)
    {
        string edit = string.Join(Environment.NewLine, changes.AsEnumerable());
        LevelEditOutcome outcome = rig.Apply(changes);

        if (outcome.Kind == LevelEditOutcomeKind.Refused)
        {
            Assert.IsNotNull(outcome.RefusedChange, $"{edit}: {outcome.Reason}");
            SectorEditRig.AssertSame(before, Show(rig), "refused: " + edit);
            return false;
        }

        string after = Show(rig);

        Assert.AreEqual(Describe(rig.Level), rig.SaveAndLoad(), "loaded: " + edit);

        for (int i = 0; i < 2; i++)
        {
            rig.Undo.Undo();
            SectorEditRig.AssertSame(before, Show(rig), "undone: " + edit);
            Assert.IsFalse(rig.Undo.UndoPossible, edit);

            if (i == 0)
            {
                rig.Undo.Redo();
                SectorEditRig.AssertSame(after, Show(rig), "done again: " + edit);
            }
        }

        return true;
    }

    // One change of each kind, each possible by itself.
    private static LevelChange[] MakeChanges(RoomEditRig rig)
    {
        RoomId hall = rig.IdOf(rig.Hall);
        RoomId next = rig.IdOf(rig.Next);
        RoomId attic = rig.IdOf(rig.Attic);
        RoomId cellar = rig.IdOf(rig.Cellar);
        var toBear = new LevelTrigger { Target = rig.IdOf(rig.Bear) };

        return
        [
            new AddRoom(From(rig.Hall, -4, 0, 0), 6, 6, 2048),
            new CopyRoom(attic) { Position = From(rig.Attic, 0, 0, 20) },
            new AddFlipRoom(hall, 5),
            new ResizeRoom(hall, new SectorArea(0, 0, 10, 10)) { WithPortals = true, WithTriggers = true },
            new ResizeRoom(attic, new SectorArea(0, 0, 8, 8)) { WithPortals = true, WithTriggers = true },
            new MoveRoom(cellar, From(rig.Cellar, 0, -512, 1)),
            new DeleteFlipRoom(attic) { WithTriggers = true },
            new DeleteRoom(rig.IdOf(rig.Loft)) { WithPortals = true, WithTriggers = true },
            new AddPortal(hall, PortalSide.Floor, new SectorArea(8, 8, 1, 1), cellar),
            new ChangePortal(rig.IdOf(rig.Door)) { Opacity = LevelPortalOpacity.TraversableFaces },
            new DeletePortal(rig.IdOf(rig.Ladder)),
            new ChangeRoom(next) { IsLocked = true, Tags = ["mine"], Name = "Mine", Settings = new RoomSettings { AmbientLight = new Vector3(0.5f) } },
            new ChangeRoom(attic) { FlipMap = 7 },
            new ChangeSector(cellar, 3, 3) { Kind = LevelSectorKind.Wall },
            new ChangeSector(next, 3, 3) { Floor = new SurfaceChange { Heights = new CornerHeights(512) }, Flags = LevelSectorFlags.Death },
            new AddObject(LevelObjectKind.Light, hall, From(rig.Hall, 12, 300, 12)),
            new DeleteObject(rig.IdOf(rig.Base.Tree)),
            new DeleteObject(rig.IdOf(rig.Bear)),
            new AddTrigger(next, new SectorArea(1, 1, 2, 2), toBear),
            new ChangeTrigger(rig.IdOf(rig.ToWolf)) { Area = new SectorArea(2, 5, 1, 1), Values = toBear },
            new DeleteTrigger(rig.IdOf(rig.ToBear))
        ];
    }
}
