#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace TombLib.Utils
{
    /// <summary>
    /// Catmull-Rom spline evaluation matching TEN's Spline() function (spotcam.cpp).
    /// Used by both the flyby preview and the 3D viewport camera path ribbon.
    /// </summary>
    public static class CatmullRomSpline
    {
        /// <summary>
        /// Evaluates a Catmull-Rom spline at parameter t.
        /// <para>
        /// The knots array must be padded with endpoint duplication:
        ///   [first_dup, cam0, cam1, ..., camN-1, last_dup]
        /// </para>
        /// <para>
        /// t in [0, numSegments] where numSegments = knots.Length - 3.
        /// At integer values of t, the result equals the corresponding camera value exactly.
        /// </para>
        /// </summary>
        public static float Evaluate(float t, float[] knots)
        {
            if (knots is null || knots.Length < 4)
                throw new ArgumentException("Knots array must have at least 4 elements.", nameof(knots));

            int segments = knots.Length - 3;
            int span = (int)t;

            if (span >= segments)
                span = segments - 1;

            if (span < 0)
                span = 0;

            float u = t - span;

            float p0 = knots[span];
            float p1 = knots[span + 1];
            float p2 = knots[span + 2];
            float p3 = knots[span + 3];

            // Standard Catmull-Rom coefficients (tau = 0.5), Horner form:
            float a = 0.5f * (-p0 + (3.0f * p1) - (3.0f * p2) + p3);
            float b = 0.5f * ((2.0f * p0) - (5.0f * p1) + (4.0f * p2) - p3);
            float c = 0.5f * (-p0 + p2);
            float d = p1;

            return (((((a * u) + b) * u) + c) * u) + d;
        }

        /// <summary>
        /// Pads an array by duplicating the first and last elements, matching how
        /// TEN sets up spline knots with endpoint clamping.
        /// Result: [values[0], values[0], values[1], ..., values[N-1], values[N-1]]
        /// </summary>
        public static float[] PadKnots(float[] values)
        {
            if (values is null || values.Length == 0)
                return Array.Empty<float>();

            int n = values.Length;
            var padded = new float[n + 2];
            padded[0] = values[0];

            for (int i = 0; i < n; i++)
                padded[i + 1] = values[i];

            padded[n + 1] = values[n - 1];
            return padded;
        }

        /// <summary>
        /// Generates a smooth list of 3D positions along a Catmull-Rom spline defined
        /// by the given control points, using the specified number of subdivisions per segment.
        /// </summary>
        /// <param name="positions">The ordered control point positions (at least 2).</param>
        /// <param name="subdivisionsPerSegment">How many sample points per segment between control points.</param>
        /// <returns>The interpolated positions, ending at the last control point.</returns>
        public static List<Vector3> EvaluatePositions(IList<Vector3>? positions, int subdivisionsPerSegment)
            => EvaluatePositions(positions, subdivisionsPerSegment, null);

        /// <summary>Samples the spline into reusable storage distinct from its control points.</summary>
        /// <returns>The interpolated positions, ending at the last control point.</returns>
        public static List<Vector3> EvaluatePositions(IList<Vector3>? positions, int subdivisionsPerSegment, List<Vector3>? destination)
        {
            if (ReferenceEquals(positions, destination) && destination is not null)
                throw new ArgumentException("Control points and output must be distinct.", nameof(destination));

            var result = destination ?? [];
            result.Clear();

            if (positions is null || positions.Count < 2)
            {
                if (positions?.Count == 1)
                    result.Add(positions[0]);

                return result;
            }

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(subdivisionsPerSegment);
            int last = positions.Count - 1;
            int samples = checked(last * subdivisionsPerSegment);
            result.EnsureCapacity(checked(samples + 1));

            for (int span = 0; span < last; span++)
            {
                // Duplicate the endpoints and preserve the scalar evaluator's operation order.
                var p0 = positions[Math.Max(0, span - 1)];
                var p1 = positions[span];
                var p2 = positions[span + 1];
                var p3 = positions[Math.Min(last, span + 2)];
                var a = 0.5f * (-p0 + 3.0f * p1 - 3.0f * p2 + p3);
                var b = 0.5f * (2.0f * p0 - 5.0f * p1 + 4.0f * p2 - p3);
                var c = 0.5f * (-p0 + p2);

                int end = (span + 1) * subdivisionsPerSegment;

                if (span == last - 1)
                    end++;

                for (int i = span * subdivisionsPerSegment; i < end; i++)
                {
                    float u = (float)i / subdivisionsPerSegment - span;
                    result.Add(((a * u + b) * u + c) * u + p1);
                }
            }

            return result;
        }
    }
}
