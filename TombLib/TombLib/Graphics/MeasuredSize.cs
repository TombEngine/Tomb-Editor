#nullable enable

using System;
using System.ComponentModel;
using System.Linq;
using System.Numerics;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombLib.Graphics;

/// <summary>
/// The size of an object as the answers for agents give it: in world units and next to Lara, because the units alone do not show that an object is too large for her.
/// </summary>
/// <param name="X">The size along x.</param>
/// <param name="Y">The height.</param>
/// <param name="Z">The size along z.</param>
/// <param name="LaraHeights">The height as a multiple of the height of Lara.</param>
public sealed record MeasuredSize(
    [property: Description("The size along x, in world units.")] float X,
    [property: Description("The height, in world units.")] float Y,
    [property: Description("The size along z, in world units.")] float Z,
    [property: Description("The height as a multiple of Lara, who stands 762 units tall. Tomb Editor takes the headroom of the level instead (rules.get), so that a level with a smaller or larger Lara is right; WadTool knows no level.")] float LaraHeights)
{
    /// <summary>How tall Lara stands, in world units: the headroom that she needs in the engines.</summary>
    public const int LaraHeight = 762;

    /// <summary>What an agent has to know about the scale before it makes or places an object, for the text that a program gives it first.</summary>
    public const string Guidance =
        "Lara stands 762 units tall, so a real metre is about 420 units and a sector about 2.4 metres: rooms are larger than life, objects are not "
        + "(a chair seat is about 200 high, a table 320, a door 950, a car 1800 long). ";

    /// <summary>Describes a size.</summary>
    /// <param name="size">The size along the three axes, in world units; the sign of a side does not count.</param>
    /// <param name="laraHeight">How tall Lara stands, in world units: the headroom of the level, or <see cref="LaraHeight"/> where no level is known.</param>
    /// <returns>The size, in whole units.</returns>
    public static MeasuredSize Of(Vector3 size, int laraHeight = LaraHeight)
    {
        float height = MathF.Round(MathF.Abs(size.Y));

        return new MeasuredSize(MathF.Round(MathF.Abs(size.X)), height, MathF.Round(MathF.Abs(size.Z)), MathF.Round(height / laraHeight, 2));
    }

    /// <summary>Measures the meshes of an object: a static mesh as it is, and the bones of a moveable as they stand in its first key frame, Lara as she stands still.</summary>
    /// <param name="wadObject">The object of a wad.</param>
    /// <param name="scale">The scale that the object is placed with.</param>
    /// <param name="laraHeight">How tall Lara stands, in world units: the headroom of the level, or <see cref="LaraHeight"/> where no level is known.</param>
    /// <returns>The size, or <see langword="null"/> for an object of another kind and for one without a vertex.</returns>
    public static MeasuredSize? OfMeshes(IWadObject? wadObject, float scale = 1.0f, int laraHeight = LaraHeight)
        => wadObject switch
        {
            WadStatic staticMesh when staticMesh.Mesh.VertexPositions.Count > 0 => Of(staticMesh.Mesh.CalculateBoundingBox().Size * scale, laraHeight),
            WadMoveable moveable when moveable.Bones.Any(static bone => bone.Mesh.VertexPositions.Count > 0) => Of(Posed(moveable).Size * scale, laraHeight),
            _ => null
        };

    /// <summary>Measures an imported model.</summary>
    /// <param name="model">The model.</param>
    /// <param name="scale">The scale that the model is placed with.</param>
    /// <param name="laraHeight">How tall Lara stands, in world units: the headroom of the level, or <see cref="LaraHeight"/> where no level is known.</param>
    /// <returns>The size, or <see langword="null"/> for a model that did not load or has no vertex.</returns>
    public static MeasuredSize? OfModel(ImportedGeometry model, float scale = 1.0f, int laraHeight = LaraHeight)
    {
        BoundingBox[] boxes = [.. (model.LoadedModel?.Meshes ?? []).Where(static mesh => mesh.Vertices.Count > 0).Select(static mesh => mesh.BoundingBox)];

        return boxes.Length > 0 ? Of(boxes.Aggregate(static (all, box) => all.Union(box)).Size * scale, laraHeight) : null;
    }

    private static BoundingBox Posed(WadMoveable moveable)
    {
        var pose = new AnimationPose(moveable.Id == WadMoveableId.Lara ? LaraStance.Of(moveable) : moveable, false);
        KeyFrame? first = pose.Animations.SelectMany(static animation => animation.KeyFrames).FirstOrDefault();

        // Without a key frame the bones stand at their offsets.
        if (first is null)
        {
            pose.BuildHierarchy();
            pose.AnimationTransforms = pose.BindPoseTransforms;
            first = new KeyFrame();
        }

        return first.CalculateBoundingBox(pose, pose);
    }
}
