using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using TestSupport;
using TombLib.Wad;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The comparison of the files of two wads in the other tests.
/// </summary>
[TestClass]
public sealed class WadBytesTests
{
    [TestMethod]
    public void TheSameWadMadeAtAnotherTime_HasTheSameBytes()
    {
        Wad2 first = WadFixture.Create(), second = WadFixture.Create();
        DateTime later = first.Timestamp.AddMinutes(5);

        second.Timestamp = later;

        CollectionAssert.AreEqual(WadBytes.Save(first), WadBytes.Save(second));
        Assert.AreEqual(later, second.Timestamp);
        CollectionAssert.AreNotEqual(WadBytes.Save(first), WadBytes.Save(first, later));
    }
}
