using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting;

namespace TombLib.Tests.LevelData.Engines;

/// <summary>
/// What a light does in an engine (<see cref="LightRules"/>) is what the agent answers state, so its baked part must follow the baking that the compilers run
/// (<see cref="RoomGeometry.CalculateLightForVertex"/>), and the ambient light of a room keeps the rule of the editor's ambient light dialog.
/// </summary>
[TestClass]
public class LightRulesTests
{
    private static readonly TRVersion.Game[] s_versions =
    [
        TRVersion.Game.TR1, TRVersion.Game.TR2, TRVersion.Game.TR3, TRVersion.Game.TR4, TRVersion.Game.TR5,
        TRVersion.Game.TR1X, TRVersion.Game.TR2X, TRVersion.Game.TR3X, TRVersion.Game.TRNG, TRVersion.Game.TombEngine
    ];

    [TestMethod]
    public void ALightIsSaidToBeBakedExactlyWhenTheBakingGivesAFaceBelowItLight()
    {
        var level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        // A corner of a sector, where an effect light reaches too.
        var vertex = new Vector3(1024.0f, 0.0f, 1024.0f);

        foreach (LightType type in Enum.GetValues<LightType>())
        {
            // Right above the vertex, pointing down, unobstructed: every type that bakes at all lights the vertex.
            var light = new LightInstance(type)
            {
                Position = vertex + new Vector3(0.0f, 256.0f, 0.0f),
                Intensity = 1.0f,
                RotationX = -90.0f,
                IsObstructedByRoomGeometry = false
            };

            Vector3 baked = RoomGeometry.CalculateLightForVertex(room, light, vertex, Vector3.UnitY, true, false);

            Assert.AreEqual(baked != Vector3.Zero, LightTypeTraits.IsBaked(type), $"{type}: baked light {baked}.");
        }
    }

    [TestMethod]
    public void ATypeThatIsNeitherBakedNorGivenToTheGameIsUnavailable_AndSaysSo()
    {
        foreach (LightType type in Enum.GetValues<LightType>())
        {
            foreach (TRVersion.Game version in s_versions)
            {
                LightRules rules = EngineSpec.Of(version).Lights;

                Assert.AreEqual(LightTypeTraits.IsBaked(type) || rules.LightsMoveables(type), rules.IsAvailable(type), $"{type} in {version}");

                if (!rules.IsAvailable(type) || (!rules.LightsMoveables(type) && type != LightType.Effect))
                    Assert.IsTrue(LightNotes.For(type, version).Count > 0, $"{type} in {version} tells what the game version leaves out.");
            }
        }

        Assert.IsFalse(EngineSpec.Of(TRVersion.Game.TR3X).Lights.IsAvailable(LightType.FogBulb), "A TRX version follows its native game.");
        Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TRNG).Lights.IsAvailable(LightType.FogBulb), "TRNG follows TR4.");
    }

    [TestMethod]
    public void TheAmbientLightOfAGrayOnlyVersionIsItsBrightnessAsAGrayNoBrighterThanOne()
    {
        var bright = new Vector3(2.0f, 1.5f, 0.5f);

        foreach (TRVersion.Game version in new[] { TRVersion.Game.TR1, TRVersion.Game.TR2, TRVersion.Game.TR2X })
        {
            Vector3 stored = RoomAmbientLight.ForVersion(bright, version);

            Assert.AreEqual(stored.X, stored.Y, version.ToString());
            Assert.AreEqual(stored.Y, stored.Z, version.ToString());
            Assert.AreEqual(1.0f, stored.X, version + ": the brightness is clamped to 1.");
            Assert.AreEqual(0.1f, RoomAmbientLight.ForVersion(new Vector3(0.1f), version).X, 0.0001f, version + ": a gray stays.");
        }

        foreach (TRVersion.Game version in new[] { TRVersion.Game.TR3, TRVersion.Game.TR4, TRVersion.Game.TRNG, TRVersion.Game.TombEngine })
            Assert.AreEqual(bright, RoomAmbientLight.ForVersion(bright, version), version + " keeps the color.");
    }
}
