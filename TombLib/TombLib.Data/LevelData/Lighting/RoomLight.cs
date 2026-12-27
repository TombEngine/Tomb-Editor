#nullable enable

using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.LevelData.Lighting;

/// <summary>
/// Bakes the lights of a room into the vertex colors of its geometry (<see cref="RoomGeometry.VertexColors"/>), and remembers what a large room was lit from.
/// </summary>
/// <param name="geometry">The geometry to light.</param>
public sealed class RoomLight(RoomGeometry geometry)
{
    // About a millisecond of work on one core, far above the cost of handing out the work.
    private const int MinSharedLightSamples = 20_000;

    private LitRoomState? _litState;

    /// <summary>
    /// Gets the number of vertices whose light the last <see cref="Relight"/> calculated. In a large room the others keep their light when nothing that reaches them changed.
    /// </summary>
    public int RelitVertexCount { get; private set; }

    /// <summary>
    /// Gets the work, in light samples (<see cref="CountLightSamples"/>), from which a relight remembers what it calculated, so the next one can keep what did not change.
    /// By default about 20 milliseconds on one core: that is where a relight starts to be felt while editing, and smaller rooms do not take memory for it.
    /// </summary>
    internal long MinRememberedLightSamples { get; init; } = 400_000;

    /// <summary>
    /// Lights the vertices with the lights of the room. A large room is compared with what it was last lit from, and only the vertices whose light can differ are calculated:
    /// the colors are always those of a full calculation.
    /// </summary>
    public void Relight(Room room, bool highQuality = false)
    {
        LightInstance[] lights = VertexLighting.GetBakedLights(room);
        LitRoomState? state = null;
        LitRoomState.KeptLight? kept = null;

        if (CountLightSamples(room, lights, highQuality) >= MinRememberedLightSamples)
        {
            state = new LitRoomState(room, geometry, lights, highQuality);
            kept = _litState is null ? null : state.CompareWith(_litState);
        }

        Vector3[] light = state?.Colors ?? new Vector3[geometry.VertexPositions.Count];

        RelitVertexCount = CalculateLight(room, lights, highQuality, kept, light);
        StoreColors(light, CollectionsMarshal.AsSpan(geometry.VertexColors));
        _litState = state;
    }

    /// <summary>
    /// Calculates the baked colors of the vertices of the geometry, as <see cref="Relight"/> stores them, into a span with one color per vertex,
    /// without changing the geometry when the span is not <see cref="RoomGeometry.VertexColors"/>.
    /// </summary>
    public void CalculateVertexColors(Room room, bool highQuality, Span<Vector3> colors)
    {
        if (colors.Length != geometry.VertexPositions.Count)
            throw new ArgumentException($"The span has {colors.Length} colors, and the geometry has {geometry.VertexPositions.Count} vertices.", nameof(colors));

        var light = new Vector3[geometry.VertexPositions.Count];

        CalculateLight(room, VertexLighting.GetBakedLights(room), highQuality, null, light);
        StoreColors(light, colors);
    }

    // Calculates the light of each vertex, except the light that an earlier relight still knows, and gives the number of calculated vertices.
    private int CalculateLight(Room room, LightInstance[] lights, bool highQuality, LitRoomState.KeptLight? kept, Vector3[] light)
    {
        const int verticesPerShare = 3 * 64;
        int shareCount = (light.Length + verticesPerShare - 1) / verticesPerShare;
        int calculated = 0;

        // Rooms are often lit in parallel already, and there the split of a small room would only cost time.
        if (CountLightSamples(room, lights, highQuality) >= MinSharedLightSamples)
            Parallel.For(0, shareCount, CalculateShare);
        else
            for (int share = 0; share < shareCount; share++)
                CalculateShare(share);

        return calculated;

        void CalculateShare(int share)
        {
            int start = share * verticesPerShare;
            int end = Math.Min(start + verticesPerShare, light.Length);
            int count = 0;

            for (int i = start; i < end; i += 3)
            {
                Vector3 normal = Vector3.Normalize(Vector3.Cross(
                    geometry.VertexPositions[i + 1] - geometry.VertexPositions[i],
                    geometry.VertexPositions[i + 2] - geometry.VertexPositions[i]));

                for (int j = i; j < i + 3; ++j)
                {
                    if (kept is not null && kept.TryGet(j, geometry.VertexPositions[j], out light[j]))
                        continue;

                    light[j] = VertexLighting.CalculateVertexColor(room, lights, geometry.VertexPositions[j], normal, highQuality);
                    count++;
                }
            }

            Interlocked.Add(ref calculated, count);
        }
    }

    // The work of lighting every vertex: a sample of a light for a vertex takes about 50 nanoseconds.
    private long CountLightSamples(Room room, LightInstance[] lights, bool highQuality)
    {
        long samples = 0;

        foreach (LightInstance light in lights)
        {
            int samplesPerAxis = LightObstruction.GetSamplesPerAxis(room, light, highQuality);
            samples += samplesPerAxis * samplesPerAxis;
        }

        return samples * geometry.VertexPositions.Count;
    }

    // Stores the light of the vertices as their colors, where the vertices at one position share their average for smooth lighting. The colors change only here, on the
    // calling thread: while other threads calculate, a redraw of the views can still read the old ones.
    private void StoreColors(Vector3[] light, Span<Vector3> colors)
    {
        light.CopyTo(colors);

        foreach (var pair in geometry.SharedVertices)
        {
            Vector3 averageColor = Vector3.Zero;

            foreach (int vertexIndex in pair.Value)
                averageColor += colors[vertexIndex];

            averageColor /= pair.Value.Count;

            foreach (int vertexIndex in pair.Value)
                colors[vertexIndex] = averageColor;
        }
    }
}
