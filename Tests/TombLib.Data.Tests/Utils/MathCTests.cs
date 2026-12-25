using System.Numerics;

namespace TombLib.Data.Tests.Utils;

/// <summary>The mathematics that the wads and the levels share.</summary>
[TestClass]
public sealed class MathCTests
{
    [TestMethod]
    [DataRow(-90.0f)]
    [DataRow(-89.0f)]
    [DataRow(0.0f)]
    [DataRow(89.0f)]
    [DataRow(90.0f)]
    public void TheAnglesOfAQuaternionMakeTheSameRotation(float pitch)
    {
        foreach (float yaw in new[] { -170.0f, -45.0f, 0.0f, 30.0f, 90.0f, 180.0f })
        {
            foreach (float roll in new[] { -120.0f, 0.0f, 45.0f, 90.0f })
            {
                var rotation = Quaternion.CreateFromYawPitchRoll(MathC.DegToRad(yaw), MathC.DegToRad(pitch), MathC.DegToRad(roll));
                var angles = MathC.QuaternionToEuler(rotation);
                var again = Quaternion.CreateFromYawPitchRoll(angles.Y, angles.X, angles.Z);

                Assert.AreEqual(1.0f, Math.Abs(Quaternion.Dot(rotation, again)), 0.00001f, "Yaw " + yaw + ", pitch " + pitch + ", roll " + roll + ": " + angles);
            }
        }
    }
}
