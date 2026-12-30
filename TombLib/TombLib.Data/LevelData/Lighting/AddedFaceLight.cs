#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using TombLib.LevelData.AddedFaces;

namespace TombLib.LevelData.Lighting;

/// <summary>
/// Bakes the lights of a room into the added faces of its sectors (<see cref="AddedRoomFaces.Colors"/>), after the plain faces have their light.
/// </summary>
/// <remarks>
/// On the outer edge of the face of the sector a corner has the color that the edge has there, so nothing shows where added faces end or meet those of a neighbor. Elsewhere it is lit at its own
/// position with its own normal. Only what the sectors keep away from it is taken from the corners of the face of the sector: the shadows know no other points (<see cref="LightObstruction"/>).
/// </remarks>
internal sealed class AddedFaceLight
{
    // Below this number of corners the split of the work would only cost time.
    private const int MinSharedCorners = 1000;

    private readonly Room _room;
    private readonly LightInstance[] _lights;
    private readonly IReadOnlyList<Vector3> _plainColors;
    private readonly bool _highQuality;
    private readonly float[]?[] _shares;

    private AddedFaceLight(Room room, IReadOnlyList<Vector3> plainColors, bool highQuality)
    {
        _room = room;
        _plainColors = plainColors;
        _lights = VertexLighting.GetBakedLights(room);
        _highQuality = highQuality;
        _shares = new float[_room.Plain.Positions.Count][];
    }

    /// <summary>Lights the added faces of a room.</summary>
    /// <param name="room">The room, whose plain faces have their light.</param>
    /// <param name="faces">The added faces.</param>
    /// <param name="highQuality">Whether the shadows have the quality of the lights, and not the one of the fast preview.</param>
    public static void Relight(Room room, AddedRoomFaces faces, bool highQuality)
        => faces.SetColors(Calculate(room, faces, room.Plain.Colors, highQuality));

    /// <summary>Gets the light of the added faces of a room, without changing them.</summary>
    /// <param name="room">The room.</param>
    /// <param name="faces">The added faces.</param>
    /// <param name="plainColors">The light of the plain faces, one for each vertex.</param>
    /// <param name="highQuality">Whether the shadows have the quality of the lights, and not the one of the fast preview.</param>
    /// <returns>The colors, one for each corner.</returns>
    public static Vector3[] Calculate(Room room, AddedRoomFaces faces, IReadOnlyList<Vector3> plainColors, bool highQuality)
    {
        var light = new AddedFaceLight(room, plainColors, highQuality);
        var colors = new Vector3[faces.Corners.Count];

        if (colors.Length < MinSharedCorners)
        {
            for (int i = 0; i < faces.Faces.Count; i++)
                Light(i);
        }
        else
        {
            Parallel.For(0, faces.Faces.Count, Light);
        }

        return colors;

        void Light(int number)
        {
            AddedRoomFace face = faces.Faces[number];

            for (int i = face.FirstCorner; i < face.FirstCorner + face.CornerCount; i++)
                colors[i] = faces.Corners[i].OwnColor * (face.Group.IsLitByRoom ? light.CalculateColor(faces.Corners[i]) : Vector3.One);
        }
    }

    private Vector3 CalculateColor(in AddedRoomCorner corner)
    {
        if (corner.IsOnBorder)
            return corner.Place.Mix(_plainColors);

        Vector3 color = _room.Properties.AmbientLight * VertexLighting.NormalBrightness;

        for (int number = 0; number < _lights.Length; number++)
        {
            LightInstance light = _lights[number];

            // This light falls on the corners of sectors only.
            if (light.Type == LightType.Effect)
            {
                Vector3 effect = Vector3.Zero;

                for (int i = 0; i < 3; i++)
                    effect += corner.Place.Weights[i] * VertexLighting.CalculateUnshadowedLight(_room, light, _room.Plain.Positions[corner.Place.FirstVertex + i], corner.Normal);

                color += effect;
                continue;
            }

            Vector3 unshadowed = VertexLighting.CalculateUnshadowedLight(_room, light, corner.Position, corner.Normal);

            if (unshadowed == Vector3.Zero)
                continue;

            // The shares are added first: neighbors see the same vertices in another order, and the color of their common corner must be the same to the last bit, so that it is one vertex in a level.
            float share = 0.0f;

            for (int i = 0; i < 3; i++)
            {
                if (corner.Place.Weights[i] > 0.0f)
                    share += corner.Place.Weights[i] * GetShare(corner.Place.FirstVertex + i, number);
            }

            color += share * unshadowed;
        }

        return Vector3.Max(color, Vector3.Zero) / VertexLighting.NormalBrightness;
    }

    // The share of a light that reaches a vertex of a plain face. Two threads that ask for the same one at a time get the same number.
    private float GetShare(int vertex, int light)
    {
        float[] shares = _shares[vertex] ??= CreateShares();
        float share = shares[light];

        if (float.IsNaN(share))
            shares[light] = share = LightObstruction.GetRaytraceResult(_room, _lights[light], _room.Plain.Positions[vertex], _highQuality);

        return share;
    }

    private float[] CreateShares()
    {
        var shares = new float[_lights.Length];
        Array.Fill(shares, float.NaN);

        return shares;
    }
}
