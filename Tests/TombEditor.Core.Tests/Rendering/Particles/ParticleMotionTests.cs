#nullable enable

using System;
using TombEditor.Rendering.Particles;

namespace TombEditor.Core.Tests.Rendering.Particles;

/// <summary>The way of a particle after a time is the one that the game gets by going through the ticks.</summary>
[TestClass]
public class ParticleMotionTests
{
    [TestMethod]
    [DataRow(0.5f, 1.2f, 20.0f, 0, DisplayName = "It gets faster until it has its highest speed")]
    [DataRow(0.7f, 0.0f, 15.0f, 0, DisplayName = "It keeps its speed")]
    [DataRow(9.0f, 0.5f, 4.0f, 0, DisplayName = "It starts faster than it may be")]
    [DataRow(256.0f, 1.0f, float.MaxValue, 3, DisplayName = "A drag slows it down")]
    [DataRow(48.0f, 0.0f, float.MaxValue, 4, DisplayName = "Only a drag")]
    [DataRow(1.0f, 0.4f, float.MaxValue, 0, DisplayName = "Without a highest speed")]
    public void TheRiseIsThatOfTheTicks(float speed, float lift, float maxSpeed, int drag)
    {
        float current = speed;
        float height = 0.0f;

        for (int tick = 1; tick < ParticleMotion.MaxTicks; tick++)
        {
            current = MathF.Min(current + lift, maxSpeed);
            current -= drag > 0 ? current / (1 << drag) : 0.0f;
            height += current;

            Assert.AreEqual(height, ParticleMotion.GetRise(speed, lift, maxSpeed, drag, tick), MathF.Max(0.01f, height * 0.0005f), $"Tick {tick}");
        }
    }

    [TestMethod]
    public void WithoutADragTheWayIsAsLongAsTheTime()
        => Assert.AreEqual(50.0f, ParticleMotion.GetSlowedDistance(0, 50));
}
