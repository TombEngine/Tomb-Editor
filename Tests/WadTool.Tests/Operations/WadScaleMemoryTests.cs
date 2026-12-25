#nullable enable

using System.IO;
using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.ModelEditing;
using WadTool.Operations;

namespace WadTool.Tests.Operations;

/// <summary>The scale that a moveable and a static remember, and the way back to their original size.</summary>
[TestClass]
public sealed class WadScaleMemoryTests
{
    private const float Third = 1 / 3.0f;

    private static readonly WadStaticId StaticId = new(5);
    private static readonly WadMoveableId MoveableId = new(WadFixture.RichMoveableId);

    [DataTestMethod]
    [DataRow(2.0f, 2.0f, 2.0f)]
    [DataRow(0.1f, 0.1f, 0.1f)]
    [DataRow(0.01f, 0.01f, 0.01f)]
    [DataRow(Third, 0.7f, 1.9f)]
    [DataRow(3.0f, 1.0f, 0.13f)]
    public void ThereAndBackGivesTheSameModel_AlsoAfterItWasSaved(float x, float y, float z)
    {
        var wad = CreateWad();
        var factors = new Vector3(x, y, z);

        foreach (var id in new IWadObjectId[] { StaticId, MoveableId })
        {
            var before = wad.TryGet(id)!;
            var there = WadModelResize.Resize(wad, before, factors, true)!;
            var note = ScaleFingerprint.GetNote(there)!;

            Assert.AreEqual(factors, note.Factors);
            Assert.AreEqual(id is WadMoveableId ? factors : Vector3.One, note.MovementFactors);
            Assert.IsFalse(ScaleFingerprint.HasChangedParts(there));

            var saved = SaveAndLoad(wad, there);
            Assert.IsFalse(ScaleFingerprint.HasChangedParts(saved));

            foreach (var resized in new[] { there, saved })
            {
                var back = WadModelResize.Resize(wad, resized, Vector3.One, true, ofOriginal: true)!;

                Assert.IsNull(ScaleFingerprint.GetNote(back));
                AssertSame(before, back);
            }
        }
    }

    [TestMethod]
    public void ManyStepsDoNotAddUpTheirRounding()
    {
        var wad = CreateWad();

        foreach (var id in new IWadObjectId[] { StaticId, MoveableId })
        {
            var before = wad.TryGet(id)!;
            var resized = before;

            // Every second step counts from the size that the object has then.
            foreach (var (factors, ofOriginal) in new[]
            {
                (new Vector3(0.1f), true), (new Vector3(1.7f, 0.9f, 1.1f), false), (new Vector3(0.05f), true), (new Vector3(3.3f), false), (new Vector3(0.3f, 0.2f, 0.7f), true),
                (new Vector3(1.01f), false), (new Vector3(0.77f), true), (new Vector3(0.1f, 1.0f, 1.0f), false), (new Vector3(4.0f, 0.02f, 1.0f), true), (new Vector3(1.3f), false)
            })
            {
                resized = WadModelResize.Resize(wad, resized, factors, true, ofOriginal)!;
            }

            AssertSame(before, WadModelResize.Resize(wad, resized, Vector3.One, true, ofOriginal: true)!);

            var direct = WadModelResize.Resize(wad, before, new Vector3(0.6f, 1.2f, 0.9f), true)!;
            AssertSame(direct, WadModelResize.Resize(wad, resized, new Vector3(0.6f, 1.2f, 0.9f), true, ofOriginal: true)!);
        }
    }

    [TestMethod]
    public void FactorsOfThePresentSizeMultiplyTheRememberedOnes_AndTheirInverseEndsTheNote()
    {
        var wad = CreateWad();
        var before = wad.TryGet(MoveableId)!;
        var larger = WadModelResize.Resize(wad, before, new Vector3(3, 1, 3), true)!;
        var largest = (WadMoveable)WadModelResize.Resize(wad, larger, new Vector3(2, 0.5f, 1), false)!;

        Assert.AreEqual(new Vector3(6, 0.5f, 3), largest.ScaleNote!.Factors);
        Assert.AreEqual(new Vector3(3, 1, 3), largest.ScaleNote.MovementFactors);
        Assert.IsFalse(largest.ScaleNote.ResizedMovement);

        var back = WadModelResize.Resize(wad, larger, new Vector3(Third, 1, Third), true)!;
        Assert.IsNull(ScaleFingerprint.GetNote(back));
        AssertSame(before, back);
        Assert.IsNull(WadModelResize.Resize(wad, larger, new Vector3(3, 1, 3), true, ofOriginal: true), "It has this size already.");
    }

    [TestMethod]
    public void TheMovementGoesBackWithoutTheSizeWhenItNoLongerFollows()
    {
        var wad = CreateWad();
        var before = (WadMoveable)wad.TryGet(MoveableId)!;
        var with = WadModelResize.Resize(wad, before, new Vector3(0.1f), true)!;
        var without = (WadMoveable)WadModelResize.Resize(wad, with, new Vector3(0.1f), false, ofOriginal: true)!;

        for (int i = 0; i < before.Animations.Count; i++)
            CollectionAssert.AreEqual(WadAnimationMovement.Get(before.Animations[i]), WadAnimationMovement.Get(without.Animations[i]));

        Assert.AreEqual((new Vector3(0.1f), Vector3.One, false), (without.ScaleNote!.Factors, without.ScaleNote.MovementFactors, without.ScaleNote.ResizedMovement));
        AssertSame(before, WadModelResize.Resize(wad, without, Vector3.One, false, ofOriginal: true)!);
    }

    [TestMethod]
    public void ANumberThatWasEditedAfterTheResizeIsScaled_AndTheOthersComeBackExactly()
    {
        var wad = CreateWad();
        var before = (WadMoveable)wad.TryGet(MoveableId)!;
        var resized = (WadMoveable)WadModelResize.Resize(wad, before, new Vector3(0.1f), true)!;
        var command = resized.Animations[1].AnimCommands[0];

        Assert.AreEqual(100, command.Parameter1);
        command.Parameter1 = 77;

        var back = (WadMoveable)WadModelResize.Resize(wad, resized, Vector3.One, true, ofOriginal: true)!;
        Assert.AreEqual((770, -2003, 3007), (back.Animations[1].AnimCommands[0].Parameter1, back.Animations[1].AnimCommands[0].Parameter2, back.Animations[1].AnimCommands[0].Parameter3));

        // From three times to six times the original, an edited number doubles without a rounding between.
        var three = (WadMoveable)WadModelResize.Resize(wad, before, new Vector3(3, 1, 1), true)!;
        three.Animations[1].AnimCommands[0].Parameter1 = 100;
        var six = (WadMoveable)WadModelResize.Resize(wad, three, new Vector3(6, 1, 1), true, ofOriginal: true)!;
        Assert.AreEqual(200, six.Animations[1].AnimCommands[0].Parameter1);
    }

    [TestMethod]
    public void AChangedPartKeepsTheNoteAndIsTold()
    {
        var wad = CreateWad();
        var resized = (WadMoveable)WadModelResize.Resize(wad, wad.TryGet(MoveableId)!, new Vector3(2), true)!;
        var mesh = new WadMesh { Name = "Other", VertexPositions = [Vector3.One, Vector3.Zero, Vector3.UnitX], VertexNormals = [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY] };
        var edited = (WadMoveable)WadObjectEdits.WithMesh(resized, 1, mesh, false);

        Assert.AreEqual(0, WadModelResize.Describe(wad, resized, Vector3.One, ofOriginal: true).Count(IsAboutParts));
        Assert.AreEqual(new Vector3(2), edited.ScaleNote!.Factors);
        Assert.AreEqual(1, WadModelResize.Describe(wad, edited, Vector3.One, ofOriginal: true).Count(IsAboutParts));

        var again = WadModelResize.Resize(wad, edited, new Vector3(3), true, ofOriginal: true)!;
        Assert.AreEqual(1, WadModelResize.Describe(wad, again, Vector3.One, ofOriginal: true).Count(IsAboutParts), "Another resize does not forget it.");

        var animated = resized.Clone();
        animated.Animations[1].KeyFrames[0].Offset += Vector3.One;
        Assert.IsTrue(ScaleFingerprint.HasChangedParts(animated));

        static bool IsAboutParts(string note) => note.StartsWith("A part of this model was changed", StringComparison.Ordinal);
    }

    [TestMethod]
    public void TheNoteGoesWithEveryCopy_ButNotWithAnotherMeshOfAStatic()
    {
        var wad = CreateWad();

        foreach (var id in new IWadObjectId[] { StaticId, MoveableId })
        {
            var resized = WadModelResize.Resize(wad, wad.TryGet(id)!, new Vector3(2), true)!;
            var note = ScaleFingerprint.GetNote(resized);
            IWadObjectId other = id is WadStaticId ? new WadStaticId(77) : new WadMoveableId(77);

            wad.Add(id, resized);
            Assert.AreSame(note, ScaleFingerprint.GetNote(wad.TryGet(id)!));
            wad.AssignNewId(id, other);
            Assert.AreSame(note, ScaleFingerprint.GetNote(wad.TryGet(other)!));

            var newer = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
            WadObjectCopy.Copy(wad, newer, new CopyPlan([new(other, other)], [], new Wad2()), false);
            Assert.AreSame(note, ScaleFingerprint.GetNote(newer.TryGet(other)!));
        }

        var wadStatic = wad.TryGet(new WadStaticId(77))!;
        Assert.IsNull(ScaleFingerprint.GetNote(WadObjectEdits.WithMesh(wadStatic, null, WadMesh.Empty.Clone(), false)));
    }

    [TestMethod]
    public void AModelThatWasTooLargeForTheGamesGoesBack()
    {
        var wad = CreateWad();
        var wadStatic = (WadStatic)wad.TryGet(StaticId)!;
        wadStatic.VisibilityBox = new BoundingBox(new Vector3(-40000), new Vector3(40000));

        var resized = WadModelResize.Resize(wad, wadStatic, new Vector3(0.5f), true)!;

        AssertSame(wadStatic, WadModelResize.Resize(wad, resized, Vector3.One, true, ofOriginal: true)!);

        var error = Assert.ThrowsException<ArgumentException>(() => WadModelResize.Resize(wad, WadModelResize.Resize(wad, wad.TryGet(MoveableId)!, new Vector3(2), true)!, new Vector3(1000), true));
        StringAssert.Contains(error.Message, "The factor 1000 along ", "The message names the factor that was given.");
    }

    [TestMethod]
    public void TheEditorOfTheStaticRemembersTheScaleLikeTheResize()
    {
        var wad = CreateWad();
        var opened = (WadStatic)wad.TryGet(StaticId)!;
        var factors = new Vector3(2, 0.1f, 3);
        var edited = Edit(opened, new MeshTransform(factors, Vector3.Zero, Vector3.Zero));
        var resized = (WadStatic)WadModelResize.Resize(wad, opened, factors, true)!;

        CollectionAssert.AreEqual(resized.Mesh.ToByteArray(), edited.Mesh.ToByteArray());
        Assert.AreEqual(resized.ScaleNote!.Factors, edited.ScaleNote!.Factors);
        Assert.AreEqual(resized.ScaleNote.Shape, edited.ScaleNote.Shape);
        Assert.AreEqual(opened.CollisionBox, edited.CollisionBox, "The editor scales only the mesh.");
        AssertSame(opened, WadModelResize.Resize(wad, SaveAndLoad(wad, edited), Vector3.One, true, ofOriginal: true)!);

        // The window goes on where the editor stopped, and the other way round.
        AssertSame(((WadStatic)WadModelResize.Resize(wad, opened, new Vector3(5), true)!).Mesh, ((WadStatic)WadModelResize.Resize(wad, edited, new Vector3(5), true, ofOriginal: true)!).Mesh);
        var back = Edit(resized, new MeshTransform(Vector3.One / factors, Vector3.Zero, Vector3.Zero));
        Assert.IsNull(back.ScaleNote);
        AssertSame(opened.Mesh, back.Mesh);

        // A box that was fitted to the new size in the editor gets its factor.
        var fitted = Edit(opened, new MeshTransform(new Vector3(2), Vector3.Zero, Vector3.Zero), static copy => copy.CollisionBox = new BoundingBox(new Vector3(-600), new Vector3(600)));
        Assert.AreEqual(new BoundingBox(new Vector3(-300), new Vector3(300)), ((WadStatic)WadModelResize.Resize(wad, fitted, Vector3.One, true, ofOriginal: true)!).CollisionBox);
    }

    [TestMethod]
    public void ATurnInTheEditorTurnsTheFactors_AndForgetsThemWhenNoneFit()
    {
        var wad = CreateWad();
        var opened = (WadStatic)wad.TryGet(StaticId)!;
        var turn = new Vector3(0, MathF.PI / 2, 0);

        Assert.AreEqual(new Vector3(4, 3, 2), Edit(opened, new MeshTransform(new Vector3(2, 3, 4), turn, Vector3.Zero)).ScaleNote!.Factors);
        Assert.AreEqual(new Vector3(2), Edit(opened, new MeshTransform(new Vector3(2), new Vector3(0.3f, 0.4f, 0.5f), new Vector3(100))).ScaleNote!.Factors);
        Assert.IsNull(Edit(opened, new MeshTransform(new Vector3(2, 3, 4), new Vector3(0, 0.4f, 0), Vector3.Zero)).ScaleNote);
        Assert.IsNull(Edit(opened, new MeshTransform(Vector3.One, turn, new Vector3(100))).ScaleNote);

        var turned = Edit((WadStatic)WadModelResize.Resize(wad, opened, new Vector3(2, 3, 4), true)!, new MeshTransform(Vector3.One, turn, Vector3.Zero));
        Assert.IsFalse(ScaleFingerprint.HasChangedParts(turned));

        var back = (WadStatic)WadModelResize.Resize(wad, turned, Vector3.One, true, ofOriginal: true)!;
        AssertNear(Edit(opened, new MeshTransform(Vector3.One, turn, Vector3.Zero)).Mesh.VertexPositions, back.Mesh.VertexPositions, 0.01f);
        Assert.AreEqual(opened.CollisionBox, back.CollisionBox);
    }

    private static WadStatic Edit(WadStatic opened, MeshTransform transform, Action<WadStatic>? change = null)
    {
        var copy = WadObjectEdits.CopyStatic(opened);

        copy.Mesh = copy.Mesh.Clone();
        change?.Invoke(copy);
        WadScaleMemory.Transform(opened, copy, transform);

        return copy;
    }

    // Numbers that lose something at small factors: large and odd whole ones, as the older games have them, and fractions.
    private static Wad2 CreateWad()
    {
        var wad = WadFixture.Create();
        var moveable = wad.Moveables[MoveableId];
        var wadStatic = wad.Statics[StaticId];
        var walk = moveable.Animations[1];

        (walk.StartVelocity, walk.EndVelocity, walk.StartLateralVelocity, walk.EndLateralVelocity) = (7.3f, 47, 0.1f, -11);
        (walk.AnimCommands[0].Parameter1, walk.AnimCommands[0].Parameter2, walk.AnimCommands[0].Parameter3) = (1003, -2003, 3007);
        walk.KeyFrames[0].Offset = new Vector3(0.123f, -731, 1021);
        walk.KeyFrames[0].BoundingBox = new BoundingBox(new Vector3(-101, 233, -307), new Vector3(103, -7, 401));
        moveable.Bones[1].Translation = new Vector3(13, -257, 0.7f);

        foreach (var mesh in moveable.Bones.Select(static bone => bone.Mesh).Append(wadStatic.Mesh))
        {
            for (int i = 0; i < mesh.VertexPositions.Count; i++)
                mesh.VertexPositions[i] += new Vector3(i * 17, -i * 1009, i * 0.37f);

            mesh.BoundingBox = mesh.CalculateBoundingBox();
            mesh.BoundingSphere = new BoundingSphere(new Vector3(3, 5, 7), 1234.5f);
        }

        return wad;
    }

    private static IWadObject SaveAndLoad(Wad2 wad, IWadObject wadObject)
    {
        var other = new Wad2 { GameVersion = wad.GameVersion };
        using var written = new MemoryStream();

        other.Add(wadObject.Id, wadObject);
        Wad2Writer.SaveToStream(other, written);

        using var stream = new MemoryStream(written.ToArray());

        return Wad2Loader.LoadFromStream(stream, "Test.wad2").TryGet(wadObject.Id)!;
    }

    private static void AssertSame(IWadObject expected, IWadObject actual)
    {
        if (expected is WadStatic first)
        {
            var second = (WadStatic)actual;

            AssertSame(first.Mesh, second.Mesh);
            Assert.AreEqual((first.VisibilityBox, first.CollisionBox), (second.VisibilityBox, second.CollisionBox));
            CollectionAssert.AreEqual(first.Lights.ConvertAll(static light => (light.Position, light.Radius, light.Intensity)), second.Lights.ConvertAll(static light => (light.Position, light.Radius, light.Intensity)));

            return;
        }

        var (before, after) = ((WadMoveable)expected, (WadMoveable)actual);

        AssertNear(before.Bones.ConvertAll(static bone => bone.Translation), after.Bones.ConvertAll(static bone => bone.Translation));

        for (int i = 0; i < before.Bones.Count; i++)
            AssertSame(before.Bones[i].Mesh, after.Bones[i].Mesh);

        AssertSame(before.Skin!, after.Skin!);

        for (int i = 0; i < before.Animations.Count; i++)
        {
            var (one, two) = (before.Animations[i], after.Animations[i]);

            CollectionAssert.AreEqual(WadAnimationMovement.Get(one), WadAnimationMovement.Get(two), "Animation " + i);
            AssertNear(one.KeyFrames.ConvertAll(static keyFrame => keyFrame.Offset), two.KeyFrames.ConvertAll(static keyFrame => keyFrame.Offset));
            AssertNear(one.KeyFrames.ConvertAll(static keyFrame => keyFrame.BoundingBox.Minimum), two.KeyFrames.ConvertAll(static keyFrame => keyFrame.BoundingBox.Minimum));
            AssertNear(one.KeyFrames.ConvertAll(static keyFrame => keyFrame.BoundingBox.Maximum), two.KeyFrames.ConvertAll(static keyFrame => keyFrame.BoundingBox.Maximum));
        }
    }

    private static void AssertSame(WadMesh expected, WadMesh actual)
    {
        AssertNear(expected.VertexPositions, actual.VertexPositions);
        AssertNear(expected.VertexNormals, actual.VertexNormals);
        AssertNear([expected.BoundingBox.Minimum, expected.BoundingBox.Maximum], [actual.BoundingBox.Minimum, actual.BoundingBox.Maximum]);
        Assert.AreEqual(expected.BoundingSphere, actual.BoundingSphere, expected.Name);
    }

    // Whole numbers have to be the same; a fraction may miss the last digits of a float.
    private static void AssertNear(List<Vector3> expected, List<Vector3> actual, float tolerance = 0.0f)
    {
        Assert.AreEqual(expected.Count, actual.Count);

        for (int i = 0; i < expected.Count; i++)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                float number = expected[i][axis];
                float allowed = number == MathF.Round(number) ? tolerance : tolerance + (MathF.Abs(number) * 0.000002f);

                Assert.AreEqual(number, actual[i][axis], allowed, "Vector " + i + ", axis " + axis);
            }
        }
    }
}
