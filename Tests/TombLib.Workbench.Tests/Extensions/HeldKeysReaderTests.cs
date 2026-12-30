using TombLib.Extensions;
using TombLib.Workbench.Wpf.Extensions;

namespace TombLib.Workbench.Tests.Extensions;

/// <summary>
/// The modifier keys of a click, read from the state of all keys.
/// </summary>
[TestClass]
public sealed class HeldKeysReaderTests
{
    [TestMethod]
    [DataRow(HeldKeys.None, new int[0])]
    [DataRow(HeldKeys.Shift, new[] { 0x10, 0xA1 })]
    [DataRow(HeldKeys.Control | HeldKeys.Alt, new[] { 0x11, 0xA2, 0x12, 0xA4 })]
    [DataRow(HeldKeys.Shift, new[] { 0x10, 0xA0, 0x01 })]
    [DataRow(HeldKeys.None, new[] { 0x11, 0xA2, 0x4B })]
    [DataRow(HeldKeys.None, new[] { 0x10, 0xA0, 0x0D })]
    public void OnlyModifierKeysThatAreAlone_BelongToAClick(HeldKeys expected, int[] down)
    {
        var keys = new byte[256];

        // The lowest bit is the light of a lock key, which says nothing about the key itself.
        keys[0x14] = keys[0x90] = 0x01;

        foreach (int key in down)
            keys[key] = 0x81;

        Assert.AreEqual(expected, HeldKeysReader.Read(keys));
    }
}
