#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Core.Tests.Rendering.Emitters;
using TombEditor.Rendering.Particles;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Core.Tests.Rendering.Particles;

/// <summary>The particles of the emitters are a function of the time and the emitter.</summary>
[TestClass]
public class EmitterParticlesTests
{
    private const int Seed = 1234;

    private static readonly EmitterJet s_bursts = new(Vector3.UnitX, 150, 213, 60, 123);

    [TestMethod]
    public void ATickStartsAtItsTimeAndNotBefore()
    {
        for (int tick = 0; tick < 200; tick++)
        {
            Assert.AreEqual(tick, EmitterParticles.GetTick(EmitterParticles.GetStart(tick)));
            Assert.AreEqual(tick, EmitterParticles.GetTick(EmitterParticles.GetStart(tick + 1) - TimeSpan.FromTicks(1)));
        }
    }

    [TestMethod]
    [DynamicData(nameof(Effects), DynamicDataSourceType.Method)]
    public void ATimeAlwaysShowsTheSame(EmitterStyle style, EmitterLook look)
    {
        CollectionAssert.AreEqual(Collect(style, look, 500), Collect(style, look, 500));
        CollectionAssert.AreNotEqual(Collect(style, look, 500), Collect(style, look, 501));
    }

    [TestMethod]
    [DynamicData(nameof(Effects), DynamicDataSourceType.Method)]
    public void AStillPictureShowsTheWholeEffect(EmitterStyle style, EmitterLook look)
    {
        List<Particle> still = Collect(style, look, null);

        Assert.IsTrue(still.Count >= 4, $"{still.Count} particles.");
        CollectionAssert.AreEqual(still, Collect(style, look, null));
    }

    [TestMethod]
    [DynamicData(nameof(Effects), DynamicDataSourceType.Method)]
    public void EveryParticleIsNearAndHasASizeAndAColor(EmitterStyle style, EmitterLook look)
    {
        // Also before the time starts, and long after.
        foreach (int tick in Enumerable.Range(-150, 450).Append(int.MaxValue / 4))
        {
            foreach (Particle particle in Collect(style, look, tick))
            {
                Assert.IsTrue(particle.Width is > 0.0f and < 2048.0f && particle.Height is > 0.0f and < 2048.0f, $"{tick}: {particle}");
                Assert.IsTrue(particle.Position.Length() < (style == EmitterStyle.Tr5 && look.Jet is { IsSteady: true } ? 5700.0f : 4096.0f), $"{tick}: {particle}");
                Assert.IsTrue(particle.Age is > 0.0f and < 1.0f, $"{tick}: {particle}");
                Assert.IsTrue(Vector3.Clamp(particle.Color, Vector3.Zero, Vector3.One) == particle.Color, $"{tick}: {particle}");
            }
        }
    }

    [TestMethod]
    public void AFireGoesOutOfNothingAndBack()
    {
        // The flames of a fire do not jump: in one tick, a particle moves no further than its highest speed lets it.
        ParticleRecipe flame = FireRecipes.OfTr4[1];
        var random = new ParticleRandom(Seed, 1);
        ParticleLife life = flame.Create(ref random);

        for (int age = 2; age < life.Length; age++)
        {
            Assert.IsTrue(Vector3.Distance(life.At(age).Position, life.At(age - 1).Position) < 30.0f);
            Assert.IsTrue(life.At(age).Position.Y > life.At(age - 1).Position.Y);
            Assert.IsTrue(life.At(age).Width < life.At(age - 1).Width);
        }

        Assert.IsTrue(life.At(life.Length - 1).Color.X < 0.2f, "At the end it is almost dark.");
    }

    [TestMethod]
    public void TheSizeOfAFireScalesItAsAWhole()
    {
        List<Particle> big = Collect(EmitterStyle.Tr4, new EmitterLook(EmitterEffect.Fire, Vector3.Zero), 500);
        List<Particle> small = Collect(EmitterStyle.Tr4, new EmitterLook(EmitterEffect.Fire, Vector3.Zero, 0.25f), 500);

        Assert.AreEqual(big.Count, small.Count);

        for (int index = 0; index < big.Count; index++)
        {
            Assert.AreEqual(big[index].Width / 4.0f, small[index].Width);
            Assert.AreEqual(big[index].Position / 4.0f, small[index].Position);
        }
    }

    [TestMethod]
    [DataRow(EmitterStyle.Tr3, false)]
    [DataRow(EmitterStyle.Tr4, true)]
    [DataRow(EmitterStyle.TombEngine, true)]
    public void TheFiresOfTheLaterGamesFlickerTogether(EmitterStyle style, bool together)
    {
        var look = new EmitterLook(EmitterEffect.Fire, Vector3.Zero);
        Assert.AreEqual(together, Collect(style, look, 500, 1).SequenceEqual(Collect(style, look, 500, 2)));
    }

    [TestMethod]
    public void AJetBlowsInItsDirectionAndRests()
    {
        var look = new EmitterLook(EmitterEffect.FlameJet, Vector3.Zero, 1.0f, s_bursts);
        float[] reaches = Enumerable.Range(0, 1000).Select(tick => Collect(EmitterStyle.Tr4, look, tick).Max(static particle => particle.Position.X)).ToArray();

        Assert.IsTrue(reaches.Max() > 1024.0f, "The jet reaches more than a sector far.");
        Assert.IsTrue(reaches.Min() < 64.0f, "In the pause only the small fire is left.");
        Assert.IsTrue(Collect(EmitterStyle.Tr4, look, null).Max(static particle => particle.Position.X) > 512.0f, "A still picture shows a burst.");
        Assert.IsTrue(Enumerable.Range(0, 1000).All(tick => Collect(EmitterStyle.Tr4, look, tick).Min(static particle => particle.Position.X) > -128.0f));
    }

    [TestMethod]
    public void ASteadyJetNeverRests()
    {
        var look = new EmitterLook(EmitterEffect.FlameJet, Vector3.Zero, 1.0f, EmitterJet.Steady(-Vector3.UnitZ));

        Assert.IsTrue(Enumerable.Range(0, 1000).All(tick => Collect(EmitterStyle.Tr4, look, tick).Min(static particle => particle.Position.Z) < -384.0f));
        Assert.AreEqual(0.0f, JetParticles.GetPilotLight(look.Jet!.Value, 100, Seed));
    }

    [TestMethod]
    [DataRow(EmitterStyle.Tr4, EmitterEffect.Steam)]
    [DataRow(EmitterStyle.Tr5, EmitterEffect.Steam)]
    [DataRow(EmitterStyle.TombEngine, EmitterEffect.WhiteSmoke)]
    [DataRow(EmitterStyle.TombEngine, EmitterEffect.BlackSmoke)]
    [DataRow(EmitterStyle.TombEngine, EmitterEffect.Steam)]
    public void SmokeRisesInThePausesOfItsJet(EmitterStyle style, EmitterEffect effect)
    {
        var jet = new EmitterJet(Vector3.UnitX, 30, 93, 120, 120);
        var rhythm = new JetRhythm(jet, Seed);
        List<Particle> usual = Collect(style, new EmitterLook(effect, Vector3.Zero), 500);

        for (int tick = 0; tick < 1000; tick++)
        {
            List<Particle> particles = Collect(style, new EmitterLook(effect, Vector3.Zero, 1.0f, jet), tick);
            Assert.IsTrue(particles.Count > 0, $"Nothing at {tick}.");

            // By then, the jet of the last burst is gone, and all that is there was sent out in the pause.
            if (rhythm.Blows(tick, out int since) || since < 70)
                continue;

            Assert.IsTrue(Math.Abs(particles.Count - usual.Count) <= 2, $"{tick}: {particles.Count} particles instead of {usual.Count}.");
            Assert.IsTrue(particles.All(static particle => MathF.Abs(particle.Position.X) < 100.0f), $"{tick}");
            Assert.IsTrue(particles.Max(static particle => particle.Color.X) > usual.Max(static particle => particle.Color.X) / 2.0f, $"{tick}");
        }
    }

    [TestMethod]
    public void NoSmokeRisesWhileTheJetBlows()
    {
        var jet = new EmitterJet(Vector3.UnitX, 93, 93, 1, 1);
        var rhythm = new JetRhythm(jet, Seed);
        int tick = Enumerable.Range(0, 200).First(tick => rhythm.Blows(tick, out int since) && since == 80);

        List<Particle> particles = Collect(EmitterStyle.Tr4, new EmitterLook(EmitterEffect.Steam, Vector3.Zero, 1.0f, jet), tick);
        Assert.IsTrue(particles.Count is > 10 and <= 24, $"{particles.Count} particles.");
    }

    // The furthest way of a particle, as the game gets it by going through the ticks with its own numbers.
    [TestMethod]
    [DataRow(EmitterStyle.Tr4, 0, 1487.0f)]
    [DataRow(EmitterStyle.Tr4, 45, 1487.0f)]
    [DataRow(EmitterStyle.Tr5, 0, 5637.0f)]
    [DataRow(EmitterStyle.Tr5, 45, 1174.0f)]
    [DataRow(EmitterStyle.TombEngine, 0, 1522.0f)]
    public void SteamBlowsAsFarAsInItsGame(EmitterStyle style, int pause, float most)
    {
        var jet = pause == 0 ? EmitterJet.Steady(Vector3.UnitX) : new EmitterJet(Vector3.UnitX, 60, 60, pause, pause);
        var look = new EmitterLook(EmitterEffect.Steam, Vector3.Zero, 1.0f, jet);
        float furthest = Enumerable.Range(0, 6000).SelectMany(tick => Collect(style, look, tick)).Max(static particle => particle.Position.X);

        Assert.IsTrue(furthest <= most && furthest > most * 0.95f, $"{furthest}");
    }

    // The highest way of a particle, as the game gets it by going through the ticks with its own numbers. It rounds each step up, and here nothing is rounded.
    [TestMethod]
    [DataRow(EmitterStyle.Tr4, EmitterEffect.Steam, 0, 241.0f)]
    [DataRow(EmitterStyle.Tr4, EmitterEffect.Steam, null, 369.0f)]
    [DataRow(EmitterStyle.Tr4, EmitterEffect.WhiteSmoke, null, 421.0f)]
    [DataRow(EmitterStyle.TombEngine, EmitterEffect.Steam, 0, 253.0f)]
    [DataRow(EmitterStyle.TombEngine, EmitterEffect.WhiteSmoke, 0, 253.0f)]
    [DataRow(EmitterStyle.TombEngine, EmitterEffect.Steam, null, 544.0f)]
    [DataRow(EmitterStyle.TombEngine, EmitterEffect.BlackSmoke, null, 508.0f)]
    [DataRow(EmitterStyle.Tr3, EmitterEffect.FlameGrid, null, 501.0f)]
    [DataRow(EmitterStyle.Tr4, EmitterEffect.FlameGrid, null, 627.0f)]
    [DataRow(EmitterStyle.Tr5, EmitterEffect.FlameGrid, null, 501.0f)]
    [DataRow(EmitterStyle.TombEngine, EmitterEffect.FlameGrid, null, 595.0f)]
    [DataRow(EmitterStyle.Tr4, EmitterEffect.MovingFire, null, 254.0f)]
    [DataRow(EmitterStyle.TombEngine, EmitterEffect.MovingFire, null, 430.0f)]
    public void AnEffectRisesAsHighAsInItsGame(EmitterStyle style, EmitterEffect effect, int? pause, float most)
    {
        var look = new EmitterLook(effect, Vector3.Zero, 1.0f, pause is null ? null : EmitterJet.Steady(Vector3.UnitX));
        float highest = Enumerable.Range(0, 6000).SelectMany(tick => Collect(style, look, tick)).Max(static particle => particle.Position.Y);

        Assert.IsTrue(highest <= most && highest > most * 0.87f, $"{highest}");
    }

    [TestMethod]
    public void TheSteadySteamOfTheFifthGameGrowsWithItsForceAndIsThin()
    {
        var look = new EmitterLook(EmitterEffect.Steam, Vector3.Zero, 1.0f, EmitterJet.Steady(Vector3.UnitX));
        List<Particle> particles = Enumerable.Range(0, 2000).SelectMany(tick => Collect(EmitterStyle.Tr5, look, tick)).ToList();

        // It sends out a particle in every other tick, which lives sixteen to nineteen ticks.
        Assert.IsTrue(particles.Count / 2000.0f is > 7.5f and < 9.0f, $"{particles.Count / 2000.0f} particles at a time.");
        Assert.IsTrue(particles.Max(static particle => particle.Color.X) is > 0.18f and < 0.2f);
        Assert.IsTrue(particles.Max(static particle => particle.Width) is > 1900.0f and < 2040.0f);

        List<Particle> old = particles.Where(static particle => particle.Age > 0.9f).ToList();
        float weak = old.Where(static particle => particle.Position.X < 1000.0f).Average(static particle => particle.Width);
        float strong = old.Where(static particle => particle.Position.X > 4000.0f).Average(static particle => particle.Width);
        Assert.IsTrue(weak < 700.0f && strong > 1700.0f, $"{weak} {strong}");
    }

    [TestMethod]
    [DataRow(EmitterKind.WhiteSmoke)]
    [DataRow(EmitterKind.BlackSmoke)]
    [DataRow(EmitterKind.Steam)]
    public void SmokeThatDriftsGoesBackwardsAndRises(EmitterKind kind)
    {
        var level = new EmitterLevel(TRVersion.Game.TR5);
        Room room = level.AddRoom(6, 6);
        EmitterLook usual = EmitterLook.Of(level.Add(room, kind, room.GetLocalCenter()))!.Value;
        EmitterLook drifting = EmitterLook.Of(level.Add(room, kind, room.GetLocalCenter(), 111, 90.0f))!.Value;

        List<Particle> particles = Enumerable.Range(0, 400).SelectMany(tick => Collect(EmitterStyle.Tr5, drifting, tick)).Where(static particle => particle.Age > 0.9f).ToList();
        List<Particle> others = Enumerable.Range(0, 400).SelectMany(tick => Collect(EmitterStyle.Tr5, usual, tick)).Where(static particle => particle.Age > 0.9f).ToList();

        // It starts with sixteen units per tick, and a small drag slows it down for about a second.
        Assert.IsTrue(particles.All(static particle => particle.Position.X is > -480.0f and < -220.0f && MathF.Abs(particle.Position.Z) < 33.0f));
        Assert.AreEqual(others.Count, particles.Count);
        Assert.AreEqual(others.Average(static particle => particle.Position.Y), particles.Average(static particle => particle.Position.Y), 1.0f);
    }

    [TestMethod]
    public void TwoJetsBlowAtDifferentTimes()
    {
        var first = new JetRhythm(s_bursts, 1);
        var second = new JetRhythm(s_bursts, 2);

        Assert.IsTrue(Enumerable.Range(0, 400).Any(tick => first.Blows(tick, out _) != second.Blows(tick, out _)));
    }

    [TestMethod]
    public void AGridBurnsAtItsPlacesOnly()
    {
        float[] places = [-368.0f, -128.0f, 128.0f, 368.0f];
        var look = new EmitterLook(EmitterEffect.FlameGrid, Vector3.Zero);
        var seen = new HashSet<(float, float)>();

        for (int tick = 0; tick < 2000; tick++)
        {
            foreach (Particle particle in Collect(EmitterStyle.Tr4, look, tick))
            {
                float x = places.MinBy(place => MathF.Abs(place - particle.Position.X));
                float z = places.MinBy(place => MathF.Abs(place - particle.Position.Z));
                Assert.IsTrue(MathF.Abs(x - particle.Position.X) < 24.0f && MathF.Abs(z - particle.Position.Z) < 24.0f, $"{particle}");
                seen.Add((x, z));
            }
        }

        Assert.AreEqual(16, seen.Count);
    }

    private static IEnumerable<object[]> Effects()
    {
        EmitterStyle[] later = [EmitterStyle.Tr4, EmitterStyle.Tr5, EmitterStyle.TombEngine];

        foreach (EmitterStyle style in later.Prepend(EmitterStyle.Tr3))
        {
            yield return [style, new EmitterLook(EmitterEffect.Fire, Vector3.Zero)];
            yield return [style, new EmitterLook(EmitterEffect.FlameGrid, Vector3.Zero)];
            yield return [style, new EmitterLook(EmitterEffect.WhiteSmoke, Vector3.Zero)];
            yield return [style, new EmitterLook(EmitterEffect.BlackSmoke, Vector3.Zero)];
            yield return [style, new EmitterLook(EmitterEffect.Steam, Vector3.Zero)];
        }

        yield return [EmitterStyle.Tr3, new EmitterLook(EmitterEffect.TorchFire, Vector3.Zero)];
        yield return [EmitterStyle.Tr3, new EmitterLook(EmitterEffect.SideFlame, Vector3.Zero, 1.0f, new EmitterJet(Vector3.UnitX, 64, 64, 60, 60))];

        foreach (EmitterStyle style in later)
        {
            yield return [style, new EmitterLook(EmitterEffect.FlameJet, Vector3.Zero, 1.0f, s_bursts)];
            yield return [style, new EmitterLook(EmitterEffect.FlameJet, Vector3.Zero, 1.0f, EmitterJet.Steady(Vector3.UnitY))];
            yield return [style, new EmitterLook(EmitterEffect.Steam, Vector3.Zero, 1.0f, new EmitterJet(Vector3.UnitX, 30, 93, 45, 45))];
            yield return [style, new EmitterLook(EmitterEffect.Steam, Vector3.Zero, 1.0f, EmitterJet.Steady(Vector3.UnitX))];
        }

        yield return [EmitterStyle.Tr4, new EmitterLook(EmitterEffect.MovingFire, Vector3.Zero)];
        yield return [EmitterStyle.TombEngine, new EmitterLook(EmitterEffect.MovingFire, Vector3.Zero)];

        foreach (int spread in new[] { 0, 1, 8 })
        {
            yield return [EmitterStyle.TombEngine, new EmitterLook(EmitterEffect.Fireflies, Vector3.Zero) { Spread = spread, Color = new Vector3(0.5f) }];
            yield return [EmitterStyle.TombEngine, new EmitterLook(EmitterEffect.DarkFlies, Vector3.Zero) { Spread = spread, Color = new Vector3(0.5f) }];
        }
    }

    private static List<Particle> Collect(EmitterStyle style, EmitterLook look, int? tick, int seed = Seed)
    {
        List<Particle> particles = [];
        EmitterParticles.AddTo(particles, style, look, tick, seed);
        return particles;
    }
}
