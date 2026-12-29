using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting.Fog;

namespace TombLib.Data.Tests.LevelData.Lighting;

/// <summary>The fog bulb that a light becomes in the game (<see cref="FogBulb.FromLight"/>), with the numbers that the compilers write.</summary>
[TestClass]
public class FogBulbTests
{
    private static readonly Vector3 s_scriptColor = new(0.2f, 0.4f, 0.6f);

    [TestMethod]
    [DataRow(0.5f, 64.0f / 255.0f)]
    [DataRow(1.0f, 128.0f / 255.0f)]
    [DataRow(2.0f, 1.0f)]
    [DataRow(5.0f, 1.0f)]
    public void Tr4_TakesTheStrengthFromTheIntensityAndTheColorFromTheScript(float intensity, float strength)
    {
        foreach (TRVersion.Game version in new[] { TRVersion.Game.TR4, TRVersion.Game.TRNG, TRVersion.Game.TRNGCE })
        {
            FogBulb bulb = Convert(version, light => light.Intensity = intensity)!.Value;

            Assert.AreEqual(strength, bulb.Strength, 0.0001f);
            Assert.AreEqual(s_scriptColor, bulb.Color);
            Assert.AreEqual(3.0f * Level.SectorSizeUnit, bulb.Radius);
        }
    }

    [TestMethod]
    // (90 - 0.5 * 65535 / 1024) * 0.8 + 0.2 = 46.6; the highest intensity stops at 14.
    [DataRow(0.0f, 72.2f)]
    [DataRow(0.5f, 46.6004f)]
    [DataRow(2.0f, 14.0f)]
    public void Tr5_TakesTheStrengthFromTheIntensityAndHasItsOwnColor(float intensity, float divisor)
    {
        FogBulb bulb = Convert(TRVersion.Game.TR5, light => light.Intensity = intensity)!.Value;

        Assert.AreEqual(1.0f / (divisor * 255.0f), bulb.Strength, 0.0000001f);

        // 1.0, 0.5 and 0.25 as the bytes that the compiler writes.
        Assert.AreEqual(new Vector3(128.0f, 64.0f, 32.0f) / 255.0f, bulb.Color);
    }

    [TestMethod]
    public void TombEngine_GetsThinnerWithTheRadius()
    {
        FogBulb bulb = Convert(TRVersion.Game.TombEngine, light => light.Intensity = 0.5f)!.Value;

        Assert.AreEqual(0.5f * 256.0f / 3072.0f / 255.0f, bulb.Strength, 0.0000001f);
        Assert.AreEqual(new Vector3(1.0f, 0.5f, 0.25f), bulb.Color);
    }

    [TestMethod]
    public void ALightThatTheGameDoesNotGetIsNoBulb()
    {
        foreach (TRVersion.Game version in TRVersion.AllVersions)
        {
            Assert.AreEqual(EngineSpec.Of(version).Fog.HasBulbs, Convert(version, _ => { }) is not null, version.ToString());
            Assert.AreEqual(EngineSpec.Of(version).Lights.IsAvailable(LightType.FogBulb), EngineSpec.Of(version).Fog.HasBulbs, version.ToString());

            Assert.IsNull(Convert(version, light => light.Enabled = false), version.ToString());
            Assert.IsNull(Convert(version, light => light.IsDynamicallyUsed = false), version.ToString());
            Assert.IsNull(Convert(version, light => light.OuterRange = 0.0f), version.ToString());
            Assert.IsNull(Convert(version, light => light.Type = LightType.Point), version.ToString());
        }

        Assert.IsNull(Convert(TRVersion.Game.TR4, light => light.Intensity = 0.0f));
        Assert.IsNull(Convert(TRVersion.Game.TombEngine, light => light.Intensity = 0.0f));
        Assert.IsNull(Convert(TRVersion.Game.TR5, light => light.Color = Vector3.Zero));
        Assert.IsNull(Convert(TRVersion.Game.TombEngine, light => light.Color = Vector3.Zero));
        Assert.IsNotNull(Convert(TRVersion.Game.TR4, light => light.Color = Vector3.Zero), "TR4 does not look at the color of a bulb.");
    }

    [TestMethod]
    public void TheCenterIsInTheWorld()
    {
        var level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        level.Rooms[0].Position = new VectorInt3(3, 256, 5);
        var light = CreateLight();
        light.Position = new Vector3(1024.0f, 512.0f, 2048.0f);
        level.Rooms[0].AddObject(level, light);

        Assert.AreEqual(new Vector3(4096.0f, 768.0f, 7168.0f), FogBulb.FromLight(light, level.Settings.Engine, Vector3.Zero)!.Value.Center);
    }

    private static FogBulb? Convert(TRVersion.Game version, Action<LightInstance> change)
    {
        var level = Level.CreateSimpleLevel(version);
        LightInstance light = CreateLight();
        change(light);
        level.Rooms[0].AddObject(level, light);
        return FogBulb.FromLight(light, level.Settings.Engine, s_scriptColor);
    }

    private static LightInstance CreateLight()
        => new(LightType.FogBulb) { Color = new Vector3(1.0f, 0.5f, 0.25f), Intensity = 0.5f, InnerRange = 1.0f, OuterRange = 3.0f };
}
