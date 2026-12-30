#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Rendering.Particles;
using TombLib.LevelData;

namespace TombEditor.Core.Tests.Rendering.Particles;

/// <summary>The flies of a firefly emitter. How far they are from the middle was measured with the rules of the game.</summary>
[TestClass]
public class FireflyParticlesTests
{
    private const int Flies = 20;

    // The time in which a fly shines, gets dark, stays dark and gets bright.
    private const int Cycle = 440;

    [TestMethod]
    [DataRow(0, 114.0f, 17.0f)]
    [DataRow(1, 200.0f, 74.0f)]
    [DataRow(8, 632.0f, 230.0f)]
    public void TheSwarmIsAsWideAsInTheGame(int spread, float side, float height)
    {
        Particle[] flies = [.. Enumerable.Range(0, 60).SelectMany(time => Collect(EmitterEffect.Fireflies, spread, time * 97))];

        Assert.AreEqual(side, MathF.Sqrt(flies.Average(static fly => ((fly.Position.X * fly.Position.X) + (fly.Position.Z * fly.Position.Z)) / 2.0f)), side * 0.2f);
        Assert.AreEqual(height, MathF.Sqrt(flies.Average(static fly => fly.Position.Y * fly.Position.Y)), height * 0.2f);
    }

    [TestMethod]
    [DataRow(EmitterEffect.Fireflies, 0)]
    [DataRow(EmitterEffect.DarkFlies, 1)]
    public void AFlyIsSmallAndFast(EmitterEffect effect, int picture)
    {
        List<Particle> flies = Collect(effect, 2, 1000);
        List<Particle> next = Collect(effect, 2, 1001);

        Assert.AreEqual(Flies, flies.Count);
        Assert.IsTrue(flies.All(fly => fly.Width == 9.0f && fly.Height == 9.0f && fly.Picture == picture));
        Assert.AreEqual(26.0f, flies.Zip(next, static (before, after) => Vector3.Distance(before.Position, after.Position)).Average(), 5.0f);
    }

    // It shines for 100 ticks and is dark for 100.
    [TestMethod]
    [DataRow(EmitterEffect.Fireflies)]
    [DataRow(EmitterEffect.DarkFlies)]
    public void AFlyBlinks(EmitterEffect effect)
    {
        float[][] lights = [.. Enumerable.Range(0, Cycle).Select(tick => Collect(effect, 1, tick).Select(static fly => fly.Color.X).ToArray())];

        for (int fly = 0; fly < Flies; fly++)
        {
            float[] light = [.. lights.Select(flies => flies[fly])];
            Assert.AreEqual(100, light.Count(static value => value == 0.0f), 2);
            Assert.AreEqual(100, light.Count(value => value == light.Max()), 2);
        }

        // They do not blink together.
        Assert.IsTrue(lights.All(static flies => flies.Any(static value => value > 0.0f)));
        CollectionAssert.AreEqual(Collect(effect, 1, 0).Select(static fly => fly.Color).ToArray(), Collect(effect, 1, Cycle).Select(static fly => fly.Color).ToArray());
    }

    private static List<Particle> Collect(EmitterEffect effect, int spread, int tick)
    {
        List<Particle> particles = [];
        FireflyParticles.AddTo(particles, new EmitterLook(effect, Vector3.Zero) { Spread = spread, Color = new Vector3(0.5f) }, tick, 1234);
        return particles;
    }
}
