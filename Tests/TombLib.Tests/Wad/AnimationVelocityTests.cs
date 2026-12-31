using System.Numerics;
using TombLib.Wad;

namespace TombLib.Tests.Wad;

[TestClass]
public sealed class AnimationVelocityTests
{
    [TestMethod]
    public void TheFirstFrameMovesByTheStartVelocity_AndTheLastByTheEndVelocity()
    {
        var start = new Vector3(10.0f, 0.0f, 50.0f);
        var end = new Vector3(-30.0f, 0.0f, -50.0f);

        Assert.AreEqual(start, AnimationVelocity.AtFrame(start, end, 0, 21));
        Assert.AreEqual(end, AnimationVelocity.AtFrame(start, end, 20, 21));
        Assert.AreEqual(new Vector3(-10.0f, 0.0f, 0.0f), AnimationVelocity.AtFrame(start, end, 10, 21));
    }

    [TestMethod]
    [DataRow(2)]
    [DataRow(7)]
    [DataRow(31)]
    [DataRow(181)]
    public void ALoopWithOppositeStartAndEndVelocities_EndsWhereItStarted(int frameCount)
    {
        // A looping animation plays frames 0 to frameCount - 1 and starts over, so one loop sums those frames.
        var start = new Vector3(0.0f, 0.0f, 50.0f);
        var end = -start;
        var travelled = Vector3.Zero;

        for (int frame = 0; frame < frameCount; frame++)
            travelled += AnimationVelocity.AtFrame(start, end, frame, frameCount);

        Assert.AreEqual(0.0f, travelled.Z, 0.001f);
    }

    [TestMethod]
    public void AnAnimationOfOneFrameMovesByTheStartVelocity()
    {
        var start = new Vector3(0.0f, 0.0f, 16.0f);

        Assert.AreEqual(start, AnimationVelocity.AtFrame(start, Vector3.Zero, 0, 1));
    }

    [TestMethod]
    public void AFrameOutsideTheAnimationHoldsTheVelocityOfTheNearestEnd()
    {
        var start = new Vector3(0.0f, 0.0f, 16.0f);
        var end = new Vector3(0.0f, 0.0f, 48.0f);

        Assert.AreEqual(end, AnimationVelocity.AtFrame(start, end, 15, 10));
        Assert.AreEqual(start, AnimationVelocity.AtFrame(start, end, -1, 10));
    }
}
