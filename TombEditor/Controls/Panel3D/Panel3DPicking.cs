#nullable enable

using System.Numerics;
using TombEditor.Rendering;
using TombEditor.Selection;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.Utils;

namespace TombEditor.Controls.Panel3D
{
    internal partial class Panel3D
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

        /// <summary>
        /// Selects the handle of a ghost block that a ray hits first. The corners that are hidden in a wall have none.
        /// </summary>
        /// <param name="ghost">The ghost block.</param>
        /// <param name="ray">The ray, in the world.</param>
        /// <param name="nearest">The distance of what the ray hits already; a handle behind it is not hit.</param>
        /// <param name="select">Whether to select the handle; without it the ray only looks.</param>
        /// <returns>The distance of the handle, or <see langword="null"/> when none was hit and the selected handle stays.</returns>
        internal static float? PickGhostBlockHandle(GhostBlockInstance ghost, Ray ray, float nearest, bool select = true)
        {
            float? picked = null;

            foreach (bool floor in new[] { true, false })
            {
                foreach ((SectorEdge corner, SurfaceHalf half) in ghost.GetHandles(floor))
                {
                    Vector3 position = ghost.GetHandlePosition(floor, corner, half);
                    var box = new BoundingBox(position - new Vector3(_littleCubeRadius), position + new Vector3(_littleCubeRadius));

                    if (Collision.RayIntersectsBox(ray, box, out float distance) && distance < nearest)
                    {
                        if (select)
                            ghost.SelectHandle(floor, corner, half);

                        picked = nearest = distance;
                    }
                }
            }

            return picked;
        }

        // With onlyLook the ray finds what is there: it passes the gizmo, which belongs to no level, and leaves the selected corner of a ghost block as it is.
        private PickingResult? DoPicking(Ray ray, bool pickAnyRoom = false, bool skipObjects = false, bool onlyLook = false)
        {
            // The gizmo has the priority because it always drawn on top
            PickingResult? result = !onlyLook && CanUseGizmo() ? _gizmo?.DoPicking(ray) : null;
            if (result != null)
                return result;

            var projection = new BillboardProjection(_viewProjection);

            // Asked for once: the loop goes over every object of the visible rooms.
            ISelectionService selection = _selection.Value;
            Room? selectedRoom = selection.Room;
            ObjectInstance? selectedObject = selection.Object;
            Level level = _document.Value.Level;
            LevelSettings settings = level.Settings;

            foreach (var room in _visibility.VisibleRooms)
            {
                if (!pickAnyRoom && room != selectedRoom)
                    continue;

                float distance;

                // First check for all objects in the room
                if (!skipObjects)
                foreach (var instance in room.Objects)
                    if (instance is MoveableInstance moveableInstance)
                    {
                        if (!ShowMoveables)
                            continue;

                        var moveable = settings.WadTryGetMoveable(moveableInstance.WadObjectId);

                        if (moveable is null)
                        {
                            result = TryPickServiceObject(instance, level, ray, result, projection);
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

                        var model = settings.WadTryGetStatic(staticInstance.WadObjectId);
                        float nearest = result?.Distance ?? float.PositiveInfinity;

                        if (model is null)
                            result = TryPickServiceObject(instance, level, ray, result, projection);
                        else if (_wadGeometry.Picker.TryPick(model.Mesh, instance.ObjectMatrix, ray, ref nearest, HideTransparentFaces, BilinearFilter))
                            result = new PickingResultObject(nearest, instance);
                    }
                    else if (instance is ImportedGeometryInstance geometry)
                    {
                        if (!ShowImportedGeometry || DisablePickingForImportedGeometry)
                            continue;

                        if (geometry.Hidden || geometry.Model?.LoadedModel is not { Meshes.Count: > 0 } model)
                        {
                            result = TryPickServiceObject(instance, level, ray, result, projection);
                            continue;
                        }

                        float nearest = result?.Distance ?? float.PositiveInfinity;

                        bool alphaTest = HideTransparentFaces && settings.Engine.Objects.HasAlphaTestOfImportedGeometry &&
                            geometry.UseAlphaTestInsteadOfAlphaBlend && geometry != _highlightedObjects.SingleSelection;

                        if (model.TryPick(geometry.ObjectMatrix, ray, ref nearest, alphaTest, BilinearFilter, HideTransparentFaces))
                            result = new PickingResultObject(nearest, instance);
                    }
                    else
                        result = TryPickServiceObject(instance, level, ray, result, projection);

                if (!skipObjects && ShowGhostBlocks)
                    foreach (var ghost in _levelRenderer is null ? [.. room.GhostBlocks] : _levelRenderer.GetGhostBlocks(room))
                    {
                        if (selectedObject == ghost && ghost.Editable)
                        {
                            if (PickGhostBlockHandle(ghost, ray, result?.Distance ?? float.PositiveInfinity, !onlyLook) is { } handleDistance)
                                result = new PickingResultObject(handleDistance, ghost);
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

                                if (!onlyLook)
                                    ghost.SelectedCorner = null;
                            }
                        }
                    }

                // Pick hidden rooms only for place action, if they are not selected or if global picking setting is off.

                if (!DisablePickingForHiddenRooms ||
                    !room.Properties.Hidden || room != selectedRoom || _modes.Action is IEditorActionPlace)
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

        private bool TryPickIcon(PositionBasedObjectInstance instance, Level level, in BillboardProjection projection, Ray ray, out float distance)
        {
            var center = instance.WorldPosition;

            if (!projection.TryPickMarker(ray, _displayedCameraPosition, center, out distance, out var uv))
                return false;

            float cameraDistance = Vector3.Distance(_displayedCameraPosition, center);
            return ServiceObjectRenderer.HasIconCoverage(instance, level, uv, cameraDistance, Height, BilinearFilter);
        }

        // At equal depth icons follow game sprites, with selected icons in the final overlay.
        private bool DrawnAbove(PositionBasedObjectInstance icon, PickingResult previous)
        {
            if (previous is PickingResultObject { IsSpritePicture: true })
                return true;

            return previous is PickingResultObject { IsServiceIcon: true } marker &&
                (!_highlightedObjects.Contains(marker.ObjectInstance) || _highlightedObjects.Contains(icon));
        }

        private PickingResult? TryPickServiceObject(PositionBasedObjectInstance instance, Level level, Ray ray, PickingResult? result, in BillboardProjection projection)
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
                    ? TryPickIcon(instance, level, projection, ray, out distance)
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
