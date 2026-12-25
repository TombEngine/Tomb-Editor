#nullable enable

using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.ModelEditing;

namespace TombLib.Data.Tests.Wad;

/// <summary>The scale notes of the objects of a wad2 file.</summary>
[TestClass]
public class Wad2ScaleNoteTests
{
    [TestMethod]
    public void ANoteComesBackAsItWasSaved()
    {
        var wad = WadFixture.Create();
        var wadStatic = wad.Statics[new WadStaticId(5)];
        var moveable = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)];

        wadStatic.ScaleNote = CreateNote(ScaleFingerprint.Compute(wadStatic));
        moveable.ScaleNote = CreateNote(ScaleFingerprint.Compute(moveable));

        var loaded = Load(Save(wad));

        Assert.IsFalse(loaded.HasUnknownData);

        foreach (var (expected, actual) in new[]
        {
            (wadStatic.ScaleNote, loaded.Statics[wadStatic.Id].ScaleNote!),
            (moveable.ScaleNote, loaded.Moveables[moveable.Id].ScaleNote!)
        })
        {
            Assert.AreEqual((expected.Factors, expected.MovementFactors, expected.ResizedMovement, expected.HasChangedParts, expected.Shape), (actual.Factors, actual.MovementFactors, actual.ResizedMovement, actual.HasChangedParts, actual.Shape));
            Assert.AreEqual(1, actual.Meshes.Count);
            Assert.AreEqual(2, actual.Movements.Count);
            Assert.AreEqual(1, actual.Boxes.Count);
            CollectionAssert.AreEqual(expected.Meshes[0].Original, actual.Meshes[0].Original);
            CollectionAssert.AreEqual(expected.Meshes[0].Current, actual.Meshes[0].Current);
            Assert.AreEqual(0, actual.Movements[0].Original.Length, "An empty entry keeps the place of its animation.");
            CollectionAssert.AreEqual(expected.Movements[1].Current, actual.Movements[1].Current);
            CollectionAssert.AreEqual(expected.Boxes[0].Original, actual.Boxes[0].Original);
        }

        Assert.AreEqual(ScaleFingerprint.Compute(moveable), ScaleFingerprint.Compute(loaded.Moveables[moveable.Id]), "The file keeps every digit of the positions.");
    }

    [TestMethod]
    public void AWadWithoutANoteHasTheSameBytesAsBefore()
    {
        var wad = WadFixture.Create();
        var wadStatic = wad.Statics[new WadStaticId(5)];
        byte[] file = Save(wad);

        wadStatic.ScaleNote = CreateNote(default);
        Assert.AreNotEqual(file.Length, Save(wad).Length);

        wadStatic.ScaleNote = null;
        CollectionAssert.AreEqual(file, Save(wad));
    }

    [TestMethod]
    public void ANoteWithUselessFactorsIsLeftOut()
    {
        var wad = WadFixture.Create();
        var wadStatic = wad.Statics[new WadStaticId(5)];

        foreach (var factors in new[] { Vector3.Zero, new Vector3(1.0f, -1.0f, 1.0f), new Vector3(float.NaN), new Vector3(float.PositiveInfinity) })
        {
            wadStatic.ScaleNote = new WadScaleNote { Factors = factors };
            Assert.IsNull(Load(Save(wad)).Statics[wadStatic.Id].ScaleNote);
        }
    }

    private static WadScaleNote CreateNote(Hash shape)
        => new()
        {
            Factors = new Vector3(0.1f, 2.0f, 1 / 3.0f),
            MovementFactors = new Vector3(4.0f, 5.0f, 6.0f),
            ResizedMovement = true,
            HasChangedParts = true,
            Shape = shape,
            Meshes = [new([1.5f, -2.0f], [0.15f, -4.0f])],
            Movements = [new([], []), new([1003.0f], [100.0f])],
            Boxes = [new([1.0f, 2.0f, 3.0f], [4.0f, 5.0f, 6.0f])]
        };

    private static byte[] Save(Wad2 wad)
    {
        using var stream = new MemoryStream();

        wad.Timestamp = new DateTime(2024, 5, 17);
        Wad2Writer.SaveToStream(wad, stream);

        return stream.ToArray();
    }

    private static Wad2 Load(byte[] file)
    {
        using var stream = new MemoryStream(file);

        return Wad2Loader.LoadFromStream(stream, "Fixture.wad2");
    }
}
