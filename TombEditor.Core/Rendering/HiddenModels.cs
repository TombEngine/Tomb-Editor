using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Rendering;

/// <summary>
/// The emitters whose model the last frame left out, because their effect shows where they are. In its place, each one has a box that shows the user what a click takes. Whoever draws the model or the
/// box, or finds what is under the pointer, asks here, so they always agree.
/// </summary>
/// <param name="geometry">The poses of the models.</param>
internal sealed class HiddenModels(WadSceneGeometry geometry)
{
    // A flat box could neither be seen nor hit from its side. The whole box is at least a quarter of a click.
    private const float LeastHalfSize = 32.0f;

    private HashSet<MoveableInstance> _shown = new(ReferenceEqualityComparer.Instance);
    private HashSet<MoveableInstance> _last = new(ReferenceEqualityComparer.Instance);

    /// <summary>Gets the number of models that are left out.</summary>
    public int Count
        => _shown.Count;

    /// <summary>Gets a value indicating whether the last frame left out other models than the one before it.</summary>
    public bool HasChanged
        => !_shown.SetEquals(_last);

    /// <summary>Starts a frame, which leaves out no model yet.</summary>
    public void StartFrame()
    {
        (_shown, _last) = (_last, _shown);
        _shown.Clear();
    }

    /// <summary>Forgets all models, because their level is closed or looks different.</summary>
    public void Clear()
    {
        _shown.Clear();
        _last.Clear();
    }

    /// <summary>Leaves out the model of an object.</summary>
    /// <param name="moveable">The object.</param>
    public void Add(MoveableInstance moveable)
        => _shown.Add(moveable);

    /// <summary>Tells whether the model of an object is left out.</summary>
    /// <param name="moveable">The object.</param>
    public bool Contains(MoveableInstance moveable)
        => _shown.Contains(moveable);

    /// <summary>Gets the box that stands for a model that is left out: the one of its animation, or one round the model when the animation has none.</summary>
    /// <param name="moveable">The object.</param>
    /// <param name="settings">The settings of the level, whose wads have the model.</param>
    /// <param name="transform">The place of the middle and the turn of the box in the world.</param>
    /// <param name="halfSize">Half of the size of the box.</param>
    /// <returns><see langword="false"/> for an object whose model is drawn, or that has no model or no place in a room.</returns>
    public bool TryGetBox(MoveableInstance moveable, LevelSettings settings, out Matrix4x4 transform, out Vector3 halfSize)
    {
        transform = default;
        halfSize = default;

        if (moveable.Room is null || !Contains(moveable) || settings.WadTryGetMoveable(moveable.WadObjectId) is not { } model)
            return false;

        if (!ObjectBox.TryGet(moveable, settings, out transform, out halfSize) || !HasSize(halfSize))
        {
            BoundingBox bounds = geometry.GetPoseBounds(model, settings);

            // A model without a face has no bounds.
            if (!HasSize(bounds.Size))
                bounds = default;

            transform = Matrix4x4.CreateTranslation(bounds.Center) * moveable.GameObjectMatrix;
            halfSize = bounds.Size * 0.5f;
        }

        halfSize = Vector3.Max(halfSize, new Vector3(LeastHalfSize));
        return true;
    }

    /// <summary>Finds the place where a ray enters the box of a model that is left out (<see cref="TryGetBox"/>). A box that the ray starts in is all around the viewer and is not hit.</summary>
    /// <param name="moveable">The object.</param>
    /// <param name="settings">The settings of the level, whose wads have the model.</param>
    /// <param name="ray">The ray in the world.</param>
    /// <param name="nearest">The distance of what the ray hits already, and then the one of the box.</param>
    /// <returns>Whether the ray hits the box before that.</returns>
    public bool TryPick(MoveableInstance moveable, LevelSettings settings, Ray ray, ref float nearest)
    {
        if (!TryGetBox(moveable, settings, out Matrix4x4 transform, out Vector3 halfSize) || !ray.TryToLocal(transform, out Ray local, out float scale))
            return false;

        if (!Collision.RayIntersectsBox(local, new BoundingBox(-halfSize, halfSize), out float entry) || entry <= 0.0f || entry / scale >= nearest)
            return false;

        nearest = entry / scale;
        return true;
    }

    /// <summary>Tells whether a ray hits the box of any model that is left out, whatever stands before it.</summary>
    /// <param name="settings">The settings of the level, whose wads have the models.</param>
    /// <param name="ray">The ray in the world.</param>
    public bool IsAnyHit(LevelSettings settings, Ray ray)
    {
        foreach (MoveableInstance moveable in _shown)
        {
            float nearest = float.PositiveInfinity;

            if (TryPick(moveable, settings, ray, ref nearest))
                return true;
        }

        return false;
    }

    private static bool HasSize(Vector3 size)
        => size is { X: >= 0.0f, Y: >= 0.0f, Z: >= 0.0f } && size != Vector3.Zero;
}
