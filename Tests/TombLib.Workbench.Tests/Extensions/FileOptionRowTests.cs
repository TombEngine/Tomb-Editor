using Microsoft.VisualStudio.TestTools.UnitTesting;
using TombLib.Extensions;
using TombLib.Workbench.Wpf.Extensions;

namespace TombLib.Workbench.Tests.Extensions;

/// <summary>
/// The types of files that the dialog of a file option offers.
/// </summary>
[TestClass]
public sealed class FileOptionRowTests
{
    [TestMethod]
    [DataRow(FileOptionKind.FileToOpen, "Pictures|*.png;*.tga|Text|*.txt|All files|*.*")]
    [DataRow(FileOptionKind.FileToSave, "Pictures|*.png;*.tga|Text|*.txt")]
    public void TheTypesBecomeTheFilterOfTheDialog(FileOptionKind kind, string expected)
        => Assert.AreEqual(expected, FileDialogs.GetFilter(kind, [new("Pictures", ["png", ".tga"]), new("Text", ["*.txt"])]));

    [TestMethod]
    public void WithoutTypes_EveryFileCanBeChosen()
        => Assert.AreEqual("All files|*.*", FileDialogs.GetFilter(FileOptionKind.FileToSave, []));
}
