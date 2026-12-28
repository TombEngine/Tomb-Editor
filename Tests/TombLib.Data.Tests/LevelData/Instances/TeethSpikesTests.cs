using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData.Instances;

/// <summary>Where the editor shows teeth spikes: as the classic games place them by their OCB.</summary>
[TestClass]
public class TeethSpikesTests
{
    private const uint SpikesOfTr4 = 132;
    private const uint SpikesOfTr5 = 117;

    // A point that every rotation moves.
    private static readonly Vector3 s_pointOfModel = new(100.0f, 700.0f, -30.0f);

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, SpikesOfTr4)]
    [DataRow(TRVersion.Game.TRNG, SpikesOfTr4)]
    [DataRow(TRVersion.Game.TR5, SpikesOfTr5)]
    public void SpikesStandWhereTheGamePutsThem(TRVersion.Game game, uint slot)
    {
        for (int ocb = 0; ocb < 64; ocb++)
        {
            foreach (float rotationY in (float[])[0.0f, 90.0f, 215.0f])
            {
                MoveableInstance spikes = Place(game, slot, (short)ocb, rotationY);
                Vector3 expected = PlaceAsInTheGame(s_pointOfModel, spikes.WorldPosition, ocb, rotationY);
                Vector3 shown = Vector3.Transform(s_pointOfModel, spikes.GameObjectMatrix);

                Assert.IsTrue(Vector3.Distance(expected, shown) < 0.1f, $"OCB {ocb}, rotation {rotationY}: {expected} in the game, {shown} here.");

                Vector3 expectedForLight = PlaceAsInTheGame(s_pointOfModel, spikes.WorldPosition, ocb, rotationY, isForLight: true);
                Vector3 forLight = spikes.GetGameLightCenter(s_pointOfModel);

                Assert.IsTrue(Vector3.Distance(expectedForLight, forLight) < 0.1f, $"The point for the lights, OCB {ocb}, rotation {rotationY}: {expectedForLight} in the game, {forLight} here.");
            }
        }
    }

    [TestMethod]
    [DataRow(0, 0.0f, -1.0f, 0.0f, DisplayName = "0: down from the ceiling")]
    [DataRow(4, 0.0f, 1.0f, 0.0f, DisplayName = "4: up from the floor")]
    [DataRow(2, -1.0f, 0.0f, 0.0f, DisplayName = "2: out of the wall at +X")]
    [DataRow(6, 1.0f, 0.0f, 0.0f, DisplayName = "6: out of the wall at -X")]
    [DataRow(10, 0.0f, 0.0f, 1.0f, DisplayName = "10: out of the wall at -Z")]
    [DataRow(14, 0.0f, 0.0f, -1.0f, DisplayName = "14: out of the wall at +Z")]
    [DataRow(20, 0.0f, 1.0f, 0.0f, DisplayName = "20: up from the floor, and they stay out")]
    public void SpikesPointIntoTheirSector(int ocb, float x, float y, float z)
    {
        MoveableInstance spikes = Place(TRVersion.Game.TR4, SpikesOfTr4, (short)ocb, 0.0f);
        Vector3 direction = Vector3.TransformNormal(Vector3.UnitY, spikes.GameObjectMatrix);

        Assert.IsTrue(Vector3.Distance(new Vector3(x, y, z), direction) < 0.001f, $"They point to {direction}.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 133u, DisplayName = "Another moveable of TR4")]
    [DataRow(TRVersion.Game.TR5, SpikesOfTr4, DisplayName = "The slot of TR4 in TR5")]
    [DataRow(TRVersion.Game.TombEngine, 341u, DisplayName = "The spikes of Tomb Engine, which keep their rotation in the level")]
    [DataRow(TRVersion.Game.TR2, SpikesOfTr4, DisplayName = "The slot of TR4 in TR2")]
    public void EveryOtherMoveableStandsAsItIsPlaced(TRVersion.Game game, uint slot)
    {
        MoveableInstance moveable = Place(game, slot, 2, 90.0f);

        Assert.AreEqual(moveable.ObjectMatrix, moveable.GameObjectMatrix);
        Assert.AreEqual(moveable.RotationMatrix, moveable.GameRotationMatrix);
        Assert.AreEqual(Vector3.Transform(s_pointOfModel, moveable.ObjectMatrix), moveable.GetGameLightCenter(s_pointOfModel));
    }

    [TestMethod]
    public void TheObjectItselfStaysWhereItIs()
    {
        MoveableInstance spikes = Place(TRVersion.Game.TR4, SpikesOfTr4, 2, 90.0f);
        Vector3 position = spikes.Position;
        Matrix4x4 matrix = spikes.ObjectMatrix;

        _ = spikes.GameObjectMatrix;

        Assert.AreEqual(position, spikes.Position);
        Assert.AreEqual(90.0f, spikes.RotationY);
        Assert.AreEqual(matrix, spikes.ObjectMatrix);
    }

    private static MoveableInstance Place(TRVersion.Game game, uint slot, short ocb, float rotationY)
        => new LevelBuilder(game).AddRoom("Room", 5, 5).Add(new MoveableInstance
        {
            WadObjectId = new WadMoveableId(slot),
            Ocb = ocb,
            RotationY = rotationY,
            Position = new Vector3(1536.0f, 256.0f, 2560.0f)
        });

    // What the game does, in its own coordinates, where Y points down: it changes the place and the angles when the level starts, and draws with a rotation about X, one about Z and one about Y.
    // For the point that the lights reach, the order is Y, X and Z.
    private static Vector3 PlaceAsInTheGame(Vector3 point, Vector3 position, int ocb, float rotationY, bool isForLight = false)
    {
        int[] angles = [-0x8000, -0x6000, -0x4000, -0x2000, 0, 0x2000, 0x4000, 0x6000];
        int[] sides = [0, 0, 0x200, 0, 0, 0, -0x200, 0];
        int[] heights = [-0x400, 0, -0x200, 0, 0, 0, -0x200, 0];
        int direction = ocb & 7;

        double x = position.X, y = -position.Y + heights[direction], z = position.Z;
        double angleX = 0.0, angleY = rotationY * Math.PI / 180.0, angleZ = 0.0;
        double angle = angles[direction] * Math.PI / 0x8000;

        if ((ocb & 8) != 0)
        {
            angleX = angle;
            angleY = Math.PI / 2.0;
            z -= sides[direction];
        }
        else
        {
            angleZ = angle;
            x += sides[direction];
        }

        double px = point.X, py = -point.Y, pz = point.Z;

        if (!isForLight)
            TurnAboutY();

        (px, py) = (px * Math.Cos(angleZ) - py * Math.Sin(angleZ), px * Math.Sin(angleZ) + py * Math.Cos(angleZ));
        (py, pz) = (py * Math.Cos(angleX) - pz * Math.Sin(angleX), py * Math.Sin(angleX) + pz * Math.Cos(angleX));

        if (isForLight)
            TurnAboutY();

        return new Vector3((float)(x + px), (float)-(y + py), (float)(z + pz));

        void TurnAboutY()
            => (px, pz) = (px * Math.Cos(angleY) + pz * Math.Sin(angleY), pz * Math.Cos(angleY) - px * Math.Sin(angleY));
    }
}
