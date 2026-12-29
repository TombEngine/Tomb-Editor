#nullable enable

using System.Numerics;

namespace TombLib.Graphics;

/// <summary>The sizes that a gizmo is drawn and picked with, in units of the world at its place.</summary>
internal readonly struct GizmoSizes
{
    // The lines of a gizmo that keeps its size on the screen are thinner than the setting.
    private const float LineFactor = 0.6f;

    /// <summary>Initializes a new instance of the <see cref="GizmoSizes"/> struct.</summary>
    /// <param name="position">The place of the gizmo.</param>
    /// <param name="view">The view where the gizmo keeps its size on the screen, or <see langword="null"/> when it has a fixed size in the level.</param>
    /// <param name="size">The length of the arrows and the radius of the rings, as it is set.</param>
    /// <param name="centerCube">The size of the cube in the middle, as it is set.</param>
    /// <param name="translationCone">The size of the tips of the arrows, as it is set.</param>
    /// <param name="scaleCube">The size of the cubes, as it is set.</param>
    /// <param name="line">The thickness of the lines, as it is set.</param>
    public GizmoSizes(Vector3 position, GizmoView? view, float size, float centerCube, float translationCone, float scaleCube, float line)
    {
        float length = view?.GetLength(position) ?? 1.0f;

        View = view;
        Size = size * length;
        CenterCube = centerCube * length;
        TranslationCone = translationCone * length;
        ScaleCube = scaleCube * length;
        ScaleCubeSetting = scaleCube;
        Line = line * (view is null ? 1.0f : length * LineFactor);
        RingTolerance = (line * length / 2) + (Size * 0.045f);
    }

    /// <summary>Gets the view where the gizmo keeps its size on the screen, or <see langword="null"/>.</summary>
    public GizmoView? View { get; }

    /// <summary>Gets the length of the arrows and the radius of the rings.</summary>
    public float Size { get; }

    /// <summary>Gets the size of the cube in the middle.</summary>
    public float CenterCube { get; }

    /// <summary>Gets the size of the tips of the arrows.</summary>
    public float TranslationCone { get; }

    /// <summary>Gets the size of the cubes.</summary>
    public float ScaleCube { get; }

    /// <summary>Gets the size of the cubes as it is set, for the handles that stand at another distance.</summary>
    public float ScaleCubeSetting { get; }

    /// <summary>Gets the thickness of the lines.</summary>
    public float Line { get; }

    /// <summary>Gets how far from a ring the pointer still hits it. Thinner lines are not harder to grab.</summary>
    public float RingTolerance { get; }
}
