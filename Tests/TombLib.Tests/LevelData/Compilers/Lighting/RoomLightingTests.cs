using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Lighting;

namespace TombLib.Tests.LevelData.Compilers.Lighting;

/// <summary>
/// The water scheme of a room, a row of a table in TR4 and TR5 that says how strongly its light shimmers and its vertices move. Rows 2 to 4 shimmer more
/// and more without a movement. From row 5 on, each strength of the movement has four rows with a rising shimmer. Row 1 makes the engines draw white.
/// </summary>
[TestClass]
public class RoomLightingTests
{
    [TestMethod]
    [DataRow(RoomLightEffect.Glow)]
    [DataRow(RoomLightEffect.Mist)]
    public void TheShimmerOfARoom_GetsBrighterWithEveryStrength(RoomLightEffect effect)
    {
        byte[] schemes = [.. Enumerable.Range(0, 5).Select(strength => SchemeOf(effect, strength))];

        // Row 8 swings as widely as row 4 and is brighter. No row swings wider, and row 5 only swings a quarter as wide.
        CollectionAssert.AreEqual(new byte[] { 0, 2, 3, 4, 8 }, schemes);
    }

    [TestMethod]
    public void AMovingRoom_HasTheRowOfItsStrengthWithTheWeakestShimmer()
    {
        byte[] schemes = [.. Enumerable.Range(1, 4).Select(strength => SchemeOf(RoomLightEffect.GlowAndMovement, strength))];

        CollectionAssert.AreEqual(new byte[] { 5, 10, 15, 20 }, schemes);
    }

    [TestMethod]
    [DataRow(RoomLightEffect.Default)]
    [DataRow(RoomLightEffect.Reflection)]
    [DataRow(RoomLightEffect.Mist)]
    public void ARoomAboveWater_NeverHasTheRowThatIsDrawnWhite(RoomLightEffect effect)
    {
        for (int waterStrength = 0; waterStrength <= 4; waterStrength++)
        {
            for (int strength = 0; strength <= 4; strength++)
            {
                byte expected = (byte)(waterStrength * 4 + strength);
                byte scheme = SchemeOf(effect, strength, waterStrength);

                Assert.AreEqual(expected == 1 ? 2 : expected, scheme, $"Water {waterStrength}, room {strength}");
            }
        }
    }

    // Gets the scheme of a dry room, above a room of water when that has a strength.
    private static byte SchemeOf(RoomLightEffect effect, int strength, int? waterStrength = null)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 6);

        hall.Room.Properties.LightEffect = effect;
        hall.Room.Properties.LightEffectStrength = (byte)strength;

        if (waterStrength is int water)
        {
            RoomBuilder pool = builder.AddRoom("Pool", 6, 6, new VectorInt3(0, -1024, 0), ceiling: 1024);

            pool.Room.Properties.Type = RoomType.Water;
            pool.Room.Properties.LightEffectStrength = (byte)water;
            hall.Portal(new RectangleInt2(1, 1, 4, 4), PortalDirection.Floor, pool.Room);
        }

        builder.Build();
        return RoomLighting.Of(hall.Room, hall.Room.Portals, waterGlows: true).WaterScheme;
    }
}
