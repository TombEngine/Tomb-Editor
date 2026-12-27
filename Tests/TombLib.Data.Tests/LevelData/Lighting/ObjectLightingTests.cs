using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting.Objects;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData.Lighting;

/// <summary>What the lights of a room give a vertex of an object in each engine, against numbers that were worked out from the sources of the games by hand.</summary>
[TestClass]
public sealed class ObjectLightingTests
{
    private const uint Creature = 50;
    private const uint Prop = 108;

    private static readonly Vector3 s_ambient = new(0.2f);

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2X)]
    public void Tr1AndTr2_TakeTheBrightestBulbAlone_AndNoColor(TRVersion.Game version)
    {
        // Half of the outer range away, a bulb has half of its strength. It counts twice, and a vertex at its side gets half.
        GameLight near = Bulb(1024.0f, 0.5f) with { Color = Vector3.UnitX };
        GameLight weak = Bulb(1024.0f, 0.4f);

        AssertLight(new Vector3(0.7f), LightOf(version, [weak, near], Vector3.UnitY));
        AssertLight(new Vector3(0.45f), LightOf(version, [weak, near], Vector3.UnitX));
        AssertLight(new Vector3(0.2f), LightOf(version, [weak, near], -Vector3.UnitY));
        AssertLight(new Vector3(0.2f), LightOf(version, [], Vector3.UnitY));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, 1.0f)]
    [DataRow(TRVersion.Game.TR3X, 0.5f)]
    public void Tr3_TakesTheSunAndTheBrightestBulb_AndTheOthersInTheAmbientLight(TRVersion.Game version, float shareOfRoomLight)
    {
        GameLight bulb = Bulb(1024.0f, 0.8f) with { Color = Vector3.UnitX };
        GameLight weak = Bulb(1024.0f, 0.4f);
        GameLight sun = Light(LightType.Sun) with { Direction = -Vector3.UnitY, Color = Vector3.UnitZ * 0.4f, Intensity = 3.0f };

        // A bulb reaches twice its range, so it has 3/4 of its strength at half of it: 0.6 and 0.3. Half of both goes to the ambient light, whatever the share is.
        Vector3 ambient = (s_ambient * shareOfRoomLight) + new Vector3(0.45f);

        AssertLight(ambient, LightOf(version, [weak, sun, bulb], Vector3.UnitX));
        AssertLight(ambient + (new Vector3(0.6f, 0.0f, 0.4f) * shareOfRoomLight), LightOf(version, [weak, sun, bulb], Vector3.UnitY));
        AssertLight(new Vector3(0.2f) * shareOfRoomLight, LightOf(version, [Bulb(4097.0f, 1.0f)], Vector3.UnitY));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    public void Tr4_AddsAllLightsInReach(TRVersion.Game version)
    {
        GameLight point = Bulb(1024.0f, 0.4f) with { Color = Vector3.UnitX };
        GameLight sun = Light(LightType.Sun) with { Direction = -Vector3.UnitY, Color = Vector3.UnitZ, Intensity = 0.5f };
        GameLight spot = Bulb(1024.0f, 0.6f) with { Type = LightType.Spot, Direction = -Vector3.UnitY, Color = Vector3.UnitY };
        GameLight beside = spot with { Direction = Vector3.UnitX };
        GameLight far = Bulb(2049.0f, 1.0f);

        AssertLight(new Vector3(0.6f, 0.5f, 0.7f), LightOf(version, [point, sun, spot, beside, far], Vector3.UnitY));
        AssertLight(s_ambient, LightOf(version, [point, sun, spot, beside, far], Vector3.UnitX));

        // A prop gets a point light in its ambient light too, and a spotlight twice.
        AssertLight(new Vector3(0.8f, 0.8f, 0.7f), LightOf(version, [point, sun, spot], Vector3.UnitY, slot: Prop));
    }

    [TestMethod]
    public void Tr4_TakesAShadowBulbFromTheAmbientLight_WhereTheObjectIs()
    {
        GameLight shadow = Bulb(1024.0f, 0.05f) with { Type = LightType.Shadow, Color = Vector3.UnitX, InnerRange = 1024.0f };

        AssertLight(new Vector3(0.1f), LightOf(TRVersion.Game.TR4, [shadow], -Vector3.UnitY));
        AssertLight(new Vector3(0.15f), LightOf(TRVersion.Game.TR4, [shadow with { InnerRange = 0.0f }], -Vector3.UnitY));
        AssertLight(new Vector3(0.15f), LightOf(TRVersion.Game.TR5, [shadow], -Vector3.UnitY));
        AssertLight(Vector3.Zero, LightOf(TRVersion.Game.TR4, [shadow with { Intensity = 1.0f }], Vector3.UnitY));
    }

    [TestMethod]
    public void Tr4_ReadsTheIntensityOfAnEarlierEntry_BehindAFogBulb()
    {
        GameLight fog = Light(LightType.FogBulb) with { Intensity = 0.3f };
        GameLight first = Bulb(1024.0f, 0.1f) with { Color = Vector3.UnitX * 0.5f };
        GameLight second = Bulb(1024.0f, 0.2f) with { Color = Vector3.UnitY };

        // The first light has the 1.0 of the fog bulb, and the second one has the intensity of the first.
        AssertLight(new Vector3(0.7f, 0.3f, 0.2f), LightOf(TRVersion.Game.TR4, [fog, first, second], Vector3.UnitY));
        AssertLight(new Vector3(0.25f, 0.4f, 0.2f), LightOf(TRVersion.Game.TR4, [first, second, fog], Vector3.UnitY));
    }

    [TestMethod]
    public void Tr4_MeasuresEachMeshAsIfItStoodAtTheCenter_AndLaraAtHerTorso()
    {
        var place = new ObjectPlace(Vector3.Zero, new Vector3(0.0f, 256.0f, 0.0f), new WadMoveableId(Creature));
        GameLight light = Bulb(1280.0f, 0.4f);

        Vector3 atCenter = LightOf(TRVersion.Game.TR4, [light], place, meshOrigin: new Vector3(900.0f, 0.0f, 0.0f), position: new Vector3(900.0f, 0.0f, 0.0f), Vector3.UnitY);
        Vector3 lara = LightOf(TRVersion.Game.TR4, [Bulb(1536.0f, 0.4f)], place with { Moveable = WadMoveableId.Lara }, Vector3.Zero, Vector3.Zero, Vector3.UnitY);

        AssertLight(new Vector3(0.6f), atCenter);
        AssertLight(new Vector3(0.6f), lara);
    }

    [TestMethod]
    public void Tr5_HasNoIntensities_AndSoftPointLights()
    {
        GameLight point = Bulb(1024.0f, 0.1f) with { Color = Vector3.UnitX * 0.8f };
        GameLight sun = Light(LightType.Sun) with { Direction = -Vector3.UnitY, Color = Vector3.UnitZ * 0.4f, Intensity = 0.1f };

        AssertLight(new Vector3(0.6f, 0.2f, 0.5f), LightOf(TRVersion.Game.TR5, [point, sun], Vector3.UnitY));
        AssertLight(new Vector3(0.3f, 0.2f, 0.2f), LightOf(TRVersion.Game.TR5, [point, sun], Vector3.UnitX));
    }

    [TestMethod]
    public void TombEngine_UsesTheInnerRange_AndTheIntensityTwice()
    {
        GameLight point = Bulb(1024.0f, 0.5f) with { InnerRange = 512.0f, Color = Vector3.UnitX };
        GameLight spot = point with { Type = LightType.Spot, Direction = Vector3.Normalize(new Vector3(1.0f, -1.0f, 0.0f)), Color = Vector3.UnitY, InnerRange = 1024.0f, InnerCone = 0.8f, OuterCone = 0.6f };
        GameLight sun = Light(LightType.Sun) with { Direction = -Vector3.UnitY, Color = Vector3.UnitZ, Intensity = 0.5f };

        // The cosine to the middle of the spotlight is 0.7071.
        AssertLight(new Vector3(0.2f + (0.25f * 2.0f / 3.0f), 0.2f + (0.25f * 0.5355f), 0.45f), LightOf(TRVersion.Game.TombEngine, [point, spot, sun], Vector3.UnitY));
        AssertLight(new Vector3(2.2f), LightOf(TRVersion.Game.TombEngine, [point with { InnerRange = 1024.0f, Intensity = 3.0f, Color = Vector3.One }], Vector3.UnitY));
    }

    [TestMethod]
    public void TombEngine_TakesAShadowBulbFromTheAmbientLight_ByItsRed()
    {
        GameLight shadow = Bulb(1024.0f, 0.5f) with { Type = LightType.Shadow, InnerRange = 1024.0f, Color = new Vector3(0.2f, 9.0f, 9.0f) };

        // 4 * 0.33 * (0.2 * 0.25 / 2) on the back, and with 0.66 more in front.
        AssertLight(new Vector3(0.2f - 0.033f), LightOf(TRVersion.Game.TombEngine, [shadow], -Vector3.UnitY));
        AssertLight(new Vector3(0.2f - 0.099f), LightOf(TRVersion.Game.TombEngine, [shadow], Vector3.UnitY));
    }

    [TestMethod]
    public void TombEngine_ChoosesTheStrongestEight_AlsoOfNeighbors_ButNotTheirSun()
    {
        ObjectLighting lighting = EngineSpec.Of(TRVersion.Game.TombEngine).Lights.ObjectLighting;
        var place = new ObjectPlace(Vector3.Zero, Vector3.Zero, null);
        GameLight[] lights = [.. Enumerable.Range(1, 10).Select(number => Bulb(1024.0f, number) with { IsOfNeighbor = number > 5 })];
        GameLight sun = Light(LightType.Sun) with { Intensity = 100.0f, IsOfNeighbor = true };

        CollectionAssert.AreEquivalent(lights[2..], lighting.Choose([.. lights, sun], place));

        // Two blocks past its range a light is still taken, because it can reach a part of the object.
        Assert.AreEqual(1, lighting.Choose([Bulb(4096.0f, 1.0f), Bulb(4097.0f, 1.0f)], place).Length);
        Assert.AreEqual(0, lighting.Choose([Bulb(21000.0f, 1.0f) with { OuterRange = 30000.0f }, Light(LightType.FogBulb)], place).Length);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, LightType.Point, 4.0f)]
    [DataRow(TRVersion.Game.TR2X, LightType.Point, 4.0f)]
    [DataRow(TRVersion.Game.TR3X, LightType.Point, 4.0f)]
    [DataRow(TRVersion.Game.TR4, LightType.Point, 4.0f)]
    [DataRow(TRVersion.Game.TRNG, LightType.Shadow, 4.0f)]
    [DataRow(TRVersion.Game.TR5, LightType.Shadow, 8.0f)]
    public void AnIntensityAboveTheHighestOneThatReachesTheGame_LooksLikeThatOne(TRVersion.Game version, LightType type, float highest)
    {
        AssertLight(OfRoom(version, type, highest), OfRoom(version, type, 128.0f));
        AssertLight(OfRoom(version, type, highest), OfRoom(version, type, -128.0f));
        Assert.AreNotEqual(OfRoom(version, type, highest).X, OfRoom(version, type, highest * 0.9f).X, 0.0001f);
    }

    [TestMethod]
    public void TombEngine_HasNoHighestIntensity()
        => Assert.AreEqual(4.0f, (OfRoom(TRVersion.Game.TombEngine, LightType.Point, 16.0f).X - 1.0f) / (OfRoom(TRVersion.Game.TombEngine, LightType.Point, 8.0f).X - 1.0f), 0.001f);

    [TestMethod]
    public void Tr3_CutsTheBrightestBulb_BeforeItIsHalved()
    {
        GameLight bulb = Bulb(1024.0f, 2.0f) with { Color = new Vector3(2.0f, 1.0f, 0.0f) };

        // Color and strength together are 3.0 and 1.5. The game keeps 255 / 128 at most. The ambient light gets the strength of 1.5.
        AssertLight(new Vector3(0.85f + (255.0f / 256.0f), 1.6f, 0.85f), LightOf(TRVersion.Game.TR3X, [bulb], Vector3.UnitY));
    }

    // The light of an object on the floor, from a weak color almost two blocks above it.
    private static Vector3 OfRoom(TRVersion.Game version, LightType type, float intensity)
    {
        Level level = Level.CreateSimpleLevel(version);
        Room room = level.Rooms[0];

        room.Properties.AmbientLight = Vector3.One;
        room.AddObject(level, new LightInstance(type)
        {
            Position = new Vector3(2048.0f, 1920.0f, 2048.0f),
            Color = new Vector3(0.05f),
            Intensity = intensity,
            InnerRange = 0.0f,
            OuterRange = 2.0f,
            IsDynamicallyUsed = true
        });

        LightRules rules = EngineSpec.Of(version).Lights;
        Vector3 at = room.WorldPos + new Vector3(2048.0f, 0.0f, 2048.0f);
        return LightOf(version, new RoomGameLights(room, rules).Lights, new ObjectPlace(at, at, new WadMoveableId(Creature)), at, at, Vector3.UnitY, room.Properties.AmbientLight);
    }

    // A light above the object with a range of two blocks, as seen by a spotlight of any angle below 90 degrees.
    private static GameLight Bulb(float height, float intensity)
        => Light(LightType.Point) with { Position = new Vector3(0.0f, height, 0.0f), Intensity = intensity, OuterRange = 2048.0f, OuterCone = 0.5f, InnerCone = 0.9f };

    private static GameLight Light(LightType type)
        => new(type, Vector3.Zero, Vector3.UnitZ, Vector3.One, 1.0f, 0.0f, 0.0f, 0.0f, 0.0f, false);

    private static Vector3 LightOf(TRVersion.Game version, GameLight[] lights, Vector3 normal, uint slot = Creature)
        => LightOf(version, lights, new ObjectPlace(Vector3.Zero, Vector3.Zero, new WadMoveableId(slot)), Vector3.Zero, Vector3.Zero, normal);

    private static Vector3 LightOf(TRVersion.Game version, IReadOnlyList<GameLight> lights, ObjectPlace place, Vector3 meshOrigin, Vector3 position, Vector3 normal, Vector3? ambient = null)
    {
        ObjectLighting lighting = EngineSpec.Of(version).Lights.ObjectLighting;
        return lighting.OfMesh(ambient ?? s_ambient, lighting.Choose(lights, place), place, meshOrigin).At(position, normal);
    }

    private static void AssertLight(Vector3 expected, Vector3 actual)
        => Assert.AreEqual(0.0f, Vector3.Distance(expected, actual), 0.002f, $"Expected {expected}, but was {actual}.");
}
