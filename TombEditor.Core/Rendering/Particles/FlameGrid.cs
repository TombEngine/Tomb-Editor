#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace TombEditor.Rendering.Particles;

/// <summary>The small jets that come out of sixteen places of a sector, out of two at a time.</summary>
internal static class FlameGrid
{
    // The games change the places after eight to eleven ticks.
    private const int TicksPerPlace = 9;

    // The places lie in rows of four, a little closer to the edges than evenly.
    private static readonly float[] s_places = [-368.0f, -128.0f, 128.0f, 368.0f];

    /// <summary>Adds the jets.</summary>
    /// <param name="particles">The particles.</param>
    /// <param name="recipe">One of the jets.</param>
    /// <param name="tick">The time.</param>
    /// <param name="seed">What tells one emitter from another.</param>
    public static void AddTo(List<Particle> particles, ParticleRecipe recipe, int tick, int seed)
    {
        for (int birth = tick - (int)recipe.Life.Most + 2; birth <= tick; birth++)
        {
            var random = new ParticleRandom(seed, birth);
            ParticleLife life = recipe.Create(ref random);
            int age = tick - birth + 1;

            if (age >= life.Length)
                continue;

            life.Position += GetPlace(birth, seed);
            particles.Add(life.At(age));
        }
    }

    // The two places take turns. One lies in the first two rows, the other in the last two.
    private static Vector3 GetPlace(int tick, int seed)
    {
        int turn = tick & 1;
        var random = new ParticleRandom(~seed, ((tick >> 1) / (TicksPerPlace / 2) * 2) + turn);
        int column = random.NextWhole(new(0.0f, 3.0f));
        int row = random.NextWhole(new(0.0f, 1.0f)) + (turn * 2);

        return new Vector3(s_places[column], 0.0f, s_places[row]);
    }
}
