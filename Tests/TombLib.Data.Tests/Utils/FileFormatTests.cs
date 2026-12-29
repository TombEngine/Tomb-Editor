#nullable enable

using TombLib.GeometryIO;
using TombLib.Utils;

namespace TombLib.Data.Tests.Utils;

/// <summary>
/// A file has a format when its name ends with a dot and the letters of the format, and not only with the letters.
/// </summary>
[TestClass]
public sealed class FileFormatTests
{
    [TestMethod]
    [DataRow(@"C:\models\stone.x", true)]
    [DataRow(@"C:\models\STONE.OBJ", true)]
    [DataRow("stone.old.ac", true)]
    [DataRow(".obj", true)]
    [DataRow("table.xlsx", false)]
    [DataRow("map.tmx", false)]
    [DataRow("song.flac", false)]
    [DataRow("stoneobj", false)]
    [DataRow("obj", false)]
    [DataRow("stone.obj.bak", false)]
    [DataRow("", false)]
    public void OnlyAWholeEndingCounts(string file, bool matches)
        => Assert.AreEqual(matches, ((FileFormat[])[new("Model", "obj", "ac"), new("DirectX", "x")]).Matches(file));

    [TestMethod]
    public void EveryFormatOfTheModels_IsFoundByItsEnding()
    {
        foreach (FileFormat format in BaseGeometryImporter.FileExtensions)
        {
            foreach (string extension in format.Extensions)
                Assert.IsTrue(BaseGeometryImporter.FileExtensions.Matches("stone." + extension), extension);
        }
    }
}
