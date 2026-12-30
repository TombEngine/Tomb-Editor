using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad;
using TombLib.Wad.Openings;

namespace TombLib.Data.Tests.Wad;

/// <summary>How the leaves of doors and trapdoors are found from the opening animation: the hinge, the way that they move, and nothing when it is not certain.</summary>
[TestClass]
public sealed class OpeningFinderTests
{
    private const uint Slot = 322;
    private const float Tolerance = 1.0f;

    [TestMethod]
    [DataRow(false, 90.0f)]
    [DataRow(false, -90.0f)]
    [DataRow(false, 170.0f)]
    [DataRow(true, 90.0f)]
    [DataRow(true, -75.0f)]
    public void AHingedDoor_HasItsHingeAtTheSideThatStays_WhicheverWayItOpens(bool onRight, float degrees)
    {
        var leaf = Find(OpeningModel.CreateHinged(Slot, onRight, degrees)).Single();
        float side = onRight ? 512.0f : -512.0f;

        AssertHinge(leaf, new Vector3(side, 0, 480), new Vector3(side, 1024, 480), new Vector3(-MathF.Sign(side), 0, 0), 32.0f);
        Assert.IsNull(leaf.Direction);
        AssertNear(OpeningModel.Leaf.Minimum, leaf.Closed.Minimum);
        AssertNear(OpeningModel.Leaf.Maximum, leaf.Closed.Maximum);
    }

    [TestMethod]
    public void ADoubleDoor_HasAHingeForEachLeaf()
    {
        var leaves = Find(OpeningModel.CreateDouble(Slot)).OrderBy(static leaf => leaf.Closed.Minimum.X).ToArray();

        Assert.AreEqual(2, leaves.Length);
        AssertHinge(leaves[0], new Vector3(-512, 0, 480), new Vector3(-512, 1024, 480), Vector3.UnitX, 32.0f);
        AssertHinge(leaves[1], new Vector3(512, 0, 480), new Vector3(512, 1024, 480), -Vector3.UnitX, 32.0f);
    }

    [TestMethod]
    public void ATrapdoor_HasItsHingeAcross()
        => AssertHinge(Find(OpeningModel.CreateTrapdoor(Slot)).Single(), new Vector3(-512, -16, 512), new Vector3(512, -16, 512), -Vector3.UnitZ, 16.0f);

    [TestMethod]
    [DataRow(0.0f, 1000.0f, 0.0f)]
    [DataRow(0.0f, -1000.0f, 0.0f)]
    [DataRow(900.0f, 0.0f, 0.0f)]
    [DataRow(0.0f, 0.0f, -300.0f)]
    public void ASlidingDoor_MovesTheWayOfItsAnimation(float x, float y, float z)
    {
        var shift = new Vector3(x, y, z);
        var leaf = Find(OpeningModel.CreateSliding(Slot, shift)).Single();

        Assert.IsNull(leaf.Hinge);
        AssertNear(Vector3.Normalize(shift), leaf.Direction!.Value, 0.001f);
    }

    [TestMethod]
    public void ALeafThatStandsAskewInTheModel_HasItsHingeAtItsOwnEdge()
    {
        // The closed pose turns the leaf by 45 degrees about its joint, and it opens by another 90.
        var part = new OpeningPart(OpeningModel.Leaf, new Vector3(-512, 0, 480), [new Vector3(0, 45, 0), new Vector3(0, 90, 0), new Vector3(0, 135, 0)]);
        var leaf = Find(OpeningModel.Create(Slot, [part])).Single();
        float half = MathF.Sqrt(0.5f);

        AssertHinge(leaf, new Vector3(-512, 0, 480), new Vector3(-512, 1024, 480), new Vector3(half, 0, -half), 32.0f);
    }

    [TestMethod]
    [DataRow(0.25f)]
    [DataRow(4.0f)]
    public void ASmallOrALargeModel_HasTheSameAnswer(float scale)
    {
        var part = new OpeningPart(new BoundingBox(OpeningModel.Leaf.Minimum * scale, OpeningModel.Leaf.Maximum * scale), new Vector3(-512, 0, 480) * scale, OpeningModel.TurnTo(new Vector3(0, 90, 0)));

        AssertHinge(Find(OpeningModel.Create(Slot, [part])).Single(), new Vector3(-512, 0, 480) * scale, new Vector3(-512, 1024, 480) * scale, Vector3.UnitX, 32.0f * scale);
    }

    [TestMethod]
    public void WhatIsFixedToALeaf_BelongsToIt_AndWhatStandsStillDoesNot()
    {
        var handle = new OpeningPart(new BoundingBox(new Vector3(400, 480, 512), new Vector3(440, 520, 600)), new Vector3(400, 500, 512), OpeningModel.TurnTo(Vector3.Zero), OnPartBefore: true);
        var frame = new OpeningPart(new BoundingBox(new Vector3(-600, 0, 400), new Vector3(-512, 1200, 560)), new Vector3(-512, 0, 480), OpeningModel.TurnTo(Vector3.Zero));
        var door = new OpeningPart(OpeningModel.Leaf, new Vector3(-512, 0, 480), OpeningModel.TurnTo(new Vector3(0, 90, 0)));
        var leaf = Find(OpeningModel.Create(Slot, [door, handle, frame])).Single();

        AssertHinge(leaf, new Vector3(-512, 0, 480), new Vector3(-512, 1024, 480), Vector3.UnitX, 32.0f);
        Assert.AreEqual(600.0f, leaf.Closed.Maximum.Z, Tolerance);
    }

    [TestMethod]
    public void ALeafThatTremblesABit_StillHasItsHinge()
    {
        Vector3[] turns = [Vector3.Zero, new(1, 20, 0), new(-1, 55, 1), new(0, 90, 0)];
        Vector3[] offsets = [Vector3.Zero, new(5, 3, 0), new(-4, 0, 6), new(3, 0, 2)];

        Assert.IsNotNull(Find(OpeningModel.Create(Slot, [new OpeningPart(OpeningModel.Leaf, new Vector3(-512, 0, 480), turns)], offsets)).Single().Hinge);
    }

    [TestMethod]
    public void AnOpeningInSeveralAnimations_IsReadToItsEnd()
    {
        var moveable = OpeningModel.CreateHinged(Slot);
        var opening = moveable.Animations[1];

        // The state change leads to a single pose that is still closed, and the turn comes in the two animations after it.
        moveable.Animations.Add(OpeningModel.CreateAnimation("First half", OpeningModel.Open, 4, [.. opening.KeyFrames.Take(2)]));
        moveable.Animations.Add(OpeningModel.CreateAnimation("Second half", OpeningModel.Open, 2, [.. opening.KeyFrames.Skip(2)]));
        moveable.Animations[1] = OpeningModel.CreateAnimation("Unlocked", OpeningModel.Open, 3, [opening.KeyFrames[0]]);

        AssertHinge(Find(moveable).Single(), new Vector3(-512, 0, 480), new Vector3(-512, 1024, 480), Vector3.UnitX, 32.0f);
    }

    [TestMethod]
    public void AnOpenDoorThatSwings_IsReadUpToItsFirstPose()
    {
        var moveable = OpeningModel.CreateHinged(Slot);
        var opening = moveable.Animations[1];
        moveable.Animations[2] = OpeningModel.CreateAnimation("Open", OpeningModel.Open, 2, [opening.KeyFrames[^1], opening.KeyFrames[0]]);

        Assert.IsNotNull(Find(moveable).Single().Hinge);
    }

    [TestMethod]
    public void ADoorThatLaraPushesOrPulls_NeedsTheSameHingeBothWays()
    {
        var moveable = OpeningModel.CreateHinged(Slot);
        moveable.Animations[0].StateChanges[0].StateId = 2;

        Assert.IsNotNull(Find(moveable, 2, 3).Single().Hinge, "Only pushed");

        AddPull(moveable, OpeningModel.CreateHinged(Slot, onRight: false, -90.0f));
        Assert.IsNotNull(Find(moveable, 2, 3).Single().Hinge, "The other way about the same hinge");

        var other = OpeningModel.CreateHinged(Slot);
        other.Animations[0].StateChanges[0].StateId = 2;
        AddPull(other, OpeningModel.CreateSliding(Slot, new Vector3(0, 1000, 0)));
        Assert.AreEqual(0, Find(other, 2, 3).Count, "Raised when it is pulled");
    }

    [TestMethod]
    public void WhatIsNotCertain_HasNoAnswer()
    {
        var turn = OpeningModel.TurnTo(new Vector3(0, 90, 0));
        var still = OpeningModel.TurnTo(Vector3.Zero);
        var atSide = new Vector3(-512, 0, 480);
        var leaf = OpeningModel.Leaf;

        var cases = new Dictionary<string, WadMoveable>
        {
            ["no movement"] = OpeningModel.CreateSliding(Slot, Vector3.Zero),
            ["a tiny shift"] = OpeningModel.CreateSliding(Slot, new Vector3(20, 0, 0)),
            ["a tiny turn"] = OpeningModel.CreateHinged(Slot, degrees: 5.0f),
            ["a turn about its middle"] = OpeningModel.Create(Slot, [new OpeningPart(leaf, new Vector3(0, 0, 480), turn)]),
            ["a turn and a shift"] = OpeningModel.Create(Slot, [new OpeningPart(leaf, atSide, turn)], OpeningModel.TurnTo(new Vector3(0, 0, 600))),
            ["a turn that rises"] = OpeningModel.Create(Slot, [new OpeningPart(leaf, atSide, turn)], OpeningModel.TurnTo(new Vector3(0, 700, 0))),
            ["first up, then aside"] = OpeningModel.Create(Slot, [new OpeningPart(leaf, atSide, still)], [Vector3.Zero, new(0, 500, 0), new(0, 1000, 0), new(1000, 1000, 0)]),
            ["back to where it was"] = OpeningModel.Create(Slot, [new OpeningPart(leaf, atSide, still)], [Vector3.Zero, new(0, 500, 0), new(0, 1000, 0), Vector3.Zero]),
            ["two panels that fold"] = OpeningModel.Create(Slot,
            [
                new OpeningPart(new BoundingBox(new Vector3(-512, 0, 448), new Vector3(0, 1024, 512)), atSide, turn),
                new OpeningPart(new BoundingBox(new Vector3(0, 0, 448), new Vector3(512, 1024, 512)), new Vector3(0, 0, 480), OpeningModel.TurnTo(new Vector3(0, -170, 0)), OnPartBefore: true)
            ]),
            ["three leaves"] = OpeningModel.Create(Slot, [.. Enumerable.Range(0, 3).Select(i => new OpeningPart(
                new BoundingBox(new Vector3(-512 + (i * 340), 0, 448), new Vector3(-512 + ((i + 1) * 340), 1024, 512)), new Vector3(-512 + (i * 340), 0, 480), turn))])
        };

        foreach (var (name, moveable) in cases)
            Assert.AreEqual(0, Find(moveable).Count, name);
    }

    [TestMethod]
    public void AModelWithoutAnOpeningAnimation_HasNoAnswer()
    {
        var bare = new WadMoveable(new WadMoveableId(Slot));
        Assert.AreEqual(0, Find(bare).Count, "no animation");

        var closed = OpeningModel.CreateHinged(Slot);
        closed.Animations.RemoveRange(1, 2);
        Assert.AreEqual(0, Find(closed).Count, "an animation that is missing");

        closed.Animations[0].StateChanges.Clear();
        Assert.AreEqual(0, Find(closed).Count, "no state change");

        var single = OpeningModel.CreateHinged(Slot);
        single.Animations[1] = OpeningModel.CreateAnimation("Opening", OpeningModel.Open, 1, [single.Animations[1].KeyFrames[0]]);
        Assert.AreEqual(0, Find(single).Count, "one key frame");

        var empty = OpeningModel.CreateHinged(Slot);
        empty.Animations[0].KeyFrames.Clear();
        Assert.AreEqual(0, Find(empty).Count, "no closed pose");

        var broken = OpeningModel.CreateHinged(Slot);
        broken.Animations[1].KeyFrames[1].Angles.Clear();
        Assert.AreEqual(0, Find(broken).Count, "a key frame without the angles of the bones");

        var noDispatch = OpeningModel.CreateHinged(Slot);
        noDispatch.Animations[0].StateChanges[0].Dispatches.Clear();
        Assert.AreEqual(0, Find(noDispatch).Count, "a state change that leads nowhere");
    }

    // The double doors of TR4 become active when Lara pushes them, and nothing asks them for a state.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AModelThatIsOnlyMadeActive_OpensWithItsFirstAnimation(bool repeatsItself)
    {
        var door = OpeningModel.CreateDouble(Slot);
        var opening = door.Animations[1].KeyFrames;
        var open = door.Animations[2].KeyFrames;

        Assert.AreEqual(0, OpeningFinder.FindOfFirstAnimation(door).Count, "This one waits for a state.");

        door.Animations.Clear();
        door.Animations.Add(OpeningModel.CreateAnimation("Opening", 0, (ushort)(repeatsItself ? 0 : 1), opening));
        door.Animations.Add(OpeningModel.CreateAnimation("Open", 0, 1, open));

        Assert.AreEqual(0, Find(door).Count, "no state change");
        var leaves = OpeningFinder.FindOfFirstAnimation(door).OrderBy(static leaf => leaf.Closed.Minimum.X).ToArray();
        Assert.AreEqual(2, leaves.Length);
        AssertHinge(leaves[0], new Vector3(-512, 0, 480), new Vector3(-512, 1024, 480), Vector3.UnitX, 32.0f);
        AssertHinge(leaves[1], new Vector3(512, 0, 480), new Vector3(512, 1024, 480), -Vector3.UnitX, 32.0f);

        door.Animations.Clear();
        Assert.AreEqual(0, OpeningFinder.FindOfFirstAnimation(door).Count, "no animations");
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(5)]
    public void KeyFramesBehindTheEndOfAnAnimation_AreNotPlayed(int frameRate)
    {
        var door = OpeningModel.CreateHinged(Slot);
        var opening = door.Animations[1];
        opening.FrameRate = (byte)frameRate;
        opening.EndFrame = (ushort)(3 * frameRate);

        // Back to the closed door.
        opening.KeyFrames.Add(opening.KeyFrames[1].Clone());
        opening.KeyFrames.Add(opening.KeyFrames[0].Clone());
        opening.NextAnimation = 1;
        opening.NextFrame = opening.EndFrame;
        Assert.AreEqual(1, Find(door).Count);

        opening.EndFrame = (ushort)(5 * frameRate);
        Assert.AreEqual(0, Find(door).Count, "They are played.");
    }

    [TestMethod]
    public void TheDoubleDoorsOfEachEngine_AreOpenedByTheirFirstAnimation()
    {
        foreach ((TRVersion.Game engine, uint[] slots) in new[] { (TRVersion.Game.TR4, new uint[] { 335 }), (TRVersion.Game.TR5, [326]), (TRVersion.Game.TombEngine, [894, 895, 896, 897]), (TRVersion.Game.TR3, []) })
        {
            var openings = EngineSpec.Of(engine).Objects.OpeningMoveables;

            CollectionAssert.AreEquivalent(slots, openings.OpenedByFirstAnimation.ToArray(), engine.ToString());
            Assert.IsFalse(slots.Any(openings.OpenStates.ContainsKey), engine.ToString());
            Assert.IsTrue(slots.All(openings.Contains), engine.ToString());
        }
    }

    [TestMethod]
    public void EveryDoorThatIsRaised_IsADoorThatOpens_AndNoBoulderIs()
    {
        foreach (var engine in Enum.GetValues<TRVersion.Game>())
        {
            var openings = EngineSpec.Of(engine).Objects.OpeningMoveables;

            Assert.IsTrue(openings.RaisedByOcb.All(openings.OpenStates.ContainsKey), engine.ToString());
            Assert.IsFalse(openings.Rolling.Keys.Any(openings.OpenStates.ContainsKey), engine.ToString());
        }
    }

    private static void AddPull(WadMoveable moveable, WadMoveable pulled)
    {
        ushort first = (ushort)moveable.Animations.Count;
        moveable.Animations.Add(OpeningModel.CreateAnimation("Pulled", 3, first, pulled.Animations[1].KeyFrames));
        moveable.Animations[0].StateChanges.Add(new WadStateChange { StateId = 3, Dispatches = { new WadAnimDispatch(0, 1, first, 0) } });
    }

    private static IReadOnlyList<OpeningLeaf> Find(WadMoveable moveable, params ushort[] states)
        => OpeningFinder.Find(moveable, states is [] ? [OpeningModel.Open] : states);

    private static void AssertHinge(OpeningLeaf leaf, Vector3 start, Vector3 end, Vector3 inward, float halfThickness)
    {
        Assert.IsNotNull(leaf.Hinge);

        // Which end comes first follows from the way that the leaf turns and means nothing.
        var hinge = leaf.Hinge.Value;
        bool isSwapped = Vector3.Distance(hinge.Start, start) > Vector3.Distance(hinge.Start, end);

        AssertNear(start, isSwapped ? hinge.End : hinge.Start);
        AssertNear(end, isSwapped ? hinge.Start : hinge.End);
        AssertNear(inward, hinge.Inward, 0.02f);
        Assert.AreEqual(halfThickness, hinge.HalfThickness, Tolerance);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, float tolerance = Tolerance)
        => Assert.IsTrue(Vector3.Distance(expected, actual) <= tolerance, $"Expected {expected}, but was {actual}");
}
