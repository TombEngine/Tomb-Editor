#nullable enable

using System;
using System.Globalization;
using System.Numerics;
using TombLib;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;

namespace WadTool.Operations;

/// <summary>Refuses what a resize would make too large for the files of the games.</summary>
/// <param name="Factors">The factors that the parts get.</param>
/// <param name="Given">The factors that the user gave, which the messages name. They differ from the others when the object has a size of its own already.</param>
internal readonly record struct WadResizeLimits(Vector3 Factors, Vector3 Given)
{
    // The levels of the games hold vertices, joints, boxes, speeds and positions in 16 bits.
    private const float Limit = WadKeyFrameEdits.MaxCoordinate;

    /// <summary>Refuses factors that are no numbers above zero.</summary>
    /// <param name="factors">The factors.</param>
    /// <exception cref="ArgumentException">A factor is not valid.</exception>
    public static void RequireFactors(Vector3 factors)
    {
        for (int axis = 0; axis < 3; axis++)
        {
            if (!float.IsFinite(factors[axis]) || factors[axis] <= 0.0f)
                throw new ArgumentException("The factor along " + "XYZ"[axis] + " must be a number above 0, not " + Text(factors[axis]) + ".");
        }
    }

    /// <summary>Checks the vertices of a mesh.</summary>
    /// <param name="mesh">The mesh, before it gets the factors.</param>
    /// <exception cref="ArgumentException">It gets too large.</exception>
    public void Require(WadMesh mesh)
    {
        if (mesh.VertexPositions.Count > 0)
            Require(mesh.CalculateBoundingBox(), "mesh \"" + mesh.Name + "\"");
    }

    /// <summary>Checks a box.</summary>
    /// <param name="box">The box, before it gets the factors.</param>
    /// <param name="what">Its name in the message.</param>
    /// <exception cref="ArgumentException">It gets too large.</exception>
    public void Require(BoundingBox box, string what)
        => Require(Vector3.Max(Vector3.Abs(box.Minimum), Vector3.Abs(box.Maximum)), what);

    /// <summary>Checks a position or another value along the three axes.</summary>
    /// <param name="value">The value, before it gets the factors.</param>
    /// <param name="what">Its name in the message.</param>
    /// <exception cref="ArgumentException">It gets too large.</exception>
    public void Require(Vector3 value, string what)
    {
        for (int axis = 0; axis < 3; axis++)
        {
            float size = MathF.Abs(value[axis]);

            // An object of Tomb Engine that is too large already may still get smaller, or go back to its original size.
            if (size * Factors[axis] <= Limit || Factors[axis] <= 1.0f || Given[axis] <= 1.0f)
                continue;

            float largestFactor = MathF.Floor(Limit / size * Given[axis] / Factors[axis] * 100.0f) / 100.0f;
            string largest = size >= Limit ? "It cannot get larger." : "The largest factor that fits is " + Text(largestFactor) + ".";

            throw new ArgumentException("The factor " + Text(Given[axis]) + " along " + "XYZ"[axis] + " is too large: the " + what + " would reach " + Text(MathF.Round(size * Factors[axis]))
                + ", and the files of the games hold up to " + Text(Limit) + ". " + largest);
        }
    }

    private static string Text(float value)
        => value.ToString("0.###", CultureInfo.InvariantCulture);
}
