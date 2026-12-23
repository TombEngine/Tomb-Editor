#nullable enable

using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Utils;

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
            public bool IsServiceIcon { get; init; }
            public bool IsSpritePicture { get; init; }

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

        private PickingResult? DoPicking(Ray ray, bool pickAnyRoom = false, bool skipObjects = false)
        {
            // The gizmo has the priority because it always drawn on top
            PickingResult? result = CanUseGizmo() ? _gizmo?.DoPicking(ray) : null;
            if (result != null)
                return result;

            var projection = new BillboardProjection(_viewProjection);

            foreach (var room in _visibility.VisibleRooms)
            {
                if (!pickAnyRoom && room != _editor.SelectedRoom)
                    continue;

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
                        if (_wadGeometry.TryPick(moveable, settings, instance.ObjectMatrix, ray, ref nearest, HideTransparentFaces, BilinearFilter))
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
                        else if (_wadGeometry.Picker.TryPick(model.Mesh, instance.ObjectMatrix, ray, ref nearest, HideTransparentFaces, BilinearFilter))
                            result = new PickingResultObject(nearest, instance);
                    }
                    else if (instance is ImportedGeometryInstance geometry)
                    {
                        if (!ShowImportedGeometry || DisablePickingForImportedGeometry)
                            continue;

                        if (geometry.Hidden || geometry.Model?.LoadedModel is not { Meshes.Count: > 0 } model)
                        {
                            result = TryPickServiceObject(instance, ray, result, projection);
                            continue;
                        }

                        float nearest = result?.Distance ?? float.PositiveInfinity;

                        bool alphaTest = HideTransparentFaces && _editor.Level.Settings.Engine.Objects.HasAlphaTestOfImportedGeometry &&
                            geometry.UseAlphaTestInsteadOfAlphaBlend && geometry != _highlightedObjects.SingleSelection;

                        if (model.TryPick(geometry.ObjectMatrix, ray, ref nearest, alphaTest, BilinearFilter, HideTransparentFaces))
                            result = new PickingResultObject(nearest, instance);
                    }
                    else
                        result = TryPickServiceObject(instance, ray, result, projection);

                if (!skipObjects && ShowGhostBlocks)
                    foreach (var ghost in _levelRenderer is null ? [.. room.GhostBlocks] : _levelRenderer.GetGhostBlocks(room))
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
                        else if (_viewport.CameraPreview == CameraPreviewType.None)
                        {
                            var center = ghost.Center(true);
                            var radius = new Vector3(_littleCubeRadius);
                            bool hit = View.UseSpritesForServiceObjects
                                ? projection.TryPickMarker(ray, _displayedCameraPosition, center, out distance, out _)
                                : Collision.RayIntersectsBox(ray, new BoundingBox(center - radius, center + radius), out distance);

                            if (hit && (result is null || distance < result.Distance))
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
                    var localRay = new Ray(ray.Position - room.WorldPos, ray.Direction);
                    var roomIntersectInfo = room.RoomGeometry?.RayIntersectsGeometry(localRay, result?.Distance ?? float.PositiveInfinity);
                    if (roomIntersectInfo != null && (result == null || roomIntersectInfo.Value.Distance < result.Distance))
                        result = new PickingResultSector(roomIntersectInfo.Value.Distance, roomIntersectInfo.Value.VerticalCoord, roomIntersectInfo.Value.Pos, room, roomIntersectInfo.Value.Face);
                }
            }

            return result;
        }

        private bool TryPickIcon(PositionBasedObjectInstance instance, in BillboardProjection projection, Ray ray, out float distance)
        {
            var center = instance.WorldPosition;

            if (!projection.TryPickMarker(ray, _displayedCameraPosition, center, out distance, out var uv))
                return false;

            float cameraDistance = Vector3.Distance(_displayedCameraPosition, center);
            return ServiceObjectRenderer.HasIconCoverage(instance, _editor.Level, uv, cameraDistance, Height, BilinearFilter);
        }

        // At equal depth icons follow game sprites, with selected icons in the final overlay.
        private bool DrawnAbove(PositionBasedObjectInstance icon, PickingResult previous)
        {
            if (previous is PickingResultObject { IsSpritePicture: true })
                return true;

            return previous is PickingResultObject { IsServiceIcon: true } marker &&
                (!_highlightedObjects.Contains(marker.ObjectInstance) || _highlightedObjects.Contains(icon));
        }

        private PickingResult? TryPickServiceObject(PositionBasedObjectInstance instance, Ray ray, PickingResult? result, in BillboardProjection projection)
        {
            if (instance is VolumeInstance ? !ShowVolumes : !ShowOtherObjects)
                return result;

            float distance;

            if (instance is SpriteInstance sprite && (_levelRenderer is null || _levelRenderer.ShowsPicture(sprite)))
            {
                // Equal-depth sprites blend in draw order, so the last visible texel wins.
                if (_levelRenderer is not null &&
                    _levelRenderer.TryPickSprite(sprite, projection, ray, _displayedCameraPosition, out distance) &&
                    (result is null || distance < result.Distance ||
                     (distance == result.Distance && result is PickingResultObject { IsSpritePicture: true })))
                {
                    return new PickingResultObject(distance, sprite) { IsSpritePicture = true };
                }
            }
            else if (_viewport.CameraPreview == CameraPreviewType.None)
            {
                bool icon = View.UseSpritesForServiceObjects;
                bool hit = icon
                    ? TryPickIcon(instance, projection, ray, out distance)
                    : ServiceMarker.TryPick(ray, instance, out distance);

                if (!hit)
                    return result;

                if (result is null || distance < result.Distance ||
                    (icon && distance == result.Distance && DrawnAbove(instance, result)))
                {
                    return new PickingResultObject(distance, instance) { IsServiceIcon = icon };
                }
            }

            return result;
        }
    }
}
