using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.Commands;

namespace WadTool.Tests;

/// <summary>The names of closed sets of values in the arguments of the commands: one listed name in any case, never a number or a list of names.</summary>
[TestClass]
public sealed class CommandNamesTests
{
    [TestMethod]
    public void OneListedNameInAnyCaseIsTaken()
    {
        Assert.AreEqual(TRVersion.Game.TR4, CommandNames.Parse(" tr4 ", TRVersion.NativeVersions, static value => value.ToString(), "game version"));
        Assert.AreEqual(WadAnimCommandType.FlipEffect, CommandNames.Parse<WadAnimCommandType>("FLIPEFFECT", "type"));
        Assert.AreEqual("flipEffect", CommandNames.CamelName(WadAnimCommandType.FlipEffect));
    }

    [TestMethod]
    public void NumbersListsAndValuesThatTheSetLeavesOutAreRefused()
    {
        foreach (string text in new[] { "4", "TR1,TR2", "TR4, TR5", "TRNG", "", "TR4X" })
        {
            var refusal = Assert.ThrowsException<ArgumentException>(() => CommandNames.Parse(text, TRVersion.NativeVersions, static value => value.ToString(), "game version"));

            Assert.AreEqual("The game version is one of TR1, TR2, TR3, TR4, TR5, TombEngine, not \"" + text + "\".", refusal.Message);
        }

        foreach (string text in new[] { "6", "playSound,flipEffect", "-1" })
            Assert.ThrowsException<ArgumentException>(() => CommandNames.Parse<WadAnimCommandType>(text, "type"));

        var placed = Assert.ThrowsException<ArgumentException>(() => CommandNames.Parse<WadSoundEnvironmentType>("1", "condition of a sound", "Command 2: "));

        StringAssert.StartsWith(placed.Message, "Command 2: the condition of a sound is one of always, land, ");
    }
}
