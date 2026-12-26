using TombLib.LevelData;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.Tests.LevelData.Compilers.TombEngine;

/// <summary>
/// The light effect of a room on a vertex that can have a glow or a movement of its own, from a static mesh that is merged into the room. Its own values
/// stay, and the room gives the others.
/// </summary>
[TestClass]
public class VertexEffectTests
{
    private const float OwnValue = 0.25f;
    private const float RoomValue = 0.5f;

    [TestMethod]
    [DataRow(RoomLightEffect.Movement, 0.0f, 0.0f, 0.0f, RoomValue)]
    [DataRow(RoomLightEffect.Movement, OwnValue, 0.0f, OwnValue, RoomValue)]
    [DataRow(RoomLightEffect.Movement, 0.0f, OwnValue, 0.0f, OwnValue)]
    [DataRow(RoomLightEffect.GlowAndMovement, 0.0f, 0.0f, RoomValue, RoomValue)]
    [DataRow(RoomLightEffect.GlowAndMovement, 0.0f, OwnValue, RoomValue, OwnValue)]
    [DataRow(RoomLightEffect.GlowAndMovement, OwnValue, 0.0f, OwnValue, RoomValue)]
    [DataRow(RoomLightEffect.Glow, 0.0f, OwnValue, RoomValue, OwnValue)]
    [DataRow(RoomLightEffect.Glow, OwnValue, 0.0f, OwnValue, 0.0f)]
    public void ARoomGivesAVertexTheEffectsThatItDoesNotHave(RoomLightEffect effect, float glow, float move, float expectedGlow, float expectedMove)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        var room = new Room(level, 4, 4, level.Settings.DefaultAmbientLight);
        room.Properties.LightEffectStrength = 2;

        TombEngineVertex vertex = new TombEngineVertex { Glow = glow, Move = move }.SetEffects(room, effect);

        Assert.AreEqual(expectedGlow, vertex.Glow, "Glow");
        Assert.AreEqual(expectedMove, vertex.Move, "Move");
    }
}
