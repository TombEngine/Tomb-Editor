using System.IO;
using TombEditor.LevelFiles;

namespace TombEditor.Tests.LevelFiles;

/// <summary>
/// The mark that tells the windows of Tomb Editor which level file another one has open.
/// </summary>
[TestClass]
public sealed class OpenLevelMarkTests
{
    private static readonly string s_level = Path.Combine(Path.GetTempPath(), "te-mark-" + Guid.NewGuid().ToString("N"), "Level.prj2");
    private static readonly string s_other = Path.ChangeExtension(s_level, ".other.prj2");

    [TestMethod]
    public void AMark_FollowsTheLevelOfItsWindow_AndEndsWithIt()
    {
        var window = new OpenLevelMark();

        Assert.IsFalse(OpenLevelMark.IsOpenInAnotherWindow(s_level, ownPath: null));

        window.Set(s_level);
        Assert.IsTrue(OpenLevelMark.IsOpenInAnotherWindow(s_level, ownPath: null));
        Assert.IsTrue(OpenLevelMark.IsOpenInAnotherWindow(s_level, s_other));
        Assert.IsFalse(OpenLevelMark.IsOpenInAnotherWindow(s_other, ownPath: null));

        window.Set(s_other);
        Assert.IsFalse(OpenLevelMark.IsOpenInAnotherWindow(s_level, ownPath: null));
        Assert.IsTrue(OpenLevelMark.IsOpenInAnotherWindow(s_other, ownPath: null));

        window.Dispose();
        Assert.IsFalse(OpenLevelMark.IsOpenInAnotherWindow(s_other, ownPath: null));
    }

    [TestMethod]
    public void TheOwnLevel_IsNotThatOfAnotherWindow()
    {
        using var window = new OpenLevelMark();

        window.Set(s_level);

        Assert.IsFalse(OpenLevelMark.IsOpenInAnotherWindow(s_level, s_level));
    }

    [TestMethod]
    public void AnotherSpellingOfThePath_IsTheSameFile()
    {
        using var window = new OpenLevelMark();

        window.Set(s_level);

        string folder = Path.GetDirectoryName(s_level)!;

        Assert.IsTrue(OpenLevelMark.IsOpenInAnotherWindow(Path.Combine(folder, "sub", "..", "Level.prj2"), ownPath: null));
        Assert.AreEqual(OperatingSystem.IsWindows(), OpenLevelMark.IsOpenInAnotherWindow(Path.Combine(folder, "LEVEL.PRJ2"), ownPath: null));
    }

    [TestMethod]
    public void ALevelStaysMarked_WhileOneOfTwoWindowsHasIt()
    {
        var first = new OpenLevelMark();
        using var second = new OpenLevelMark();

        first.Set(s_level);
        second.Set(s_level);
        first.Dispose();

        Assert.IsTrue(OpenLevelMark.IsOpenInAnotherWindow(s_level, ownPath: null));
    }
}
