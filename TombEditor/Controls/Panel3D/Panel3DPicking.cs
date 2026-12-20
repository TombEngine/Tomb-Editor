#nullable enable

using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Controls.Panel3D
{
    public partial class Panel3D
    {
        private class PickingResultSector : PickingResult
        {
            public float VerticalCoord { get; set; }
            public VectorInt2 Pos { get; set; }
            public Room Room { get; set; }
            public SectorFace Face { get; set; }

            public bool IsFloorHorizontalPlane => Face.IsFloor();
            public bool IsCeilingHorizontalPlane => Face.IsCeiling();
            public bool IsVerticalPlane => !IsFloorHorizontalPlane && !IsCeilingHorizontalPlane;
            public bool BelongsToFloor => IsFloorHorizontalPlane || Face.IsFloorWall();
            public bool BelongsToCeiling => IsCeilingHorizontalPlane || Face.IsCeilingWall();

            public PickingResultSector(float distance, float verticalCoord, VectorInt2 pos, Room room, SectorFace face)
            {
                Distance = distance;
                VerticalCoord = verticalCoord;
                Pos = pos;
                Room = room;
                Face = face;
            }
        }

        private class PickingResultObject : PickingResult
        {
            public ObjectInstance ObjectInstance { get; set; }
            public PickingResultObject(float distance, ObjectInstance objectPtr)
            {
                Distance = distance;
                ObjectInstance = objectPtr;
            }
        }

        internal Ray GetRay(float x, float y)
        {
            var size = ClientSize;
            return Ray.GetPickRay(new Vector2(x, y), _viewProjection, size.Width, size.Height);
        }

        private float TransformRayDistance(ref Ray sourceRay, ref Matrix4x4 transform, ref Ray destinationRay, float sourceDistance)
        {
            Vector3 sourcePos = sourceRay.Position + sourceDistance * sourceRay.Direction;
            Vector3 destinationPos = MathC.HomogenousTransform(sourcePos, transform);
            float destinationDistance = (destinationPos - destinationRay.Position).Length();
            return destinationDistance;
        }

        private void DoMeshPicking(ref PickingResult? result, Ray ray, ObjectInstance objectPtr, ImportedGeometryMesh mesh, Matrix4x4 objectMatrix)
        {
            // Transform view ray to object space
            Matrix4x4 inverseObjectMatrix;
            if (!Matrix4x4.Invert(objectMatrix, out inverseObjectMatrix))
                return;
            Vector3 transformedRayPos = MathC.HomogenousTransform(ray.Position, inverseObjectMatrix);
            Vector3 transformedRayDestination = MathC.HomogenousTransform(ray.Position + ray.Direction, inverseObjectMatrix);
            Ray transformedRay = new Ray(transformedRayPos, transformedRayDestination - transformedRayPos);
            transformedRay.Direction = Vector3.Normalize(transformedRay.Direction);

            // Do a fast bounding box check
            float minDistance;
            {
                BoundingBox box = mesh.BoundingBox;
                float distance;
                if (!Collision.RayIntersectsBox(transformedRay, box, out distance))
                    return;

                minDistance = result == null ? float.PositiveInfinity : TransformRayDistance(ref ray, ref inverseObjectMatrix, ref transformedRay, result.Distance);
                if (!(distance < minDistance))
                    return;
            }

            // Now do a ray - triangle intersection test
            bool hit = false;
            foreach (var submesh in mesh.Submeshes)
                for (int k = 0; k < submesh.Value.Indices.Count; k += 3)
                {
                    Vector3 p1 = mesh.Vertices[submesh.Value.Indices[k]].Position;
                    Vector3 p2 = mesh.Vertices[submesh.Value.Indices[k + 1]].Position;
                    Vector3 p3 = mesh.Vertices[submesh.Value.Indices[k + 2]].Position;

                    float distance;
                    if (Collision.RayIntersectsTriangle(transformedRay, p1, p2, p3, true, out distance) && distance < minDistance)
                    {
                        minDistance = distance;
                        hit = true;
                    }
                }

            if (hit)
                result = new PickingResultObject(TransformRayDistance(ref transformedRay, ref objectMatrix, ref ray, minDistance), objectPtr);
        }

        private PickingResult? DoPicking(Ray ray, bool pickAnyRoom = false, bool skipObjects = false)
        {
            // The gizmo has the priority because it always drawn on top
            PickingResult? result = CanUseGizmo() ? _gizmo?.DoPicking(ray) : null;
            if (result != null)
                return result;

            var projection = new BillboardProjection(_viewProjection);
            var rooms = CollectRoomsToDraw(_editor.SelectedRoom, pickAnyRoom, pickAnyRoom ? Camera.GetPosition() : Vector3.Zero);

            foreach (var room in rooms)
            {
                float distance;

                // First check for all objects in the room
                if (!skipObjects)
                foreach (var instance in room.Objects)
                    if (instance is MoveableInstance moveableInstance)
                    {
                        if (!ShowMoveables)
                            continue;

                        var settings = _editor.Level.Settings;
                        var moveable = settings.WadTryGetMoveable(moveableInstance.WadObjectId);

                        if (moveable is null)
                        {
                            result = TryPickServiceObject(instance, ray, result, projection);
                            continue;
                        }

                        float nearest = result?.Distance ?? float.PositiveInfinity;
                        var matrix = instance.ObjectMatrix;
                        bool hit = false;

                        foreach (var part in _wadGeometry.GetPose(moveable, settings))
                            hit |= _wadGeometry.Picker.TryPick(part.Mesh, part.Transform * matrix, ray, ref nearest);

                        if (hit)
                            result = new PickingResultObject(nearest, instance);
                    }
                    else if (instance is StaticInstance staticInstance)
                    {
                        if (!ShowStatics)
                            continue;

                        var model = _editor.Level.Settings.WadTryGetStatic(staticInstance.WadObjectId);
                        float nearest = result?.Distance ?? float.PositiveInfinity;

                        if (model is null)
                            result = TryPickServiceObject(instance, ray, result, projection);
                        else if (_wadGeometry.Picker.TryPick(model.Mesh, instance.ObjectMatrix, ray, ref nearest))
                            result = new PickingResultObject(nearest, instance);
                    }
                    else if (instance is ImportedGeometryInstance geometry)
                    {
                        if (!ShowImportedGeometry || DisablePickingForImportedGeometry)
                            continue;

                        if (geometry.Hidden || geometry.Model?.DirectXModel?.Meshes is not { Count: > 0 } meshes)
                        {
                            result = TryPickServiceObject(instance, ray, result, projection);
                            continue;
                        }

                        foreach (var mesh in meshes)
                            DoMeshPicking(ref result, ray, instance, mesh, geometry.ObjectMatrix);
                    }
                    else if (instance is VolumeInstance)
                    {
                        if (ShowVolumes)
                            result = TryPickServiceObject(instance, ray, result, projection);
                    }
                    else if (ShowOtherObjects || instance is SpriteInstance)
                        result = TryPickServiceObject(instance, ray, result, projection);

                if (!skipObjects && ShowGhostBlocks)
                    foreach (var ghost in room.GhostBlocks)
                    {
                        if (_editor.SelectedObject == ghost)
                        {
                            for (int f = 0; f < 2; f++)
                            {
                                bool floor = f == 0;
                                var pos = ghost.ControlPositions(floor);

                                for (int i = 0; i < 4; i++)
                                {
                                    BoundingBox nodeBox = new BoundingBox(
                                        pos[i] - new Vector3(_littleCubeRadius),
                                        pos[i] + new Vector3(_littleCubeRadius));

                                    if (Collision.RayIntersectsBox(ray, nodeBox, out distance) && (result == null || distance < result.Distance))
                                    {
                                        ghost.SelectedFloor = floor;
                                        switch (i)
                                        {
                                            case 0: ghost.SelectedCorner = SectorEdge.XnZp; break;
                                            case 1: ghost.SelectedCorner = SectorEdge.XpZp; break;
                                            case 2: ghost.SelectedCorner = SectorEdge.XpZn; break;
                                            case 3: ghost.SelectedCorner = SectorEdge.XnZn; break;
                                        }

                                        result = new PickingResultObject(distance, ghost);
                                    }
                                }
                            }
                        }
                        else
                        {
                            // FIXME: For now, ghost blocks don't differentiate sprite mode and 3D mode picking.
                            // It may need a huge refactoring. Until now, there could be misfiring on higher FOVs.

                            BoundingBox box = new BoundingBox(
                                ghost.Center(true) - new Vector3(_littleCubeRadius),
                                ghost.Center(true) + new Vector3(_littleCubeRadius));

                            if (Collision.RayIntersectsBox(ray, box, out distance) && (result == null || distance < result.Distance))
                            {
                                result = new PickingResultObject(distance, ghost);
                                ghost.SelectedCorner = null;
                            }
                        }
                    }

                // Pick hidden rooms only for place action, if they are not selected or if global picking setting is off.

                if (!DisablePickingForHiddenRooms ||
                    !room.Properties.Hidden || room != _editor.SelectedRoom || _editor.Action is IEditorActionPlace)
                {
                    // Check room geometry
                    var roomIntersectInfo = room.RoomGeometry?.RayIntersectsGeometry(new Ray(ray.Position - room.WorldPos, ray.Direction));
                    if (roomIntersectInfo != null && (result == null || roomIntersectInfo.Value.Distance < result.Distance))
                        result = new PickingResultSector(roomIntersectInfo.Value.Distance, roomIntersectInfo.Value.VerticalCoord, roomIntersectInfo.Value.Pos, room, roomIntersectInfo.Value.Face);
                }
            }

            return result;
        }

        private PickingResult? TryPickServiceObject(PositionBasedObjectInstance instance, Ray ray, PickingResult? result, in BillboardProjection projection)
        {
            float distance;

            if (instance is SpriteInstance sprite)
            {
                var settings = _editor.Level.Settings;

                if (sprite.Sequence < 0 || settings.GameVersion.Native() > TRVersion.Game.TR2)
                    return result;

                var id = new WadSpriteSequenceId((uint)sprite.Sequence);

                foreach (var reference in settings.Wads)
                {
                    if (reference.Wad?.SpriteSequences.TryGetValue(id, out var sequence) != true)
                        continue;

                    if ((uint)sprite.Frame >= (uint)sequence.Sprites.Count)
                        return result;

                    var alignment = sequence.Sprites[sprite.Frame].Alignment;

                    if (projection.TryPickSprite(ray, instance.WorldPosition, alignment, ClientSize, out distance) &&
                        (result is null || distance < result.Distance))
                        return new PickingResultObject(distance, instance);

                    return result;
                }
            }
            else if (ShowOtherObjects)
            {
                bool hit = _editor.Configuration.Rendering3D_UseSpritesForServiceObjects
                    ? projection.TryPickMarker(ray, instance.WorldPosition, out distance)
                    : ServiceMarker.TryPick(ray, instance, out distance);

                if (hit && (result is null || distance < result.Distance))
                    return new PickingResultObject(distance, instance);
            }

            return result;
        }
    }
}
