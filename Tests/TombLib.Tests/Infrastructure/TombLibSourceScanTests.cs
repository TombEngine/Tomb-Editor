namespace TombLib.Tests.Infrastructure;

/// <summary>
/// The layering rules are only as good as the scan under them: a missed use lets a new cross-layer edge in, and a false one blocks correct code.
/// </summary>
[TestClass]
public class TombLibSourceScanTests
{
    private const string LevelSource = """
        namespace TombLib.LevelData
        {
            public class Level { public const int SectorSizeUnit = 1024; }
        }
        """;

    [TestMethod]
    public void ARelativelyQualifiedName_IsAUse_AndAComment_IsNot()
    {
        const string camera = """
            namespace TombLib.Graphics;

            // Steps by Level.SectorSizeUnit, see "Level".
            public class Camera
            {
                public float Step => LevelData.Level.SectorSizeUnit;
            }
            """;

        const string commentOnly = """
            namespace TombLib.Graphics;

            // Level.SectorSizeUnit would be nicer, says "Level".
            public class Spline { }
            """;

        TombLibSourceScan scan = TombLibSourceScan.Parse(
            [("LevelData/Level.cs", LevelSource), ("Graphics/Camera.cs", camera), ("Graphics/Spline.cs", commentOnly)]);

        CollectionAssert.Contains(GetFile(scan, "Graphics/Camera.cs").TypeReferences.ToList(), "TombLib.LevelData.Level");
        Assert.AreEqual(0, GetFile(scan, "Graphics/Spline.cs").TypeReferences.Count);
    }

    [TestMethod]
    public void AMemberNamedLikeAType_HidesItInExpressions_ButNotInTypePositions()
    {
        const string exporter = """
            using TombLib.LevelData;

            namespace TombLib.GeometryIO;

            public class Exporter
            {
                public object Level { get; set; }

                public int Count() => Level.GetHashCode();
            }
            """;

        const string presets = """
            using TombLib.LevelData;

            namespace TombLib.GeometryIO;

            public class Presets
            {
                public Level Level { get; set; }
            }
            """;

        TombLibSourceScan scan = TombLibSourceScan.Parse(
            [("LevelData/Level.cs", LevelSource), ("GeometryIO/Exporter.cs", exporter), ("GeometryIO/Presets.cs", presets)]);

        Assert.AreEqual(0, GetFile(scan, "GeometryIO/Exporter.cs").TypeReferences.Count);
        CollectionAssert.Contains(GetFile(scan, "GeometryIO/Presets.cs").TypeReferences.ToList(), "TombLib.LevelData.Level");
    }

    [TestMethod]
    public void AMemberReachedThroughAConditionalAccessOrAPropertyPattern_IsNotAType()
    {
        const string room = "namespace TombLib.LevelData { public class Room { } }";

        const string holder = """
            using TombLib.LevelData;

            namespace TombLib.Wad;

            public class Holder
            {
                public object Get(Holder? other) => other?.Level;

                public bool IsLoose(Holder other) => other is { Room.Level: null };
            }
            """;

        TombLibSourceScan scan = TombLibSourceScan.Parse([("LevelData/Level.cs", LevelSource), ("LevelData/Room.cs", room), ("Wad/Holder.cs", holder)]);

        Assert.AreEqual(0, GetFile(scan, "Wad/Holder.cs").TypeReferences.Count);
    }

    [TestMethod]
    public void ANameBehindANamespaceAlias_IsAUse()
    {
        const string wad = """
            using LD = TombLib.LevelData;

            namespace TombLib.Wad;

            public class Wad
            {
                public LD.Level? Level;
                public LD::Level? Other;
            }
            """;

        TombLibSourceScan scan = TombLibSourceScan.Parse([("LevelData/Level.cs", LevelSource), ("Wad/Wad.cs", wad)]);

        CollectionAssert.AreEquivalent(new[] { "TombLib.LevelData.Level" }, GetFile(scan, "Wad/Wad.cs").TypeReferences.ToList());
    }

    [TestMethod]
    public void DebugOnlyCode_IsScanned()
    {
        const string dump = """
            namespace TombLib.Utils;

            public static class Dump
            {
                public static void Write()
                {
            #if DEBUG
                    using var image = new System.Drawing.Bitmap(4, 4);
            #else
                    var size = new System.Drawing.Size(4, 4);
            #endif
                }
            }
            """;

        ScannedSourceFile file = GetFile(TombLibSourceScan.Parse([("Utils/Dump.cs", dump)]), "Utils/Dump.cs");

        CollectionAssert.AreEquivalent(new[] { "System.Drawing.Bitmap", "System.Drawing.Size" }, file.DrawingTypes.ToList());
    }

    [TestMethod]
    public void PlatformApis_AreFoundThroughUsingsAndAttributes()
    {
        const string native = """
            using System.Drawing;
            using System.Runtime.InteropServices;
            using Microsoft.Win32;

            namespace TombLib.Utils;

            public static class Native
            {
                [DllImport("user32.dll")]
                private static extern int GetForegroundWindow();

                public static Color Tint(Image image) => Color.Red;

                public static object Read() => Registry.CurrentUser;
            }
            """;

        ScannedSourceFile file = GetFile(TombLibSourceScan.Parse([("Utils/Native.cs", native)]), "Utils/Native.cs");

        Assert.IsTrue(file.UsesNativeInterop);
        Assert.IsTrue(file.Names("Microsoft.Win32"));
        CollectionAssert.AreEquivalent(new[] { "System.Drawing.Color", "System.Drawing.Image" }, file.DrawingTypes.ToList());
        Assert.IsFalse(TombLibSourceScan.DrawingPrimitiveTypeNames.Contains("System.Drawing.Image"));
    }

    private static ScannedSourceFile GetFile(TombLibSourceScan scan, string path)
        => scan.Files.Single(file => file.Path == path);
}
