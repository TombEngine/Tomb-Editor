#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Rendering.Particles;
using TombLib.LevelData;

namespace TombEditor.Core.Tests.Rendering.Particles;

/// <summary>The drops and the mist of a waterfall. The numbers are those of the game, which counts in ticks and has a speed of 120 / 32 more units with each tick.</summary>
[TestClass]
public class WaterfallParticlesTests
{
    private const int Seed = 1234;

    [TestMethod]
    [DataRow(25.6f, 1)]
    [DataRow(1024.0f, 3)]
    [DataRow(10752.0f, 23)]
    public void ATickSendsOutADropForEvery480Units(float width, int drops)
    {
        List<Particle> particles = Collect(width, 500, 16384.0f);
        int[] ages = [.. particles.Where(IsDrop).GroupBy(static particle => particle.Age).Select(static group => group.Count())];

        // The slowest drop needs 93 ticks for sixteen sectors.
        Assert.IsTrue(ages.Length is >= 90 and <= 93, $"{ages.Length}");
        Assert.IsTrue(ages.Count(count => count == drops) >= 90);
    }

    [TestMethod]
    [DataRow(100.0f)]
    [DataRow(1024.0f)]
    [DataRow(16384.0f)]
    public void ADropEndsAtItsDepthAndLeavesMist(float depth)
    {
        for (int tick = 480; tick < 500; tick++)
        {
            List<Particle> particles = Collect(4096.0f, tick, depth);
            float lastStep = 3.75f * WaterfallParticles.GetFallTicks(0.0f, depth);

            Assert.IsTrue(particles.Where(IsDrop).All(drop => -drop.Position.Y < depth + lastStep + 2.0f));

            Particle[] mist = [.. particles.Where(static particle => !IsDrop(particle))];
            Assert.IsTrue(mist.Length > 0);
            Assert.IsTrue(mist.All(cloud => cloud.Position.Y > -depth - lastStep && cloud.Position.Y < -depth + 120.0f), $"{mist[0]}");
        }
    }

    [TestMethod]
    public void ADropFallsFasterAndFasterAndFliesForwards()
    {
        Particle[] drops = [.. Collect(25.6f, 500, 16384.0f).Where(IsDrop).OrderBy(static drop => drop.Age)];

        Assert.AreEqual(12.5f, drops[0].Position.Z, 0.01f);
        Assert.AreEqual(12.5f * 50.0f, drops[49].Position.Z, 0.01f);

        // Fifty ticks: 3.75 * 50 * 51 / 2, and up to half a unit more in each tick.
        Assert.IsTrue(-drops[49].Position.Y is >= 4781.0f and <= 4807.0f, $"{drops[49]}");
    }

    [TestMethod]
    public void WithoutADepthOnlyMistIsThere()
    {
        List<Particle> particles = Collect(1024.0f, 500, 0.0f);
        Assert.IsTrue(particles.Count > 0 && particles.All(static particle => !IsDrop(particle)));
    }

    [TestMethod]
    public void NothingComesOutOfAWall()
    {
        // The left half of the row is in a wall.
        List<Particle> particles = Collect(1024.0f, 500, -1.0f, 2000.0f);
        Assert.IsTrue(particles.Count > 0 && particles.All(static particle => particle.Position.X >= 0.0f));
    }

    [TestMethod]
    public void TheWaterHasTheColorOfTheObject()
    {
        // A quarter of the color, and up to 8 parts of 255 more or less.
        Particle[] drops = [.. Collect(1024.0f, 500, 2000.0f).Where(IsDrop)];
        Assert.IsTrue(drops.All(static drop => drop.Color.X > 0.21f && drop.Color.X < 0.29f && drop.Color.Z < 0.04f), $"{drops[0]}");
    }

    // The game has no more particles than these, and the view is as fast after a day as at the start.
    [TestMethod]
    [DataRow(10752.0f, 500)]
    [DataRow(10752.0f, 30 * 60 * 60 * 24)]
    [DataRow(32767.0f * 256.0f, 500)]
    public void TheNumberOfParticlesHasALimit(float width, int tick)
        => Assert.IsTrue(Collect(width, tick, 18560.0f).Count is > 2000 and <= 8192);

    [TestMethod]
    public void ATimeAlwaysShowsTheSame()
    {
        CollectionAssert.AreEqual(Collect(1024.0f, 500, 3000.0f), Collect(1024.0f, 500, 3000.0f));
        CollectionAssert.AreNotEqual(Collect(1024.0f, 500, 3000.0f), Collect(1024.0f, 501, 3000.0f));
    }

    // The object has no blue, which only the mist adds.
    private static bool IsDrop(Particle particle)
        => particle.Color.Z < particle.Color.X * 0.2f;

    private static List<Particle> Collect(float width, int tick, params float[] depths)
    {
        var look = new EmitterLook(EmitterEffect.Waterfall, Vector3.Zero)
        {
            Waterfall = new EmitterWaterfall(width, Vector3.UnitX, Vector3.UnitZ * 12.5f, HasLargeDrops: false),
            Color = new Vector3(1.0f, 0.5f, 0.0f)
        };

        List<Particle> particles = [];
        float deepest = depths.Max();
        float share = MathF.Min(1.0f, WaterfallParticles.MaxParticles / (float)WaterfallParticles.GetCount(width, deepest));
        WaterfallParticles.AddTo(particles, look, depths, deepest, share, tick, Seed);
        return particles;
    }
}
