using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.Wad.Catalog;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// What extensions learn about the engines.
/// </summary>
[TestClass]
public sealed class EngineCatalogTests
{
    /// <summary>Extensions compare with these names, so one that is here stays as it is. A new engine adds one.</summary>
    [TestMethod]
    public void TheNamesOfTheEnginesStay()
    {
        CatalogSetup.EnsureLoaded();

        Assert.AreEqual("TR1, TR2, TR3, TR4, TR5, TR1X, TR2X, TR3X, TRNG, TRNGCE, TombEngine", string.Join(", ", new EngineCatalog().Engines.Select(static engine => engine.Name)));
    }

    [TestMethod]
    public void AnEngineTellsItsLimitsAndTheNamesOfItsSlots()
    {
        CatalogSetup.EnsureLoaded();

        var catalog = new EngineCatalog();
        EngineInfo engine = catalog.Engines.Single(static engine => engine.Name == "TR4");
        IReadOnlyList<EngineSlot> slots = catalog.GetSlots("TR4");

        Assert.AreEqual("TR4: 1023 32 20 256", $"{engine.Title}: {engine.MaxRooms} {engine.MaxRoomSize} {engine.MaxLightsInRoom} {engine.MaxMoveables}");
        Assert.AreEqual("LARA", slots.Single(static slot => slot.Slot == new WadSlot(WadObjectKind.Moveable, 0)).Name);
        Assert.IsTrue(slots.Any(static slot => slot.Slot.Kind == WadObjectKind.Static) && slots.Any(static slot => slot.Slot.Kind == WadObjectKind.SpriteSequence));
        Assert.IsTrue(catalog.Engines.All(engine => catalog.GetSlots(engine.Name).Count > 0));
        Assert.ThrowsException<ArgumentException>(() => catalog.GetSlots("TR99"));
    }

    [TestMethod]
    [DataRow("TR1", TRVersion.Game.TR1)]
    [DataRow("TR4", TRVersion.Game.TR4)]
    [DataRow("TRNG", TRVersion.Game.TRNG)]
    [DataRow("TombEngine", TRVersion.Game.TombEngine)]
    public void TheStatesOfAMoveable_HaveTheNamesThatTheAnimationEditorShows(string engine, TRVersion.Game version)
    {
        CatalogSetup.EnsureLoaded();

        var catalog = new EngineCatalog();

        foreach (EngineSlot slot in catalog.GetSlots(engine).Where(static slot => slot.Slot.Kind == WadObjectKind.Moveable))
        {
            // No catalog has a state from 256 on.
            EngineState[] expected =
            [
                .. Enumerable.Range(0, 256).Select(state => new EngineState(state, TrCatalog.GetStateName(version, slot.Slot.Number, (uint)state)))
                    .Where(static state => state.Name != "Unknown state " + state.Number)
            ];

            CollectionAssert.AreEqual(expected, catalog.GetStates(engine, slot.Slot).ToArray(), slot.Name);
        }

        Assert.IsTrue(catalog.GetStates(engine, new WadSlot(WadObjectKind.Moveable, 0)).Count > 20, "Lara has names for her states.");
        Assert.AreEqual(0, catalog.GetStates(engine, new WadSlot(WadObjectKind.Moveable, 99999)).Count);
        Assert.AreEqual(0, catalog.GetStates(engine, new WadSlot(WadObjectKind.Static, 0)).Count);
        Assert.ThrowsException<ArgumentException>(() => catalog.GetStates("TR99", new WadSlot(WadObjectKind.Moveable, 0)));
    }
}
