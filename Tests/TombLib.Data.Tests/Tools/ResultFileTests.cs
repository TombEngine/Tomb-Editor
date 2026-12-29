using LevelTimes;

namespace TombLib.Data.Tests.Tools;

/// <summary>The file with the result of a comparison of LevelTimes. A comparison of a large level can take an hour, so no result may replace another one.</summary>
[TestClass]
public sealed class ResultFileTests
{
    private string _folder = null!;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("te-result-file-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void EachResultHasAFileOfItsOwnBesideItsLevel()
    {
        Assert.AreEqual("cellar.times.txt", Write("cellar"));
        Assert.AreEqual("tower.v2.times.txt", Write("tower.v2"));
        Assert.AreEqual("cellar.times-2.txt", Write("cellar"));
        Assert.AreEqual("cellar.times-3.txt", Write("cellar"));

        string Write(string level)
        {
            using ResultFile result = ResultFile.Create(path: null, Path.Combine(_folder, level + ".prj2"), ".times");

            result.WriteLine("Level: " + level);
            result.Keep();
            result.Dispose();

            CollectionAssert.AreEqual(new[] { "Level: " + level }, File.ReadAllLines(result.Path));
            return Path.GetFileName(result.Path);
        }
    }

    [TestMethod]
    public void AFileThatExistsIsRefused()
    {
        string path = Path.Combine(_folder, "result.txt");

        File.WriteAllText(path, "an older result");

        Assert.ThrowsException<InvalidOperationException>(() => ResultFile.Create(path, Path.Combine(_folder, "cellar.prj2"), ".times"));
        Assert.AreEqual("an older result", File.ReadAllText(path));
    }

    [TestMethod]
    public void AComparisonThatWasCancelledLeavesNoFile()
    {
        using (ResultFile result = ResultFile.Create(path: null, Path.Combine(_folder, "cellar.prj2"), ".times"))
            result.WriteLine("Level: cellar");

        Assert.AreEqual(0, Directory.GetFiles(_folder).Length);
    }
}
