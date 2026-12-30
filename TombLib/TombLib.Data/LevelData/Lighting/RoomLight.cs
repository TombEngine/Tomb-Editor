#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using TombLib.LevelData.AddedFaces;

namespace TombLib.LevelData.Lighting;

/// <summary>
/// Bakes the lights of a room into the colors of its faces (<see cref="RoomFaces.Colors"/>), and remembers what a large room was lit from.
/// </summary>
/// <param name="faces">The faces to light.</param>
public sealed class RoomLight(RoomFaces faces)
{
    // About a millisecond of work on one core, far above the cost of handing out the work.
    private const int MinSharedLightSamples = 20_000;

    private LitRoomState? _litState;

    // The light that was calculated for a room that waits for its light, until that light is old.
    private WaitingLight? _waitingLight;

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
            state = new LitRoomState(room, faces, lights, highQuality);
            kept = _litState is null ? null : state.CompareWith(_litState);
        }

        Vector3[] light = state?.Colors ?? new Vector3[faces.Positions.Count];

        RelitVertexCount = CalculateLight(room, lights, highQuality, kept, light);
        StoreColors(light, faces.ColorSpan);
        _litState = state;
        _waitingLight = null;
    }

    /// <summary>
    /// Gets the baked colors of the vertices of the faces of a room that waits for its light (<see cref="Room.PendingRelight"/>), as <see cref="Relight"/> would store them, without changing the faces.
    /// They are kept until the light of the room is called outdated again or stored.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="highQuality">Whether the light is one of high quality.</param>
    /// <returns>The colors, one for each vertex.</returns>
    public IReadOnlyList<Vector3> GetWaitingColors(Room room, bool highQuality)
    {
        if (_waitingLight is { } known && known.IsHighQuality == highQuality)
            return known.Colors;

        var colors = new Vector3[faces.Positions.Count];

        CalculateVertexColors(room, highQuality, colors);
        _waitingLight = new WaitingLight(highQuality, colors);

        return colors;
    }

    /// <summary>
    /// Gets the baked colors of the corners of the added faces of a room that waits for its light, as a relight of the room would store them (<see cref="Room.RebuildLighting"/>), without changing the faces. They are
    /// kept as long as those of <see cref="GetWaitingColors"/>.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="added">Its added faces (<see cref="Room.Added"/>).</param>
    /// <param name="highQuality">Whether the light is one of high quality.</param>
    /// <returns>The colors, one for each corner.</returns>
    public IReadOnlyList<Vector3> GetWaitingAddedColors(Room room, AddedRoomFaces added, bool highQuality)
    {
        IReadOnlyList<Vector3> plain = GetWaitingColors(room, highQuality);

        if (_waitingLight is not { AddedColors: { } known })
            _waitingLight = new WaitingLight(highQuality, plain) { AddedColors = known = AddedFaceLight.Calculate(room, added, plain, highQuality) };

        return known;
    }

    /// <summary>Forgets the colors of <see cref="GetWaitingColors"/> and <see cref="GetWaitingAddedColors"/>, because something that they depend on changed.</summary>
    internal void ForgetWaitingColors()
        => _waitingLight = null;

    /// <summary>
    /// Calculates the baked colors of the vertices of the faces, as <see cref="Relight"/> stores them, into a span with one color per vertex,
    /// without changing the faces.
    /// </summary>
    public void CalculateVertexColors(Room room, bool highQuality, Span<Vector3> colors)
    {
        if (colors.Length != faces.Positions.Count)
            throw new ArgumentException($"The span has {colors.Length} colors, and the faces have {faces.Positions.Count} vertices.", nameof(colors));

        var light = new Vector3[faces.Positions.Count];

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
            ReadOnlySpan<Vector3> positions = faces.PositionSpan;

            for (int i = start; i < end; i += 3)
            {
                Vector3 normal = Vector3.Normalize(Vector3.Cross(
                    positions[i + 1] - positions[i],
                    positions[i + 2] - positions[i]));

                for (int j = i; j < i + 3; ++j)
                {
                    if (kept is not null && kept.TryGet(j, positions[j], out light[j]))
                        continue;

                    light[j] = VertexLighting.CalculateVertexColor(room, lights, positions[j], normal, highQuality);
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

        return samples * faces.Positions.Count;
    }

    // Stores the light of the vertices as their colors, where the vertices at one position share their average for smooth lighting. The colors change only here, on the
    // calling thread: while other threads calculate, a redraw of the views can still read the old ones.
    private void StoreColors(Vector3[] light, Span<Vector3> colors)
    {
        light.CopyTo(colors);

        foreach (var pair in faces.SharedVertices)
        {
            Vector3 averageColor = Vector3.Zero;

            foreach (int vertexIndex in pair.Value)
                averageColor += colors[vertexIndex];

            averageColor /= pair.Value.Count;

            foreach (int vertexIndex in pair.Value)
                colors[vertexIndex] = averageColor;
        }
    }

    private sealed record WaitingLight(bool IsHighQuality, IReadOnlyList<Vector3> Colors)
    {
        public IReadOnlyList<Vector3>? AddedColors { get; init; }
    }
}
