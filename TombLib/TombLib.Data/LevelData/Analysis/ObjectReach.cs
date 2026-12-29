#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Engines;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// How far an object may reach from its origin. Every level file holds the two boxes of a static mesh in 16 bits, so a box further away than <see cref="Limit"/> does not fit. The files of the
/// classic engines hold the vertices of the meshes and the boxes of the key frames in 16 bits as well (<see cref="WadRules.HasUnlimitedMeshReach"/>).
/// </summary>
/// <remarks>
/// Tomb Engine makes a sphere of the visibility box (its center, and half its diagonal; <c>GameBoundingBox::ToLocalBoundingSphere</c>) and draws a static when the sphere touches the view
/// (<c>Renderer::CollectStatics</c>). A box that is cut to a plate beside its mesh hides a mesh that is in view, so the compiler writes the largest box instead. Its sphere holds the camera
/// up to <see cref="SectorsDrawnAround"/> sectors from the origin, and a sphere that holds the camera is always in view. The classic engines test the corners of the box, and hide a box
/// whose corners are all beyond the view distance, so there a larger box would do harm.
/// </remarks>
public static class ObjectReach
{
    /// <summary>The largest distance from the origin, in world units on each axis, at which a side of a box can lie.</summary>
    public const int Limit = short.MaxValue;

    /// <summary>The distance from the origin, in sectors, up to which Tomb Engine always draws a static with the largest visibility box: half the diagonal of the box.</summary>
    public const int SectorsDrawnAround = 55;

    /// <summary>What the warning about a static mesh that reaches too far suggests: the game leaves out each piece that is not in view, but draws a mesh in one piece as a whole.</summary>
    public const string SplitAdvice = "Splitting this model into smaller pieces can help the game run faster.";

    private static readonly FindingFormat s_visibilityBox = new("ObjectReach.VisibilityBox", "Its visibility box reaches {0:F0} units from its origin and the level file holds {1}, so the game can hide it when the camera is more than {2} sectors from its origin.");
    private static readonly FindingFormat s_collisionBox = new("ObjectReach.CollisionBox", "Its collision box reaches {0:F0} units from its origin and is cut at {1}.");
    private static readonly FindingFormat s_mesh = new("ObjectReach.Mesh", "It reaches {0:F0} units from its origin and the level file holds {1}: its boxes are cut there, and vertices beyond it land in the wrong place.");

    /// <summary>Gets how far a box reaches from the origin.</summary>
    /// <param name="box">The box, with its heights in either order.</param>
    /// <returns>The largest distance of a side from the origin, in world units.</returns>
    public static float Of(BoundingBox box)
    {
        var farthest = Vector3.Max(Vector3.Abs(box.Minimum), Vector3.Abs(box.Maximum));

        return Math.Max(farthest.X, Math.Max(farthest.Y, farthest.Z));
    }

    /// <summary>Tells whether the level file can hold a box.</summary>
    /// <param name="box">The box, with its heights in either order.</param>
    /// <returns><see langword="true"/> when no side lies further away than 16 bits hold. A side at -32768 fits; at 32768 it is stored one unit nearer.</returns>
    public static bool Fits(BoundingBox box)
        => Of(box) <= -(float)short.MinValue;

    /// <summary>Turns the side of a box into its number in the level file.</summary>
    /// <param name="side">The side, in world units from the origin.</param>
    /// <returns>The nearest number that 16 bits hold.</returns>
    public static short ToStored(float side)
        => (short)Math.Clamp(side, short.MinValue, short.MaxValue);

    /// <summary>Tells what the game gets wrong about a static mesh that reaches too far from its origin.</summary>
    /// <param name="wadStatic">The static mesh.</param>
    /// <param name="engine">The engine of the level.</param>
    /// <returns>The problem as sentences that begin with "Its" or "It", or <see langword="null"/> when the level file holds the static as it is.</returns>
    public static FindingText? ProblemOf(WadStatic wadStatic, EngineSpec engine)
    {
        if (!engine.Wads.HasUnlimitedMeshReach)
            return MeshProblem(Math.Max(Math.Max(Of(wadStatic.VisibilityBox), Of(wadStatic.CollisionBox)), Of(wadStatic.Mesh)));

        var problems = new List<FindingText>();

        if (!Fits(wadStatic.VisibilityBox))
            problems.Add(s_visibilityBox.With(Of(wadStatic.VisibilityBox), Limit, SectorsDrawnAround));

        if (!Fits(wadStatic.CollisionBox))
            problems.Add(s_collisionBox.With(Of(wadStatic.CollisionBox), Limit));

        return problems.Count > 0 ? FindingText.List(problems, separator: " ") : null;
    }

    /// <summary>Tells what the game gets wrong about a moveable that reaches too far from its origin.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="engine">The engine of the level.</param>
    /// <returns>The problem as a sentence that begins with "It", or <see langword="null"/> when the level file holds the moveable as it is.</returns>
    public static FindingText? ProblemOf(WadMoveable moveable, EngineSpec engine)
    {
        if (engine.Wads.HasUnlimitedMeshReach)
            return null;

        IEnumerable<float> boxes = moveable.Animations.SelectMany(static animation => animation.KeyFrames).Select(static frame => Of(frame.BoundingBox));

        return MeshProblem(boxes.Concat(moveable.Meshes.Select(Of)).DefaultIfEmpty().Max());
    }

    private static float Of(WadMesh? mesh)
        => mesh is null || mesh.VertexPositions.Count == 0 ? 0.0f : Of(mesh.CalculateBoundingBox());

    private static FindingText? MeshProblem(float reach)
    {
        return reach <= -(float)short.MinValue
            ? null
            : s_mesh.With(reach, Limit);
    }
}
