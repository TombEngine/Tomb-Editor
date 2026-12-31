using System.Numerics;
using TombLib.LevelData;

namespace TombEditor.Rendering;

/// <summary>The box round the model of an object, in the pose and the turn that the 3D view shows it in.</summary>
internal static class ObjectBox
{
    /// <summary>Gets the box of an object.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="settings">The settings of the level, whose wads have the model.</param>
    /// <param name="transform">The place of the middle and the turn of the box in the world.</param>
    /// <param name="halfSize">Half of the size of the box.</param>
    /// <returns><see langword="false"/> for an object that has no model or no place in a room.</returns>
    public static bool TryGet(PositionBasedObjectInstance instance, LevelSettings settings, out Matrix4x4 transform, out Vector3 halfSize)
    {
        switch (instance)
        {
            case MoveableInstance { Room: not null } moveable when settings.WadTryGetMoveable(moveable.WadObjectId) is { Animations: [{ KeyFrames: [var pose, ..] }, ..] }:
                transform = Matrix4x4.CreateTranslation(pose.BoundingBox.Center) * moveable.GameObjectMatrix;
                halfSize = pose.BoundingBox.Size * 0.5f;
                return true;

            case StaticInstance { Room: not null } mesh when settings.WadTryGetStatic(mesh.WadObjectId) is { Mesh: not null } model && model.Mesh.BoundingBox.Size != Vector3.Zero:
                transform = Matrix4x4.CreateTranslation(model.CollisionBox.Center * mesh.Scale) * mesh.RotationPositionMatrix;
                halfSize = model.CollisionBox.Size * mesh.Scale * 0.5f;
                return true;

            default:
                transform = default;
                halfSize = default;
                return false;
        }
    }
}
