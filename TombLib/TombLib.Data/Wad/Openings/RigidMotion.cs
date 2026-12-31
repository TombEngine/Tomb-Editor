#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TombLib.Wad.Openings;

/// <summary>What the pose of a bone does to the points of its mesh between two key frames: a turn and a shift, without any change of size.</summary>
/// <param name="Matrix">The matrix that takes a point of the first pose to the second one.</param>
internal readonly record struct RigidMotion(Matrix4x4 Matrix)
{
    /// <summary>Gets the angle of the turn in degrees, from 0 to 180.</summary>
    public float Angle => MathC.RadToDeg(2.0f * MathF.Atan2(TurnPart.Length(), MathF.Abs(Rotation.W)));

    /// <summary>Gets the direction of the line that the turn goes about. It is of use only for an <see cref="Angle"/> that is large enough to be seen.</summary>
    public Vector3 Axis => Vector3.Normalize(TurnPart);

    private Quaternion Rotation => Quaternion.CreateFromRotationMatrix(Matrix);

    private Vector3 TurnPart => new(Rotation.X, Rotation.Y, Rotation.Z);

    /// <summary>Makes the motion between two poses of a bone.</summary>
    /// <param name="from">The transform of the bone in the first pose.</param>
    /// <param name="to">The transform of the bone in the second pose.</param>
    /// <returns>The motion.</returns>
    public static RigidMotion Between(Matrix4x4 from, Matrix4x4 to)
        => new(Matrix4x4.Invert(from, out var back) ? back * to : Matrix4x4.Identity);

    /// <summary>Gets how far a point moves.</summary>
    /// <param name="point">The point in the first pose.</param>
    /// <returns>The way from the first place to the second one.</returns>
    public Vector3 Move(Vector3 point)
        => Vector3.Transform(point, Matrix) - point;

    /// <summary>Gets the largest distance between where two motions take the same points.</summary>
    /// <param name="other">The other motion.</param>
    /// <param name="points">The points in the first pose.</param>
    /// <returns>The distance.</returns>
    public float DistanceTo(RigidMotion other, IEnumerable<Vector3> points)
    {
        var motion = this;
        return points.Max(point => Vector3.Distance(motion.Move(point), other.Move(point)));
    }

    /// <summary>Gets the point of the line of the turn that is nearest to another point. The line exists only if the points move at right angles to it, not along it.</summary>
    /// <param name="near">The other point.</param>
    /// <returns>The point on the line.</returns>
    public Vector3 GetPointOnAxis(Vector3 near)
    {
        // Seen along the axis, a point and its new place lie on a circle round the line. Half of the way between them is one side of a right triangle, whose other side leads to the line.
        var way = Move(near);
        way -= Vector3.Dot(way, Axis) * Axis;

        return near + (way * 0.5f) + (Vector3.Cross(SignedAxis, way) * (0.5f / MathF.Tan(MathC.DegToRad(Angle) * 0.5f)));
    }

    // The axis for which the angle counts from 0 to 180 degrees.
    private Vector3 SignedAxis => Rotation.W < 0.0f ? -Axis : Axis;
}
