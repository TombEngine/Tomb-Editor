using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Lighting.Fog;

namespace TombEditor.Tests.Rendering;

/// <summary>Which fog a picture gets (<see cref="SceneFog.Create"/>): the switches, what the script allows, and the choice of the bulbs.</summary>
[TestClass]
public sealed class SceneFogTests
{
    private static readonly Vector3 s_color = new(0.2f, 0.4f, 0.6f);
    private static readonly FogSwitches s_all = new(ShowsBulbs: true, ShowsDistance: true);

    [TestMethod]
    // The player chooses, and the switch of the bulbs stands for the choice.
    [DataRow(null, true, true, true, "black")]
    [DataRow(null, false, true, false, "script")]
    [DataRow(null, true, false, true, "none")]
    [DataRow(null, false, false, false, "none")]
    // The script shows the bulbs, so the distance is black even when the user does not look at them.
    [DataRow(true, true, true, true, "black")]
    [DataRow(true, false, true, false, "black")]
    [DataRow(true, true, false, true, "none")]
    // The script shows no bulbs.
    [DataRow(false, true, true, false, "script")]
    [DataRow(false, false, true, false, "script")]
    [DataRow(false, true, false, false, "none")]
    public void InTr4TheBulbsDecideTheColorOfTheDistance(bool? forced, bool switchesBulbs, bool switchesDistance, bool showsBulbs, string distance)
    {
        foreach (TRVersion.Game version in new[] { TRVersion.Game.TR4, TRVersion.Game.TRNG })
        {
            foreach ((float, float)? range in new (float, float)?[] { null, (-3.0f, 7.0f) })
            {
                Level level = CreateLevel(version, (1.0f, 1));
                var script = new LevelFog { Source = LevelFogSource.Script, Color = s_color, Range = range, ForcesBulbs = forced };
                SceneFog? fog = SceneFog.Create(level, false, script, new FogSwitches(switchesBulbs, switchesDistance), Vector3.Zero, isGameView: true);

                Assert.AreEqual(showsBulbs ? 1 : 0, fog?.Bulbs.Length ?? 0);

                DistanceFog? expected = distance == "none"
                    ? null
                    : new DistanceFog(distance == "black" ? Vector3.Zero : s_color, range?.Item1 ?? 12.0f, range?.Item2 ?? 20.0f);

                Assert.AreEqual(expected, fog?.Distance);

                if (showsBulbs)
                    Assert.AreEqual(s_color, fog!.Bulbs[0].Color, "The bulbs always have the color of the script.");
            }
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 12.0f, 20.0f)]
    [DataRow(TRVersion.Game.TR2, 12.0f, 20.0f)]
    [DataRow(TRVersion.Game.TR3, 12.0f, 20.0f)]
    [DataRow(TRVersion.Game.TR4, 12.0f, 20.0f)]
    [DataRow(TRVersion.Game.TRNG, 12.0f, 20.0f)]
    [DataRow(TRVersion.Game.TR1X, 22.0f, 30.0f)]
    [DataRow(TRVersion.Game.TR2X, 22.0f, 30.0f)]
    [DataRow(TRVersion.Game.TR3X, 22.0f, 30.0f)]
    public void WithoutAScriptTheDistanceIsBlackWhereTheEngineHasIt(TRVersion.Game version, float start, float end)
    {
        Level level = CreateLevel(version);

        foreach (bool showsBulbs in new[] { true, false })
        {
            Assert.AreEqual(new DistanceFog(Vector3.Zero, start, end),
                SceneFog.Create(level, false, LevelFog.Unknown, new FogSwitches(showsBulbs, true), Vector3.Zero, isGameView: true)!.Distance);
        }
    }

    [TestMethod]
    public void Tr5AndTombEngineHaveNoDistanceFogWithoutAScript()
    {
        foreach (TRVersion.Game version in new[] { TRVersion.Game.TR5, TRVersion.Game.TombEngine })
            Assert.IsNull(SceneFog.Create(CreateLevel(version), false, LevelFog.Unknown, s_all, Vector3.Zero, isGameView: true));

        var script = new LevelFog { Source = LevelFogSource.Script, Color = s_color, Range = (2.0f, 9.0f) };

        Assert.IsNull(SceneFog.Create(CreateLevel(TRVersion.Game.TR5), false, script, s_all, Vector3.Zero, isGameView: true));
        Assert.AreEqual(new DistanceFog(s_color, 2.0f, 9.0f), SceneFog.Create(CreateLevel(TRVersion.Game.TombEngine), false, script, s_all, Vector3.Zero, isGameView: true)!.Distance);
    }

    [TestMethod]
    public void TheCameraOfTheEditorSeesNoDistanceFogAndEveryNearBulb()
    {
        // The game would leave out the bulb that is 30 sectors away, and all but the five nearest.
        Level level = CreateLevel(TRVersion.Game.TR4, (30.0f, 1), (1.0f, 40));

        SceneFog editor = SceneFog.Create(level, false, LevelFog.Unknown, s_all, Vector3.Zero, isGameView: false)!;
        Assert.IsNull(editor.Distance);
        Assert.AreEqual(32, editor.Bulbs.Length);

        Assert.AreEqual(5, SceneFog.Create(level, false, LevelFog.Unknown, s_all, Vector3.Zero, isGameView: true)!.Bulbs.Length);

        Level far = CreateLevel(TRVersion.Game.TR4, (30.0f, 1));
        Assert.AreEqual(1, SceneFog.Create(far, false, LevelFog.Unknown, s_all, Vector3.Zero, isGameView: false)!.Bulbs.Length);
        Assert.AreEqual(0, SceneFog.Create(far, false, LevelFog.Unknown, s_all, Vector3.Zero, isGameView: true)!.Bulbs.Length);
        Assert.AreEqual(1, SceneFog.Create(CreateLevel(TRVersion.Game.TombEngine, (30.0f, 1)), false, LevelFog.Unknown, s_all, Vector3.Zero, isGameView: true)!.Bulbs.Length, "Tomb Engine has no such limit.");
    }

    [TestMethod]
    public void TheNearestBulbsComeFirst()
    {
        Level level = CreateLevel(TRVersion.Game.TombEngine, (9.0f, 1), (2.0f, 1), (5.0f, 1));
        SceneFog fog = SceneFog.Create(level, false, LevelFog.Unknown, s_all, Vector3.Zero, isGameView: false)!;

        CollectionAssert.AreEqual(new[] { 2.0f, 5.0f, 9.0f }, fog.Bulbs.ToArray().Select(bulb => bulb.Center.X / Level.SectorSizeUnit).ToArray());
    }

    [TestMethod]
    public void TheBulbsComeFromAllRoomsOfTheShownState()
    {
        Level level = CreateLevel(TRVersion.Game.TombEngine);
        Room plain = level.Rooms[0];
        plain.Properties.Hidden = true;

        var alternate = new Room(level, 10, 10, Vector3.One);
        level.AssignRoomToFree(alternate);
        plain.AlternateRoom = alternate;
        alternate.AlternateBaseRoom = plain;
        plain.AlternateGroup = alternate.AlternateGroup = 1;

        Add(plain, 1.0f);
        Add(alternate, 2.0f);

        Assert.AreEqual(1.0f * Level.SectorSizeUnit, Find(flipped: false));
        Assert.AreEqual(2.0f * Level.SectorSizeUnit, Find(flipped: true));

        float Find(bool flipped)
            => SceneFog.Create(level, flipped, LevelFog.Unknown, s_all, Vector3.Zero, isGameView: false)!.Bulbs.ToArray().Single().Center.X;
    }

    private static Level CreateLevel(TRVersion.Game version, params (float Sectors, int Count)[] bulbs)
    {
        Level level = Level.CreateSimpleLevel(version);

        foreach ((float sectors, int count) in bulbs)
        {
            for (int i = 0; i < count; i++)
                Add(level.Rooms[0], sectors);
        }

        return level;
    }

    // A bulb at a distance from the zero point of the world.
    private static void Add(Room room, float sectors)
        => room.AddObject(room.Level, new LightInstance(LightType.FogBulb) { Position = (Vector3.UnitX * sectors * Level.SectorSizeUnit) - room.WorldPos });
}
