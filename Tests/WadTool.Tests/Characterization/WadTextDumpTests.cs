using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Globalization;
using TestSupport;
using TombLib.Wad;

namespace WadTool.Tests.Characterization;

/// <summary>Tests of the dump itself: its text must not depend on the culture of the machine, and it must show what a golden has to see.</summary>
[TestClass]
public class WadTextDumpTests
{
    [TestMethod]
    public void DumpDoesNotDependOnTheCurrentCulture()
    {
        var wad = WadFixture.Create();
        string invariant = DumpUnder(CultureInfo.InvariantCulture, wad);

        // The fixture has negative numbers, so a culture that writes the minus sign as U+2212 would show.
        StringAssert.Contains(invariant, "-256.0000");

        var unusual = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        unusual.NumberFormat.NegativeSign = "\u2212";
        unusual.NumberFormat.NumberDecimalSeparator = ",";
        unusual.NumberFormat.NumberGroupSeparator = " ";

        foreach (var culture in new[] { unusual, new CultureInfo("sv-SE"), new CultureInfo("de-DE"), new CultureInfo("nb-NO"), new CultureInfo("fi-FI") })
            Assert.AreEqual(invariant, DumpUnder(culture, wad), culture.Name);
    }

    [TestMethod]
    public void DumpMarksAnObjectWhoseIdDiffersFromItsKey()
    {
        var wad = new Wad2();
        wad.Moveables.Add(new WadMoveableId(5), new WadMoveable(new WadMoveableId(6)));
        wad.Statics.Add(new WadStaticId(7), new WadStatic(new WadStaticId(7)));
        wad.SpriteSequences.Add(new WadSpriteSequenceId(8), new WadSpriteSequence(new WadSpriteSequenceId(9)));

        string dump = WadTextDump.Dump(wad);

        StringAssert.Contains(dump, "moveable 5 KEY/ID MISMATCH id=6");
        StringAssert.Contains(dump, "spriteSequence 8 KEY/ID MISMATCH id=9");
        Assert.IsFalse(dump.Contains("static 7 KEY/ID"));
    }

    [TestMethod]
    public void DumpNumbersTheMeshesByInstance()
    {
        var wad = new Wad2();
        var texture = WadFixture.GradientTexture(16, 16);
        var shared = WadFixture.Mesh("shared", 5, texture, 1, WadMeshLightingType.Normals);
        var moveable = new WadMoveable(new WadMoveableId(1));
        moveable.Bones.Add(new WadBone { Name = "A", Mesh = shared });
        moveable.Bones.Add(new WadBone { Name = "B", Mesh = shared });
        moveable.Bones.Add(new WadBone { Name = "C", Mesh = WadFixture.Mesh("other", 5, texture, 2, WadMeshLightingType.Normals) });
        wad.Moveables.Add(moveable.Id, moveable);

        string dump = WadTextDump.Dump(wad);

        StringAssert.Contains(dump, "mesh M0 name=\"shared\"");
        StringAssert.Contains(dump, "mesh M0 (the same instance as listed above)");
        StringAssert.Contains(dump, "mesh M1 name=\"other\"");
    }

    private static string DumpUnder(CultureInfo culture, Wad2 wad)
    {
        var previous = CultureInfo.CurrentCulture;
        var previousUi = CultureInfo.CurrentUICulture;

        try
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;

            return WadTextDump.Dump(wad);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }
}
