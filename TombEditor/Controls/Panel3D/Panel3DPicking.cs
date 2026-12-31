#nullable enable

using System;
using System.Numerics;
using TombEditor.Rendering;
using TombEditor.Selection;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.WPF.Controls.Rendering;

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
            public bool BelongsToFloor => Face.IsOnFloor();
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

        // An added face, with the sector and the face that it belongs to.
        private sealed class PickingResultAddedFace(float distance, float verticalCoord, SectorFaceIdentity plain, Room room, AddedRoomFace added)
            : PickingResultSector(distance, verticalCoord, plain.Position, room, plain.Face)
        {
            public AddedRoomFace Added { get; } = added;
        }

        private class PickingResultObject : PickingResult
        {
            public ObjectInstance ObjectInstance { get; set; }
            public bool IsServiceIcon { get; init; }

            // An icon, or the cube in its place.
            public bool IsMarker { get; init; }
            public bool IsSpritePicture { get; init; }

            // The direction of the triangle that was hit. Moveables, icons and boxes have none.
            public Vector3? Normal { get; init; }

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
        /// <param name="selects">Whether the handle is selected, or only looked for.</param>
        /// <returns>The distance of the handle, or <see langword="null"/> when none was hit and the selected handle stays.</returns>
        internal static float? PickGhostBlockHandle(GhostBlockInstance ghost, Ray ray, float nearest, bool selects = true)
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
                        if (selects)
                            ghost.SelectHandle(floor, corner, half);

                        picked = nearest = distance;
                    }
                }
            }

            return picked;
        }

        // Which added faces are picked. The editor itself works on the faces of the sectors.
        private enum AddedFacePicking
        {
            None,

            // Those that cover a face, which is not picked then.
            Covering,
            All
        }

        // Picking a ghost block also chooses which part of it the gizmo moves. A caller that only looks leaves that as it is, and finds no gizmo.
        private PickingResult? DoPicking(Ray ray, bool pickAnyRoom = false, bool skipObjects = false, bool onlyLooks = false, Room[]? rooms = null, AddedFacePicking addedFaces = AddedFacePicking.None)
        {
            // The gizmo has the priority because it always drawn on top
            PickingResult? result = !onlyLooks && CanUseGizmo() ? _gizmo?.DoPicking(ray) : null;
            if (result != null)
                return result;

            LevelPickCount++;
            var projection = new BillboardProjection(_viewProjection);

            // Asked for once: the loop goes over every object of the visible rooms.
            ISelectionService selection = _selection.Value;
            Room? selectedRoom = selection.Room;
            ObjectInstance? selectedObject = selection.Object;
            Level level = _document.Value.Level;
            LevelSettings settings = level.Settings;

            // Usually the ones that the last frame showed.
            ReadOnlySpan<Room> searched = rooms is null ? _visibility.VisibleRooms : rooms;

            foreach (var room in searched)
            {
                if (!pickAnyRoom && room != selectedRoom)
                    continue;

                float distance;

                // First check for all objects in the room
                if (!skipObjects)
                foreach (var instance in room.Objects)
                {
                    float nearest = result?.Distance ?? float.PositiveInfinity;

                    switch (TryPickModel(instance, settings, ray, ref nearest, out Vector3? normal))
                    {
                        case ModelPick.Hit:
                            result = new PickingResultObject(nearest, instance) { Normal = normal };
                            break;

                        case ModelPick.NoModel:
                            result = TryPickServiceObject(instance, level, ray, result, projection);
                            break;
                    }
                }

                if (!skipObjects && ShowGhostBlocks)
                    foreach (var ghost in _levelRenderer is null ? [.. room.GhostBlocks] : _levelRenderer.GetGhostBlocks(room))
                    {
                        if (!onlyLooks && selectedObject == ghost && ghost.Editable)
                        {
                            if (PickGhostBlockHandle(ghost, ray, result?.Distance ?? float.PositiveInfinity) is { } handleDistance)
                                result = new PickingResultObject(handleDistance, ghost) { IsMarker = true };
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
                                result = new PickingResultObject(distance, ghost) { IsMarker = true };

                                if (!onlyLooks)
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
                    float limit = result?.Distance ?? float.PositiveInfinity;

                    if (addedFaces != AddedFacePicking.None)
                    {
                        // A face of another room can lie at the same place.
                        float farthest = result is PickingResultSector ? limit + DrawnFacePicker.FlatGap : limit;

                        if (DrawnFacePicker.Pick(room, localRay, farthest, addedFaces == AddedFacePicking.All) is { } drawn && IsHitBefore(drawn, room, result) && drawn.Face.TryGetSector(out SectorFaceIdentity plain))
                        {
                            float height = localRay.Position.Y + (localRay.Direction.Y * drawn.Distance);

                            result = drawn.Added is { } added
                                ? new PickingResultAddedFace(drawn.Distance, height, plain, room, added)
                                : new PickingResultSector(drawn.Distance, height, plain.Position, room, plain.Face);
                        }

                        continue;
                    }

                    var roomIntersectInfo = room.RoomPicker.RayIntersectsGeometry(localRay, limit);
                    if (roomIntersectInfo is { } hit && (result == null || hit.Distance < result.Distance) && hit.Face.TryGetSector(out SectorFaceIdentity face))
                        result = new PickingResultSector(hit.Distance, hit.VerticalCoord, face.Position, room, face.Face);
                }
            }

            return result;
        }

        // At one place an added face lies over the faces of the sectors of all rooms, and of two rooms with added faces always the same one is over the other.
        private static bool IsHitBefore(in DrawnFaceHit hit, Room room, PickingResult? other) => other switch
        {
            null => true,
            PickingResultAddedFace added => DrawnFacePicker.IsHitBefore(hit.Distance, added.Distance, hit.Added is not null && Array.IndexOf(room.Level.Rooms, room) > Array.IndexOf(room.Level.Rooms, added.Room)),
            PickingResultSector sector when hit.Added is not null => DrawnFacePicker.IsHitBefore(hit.Distance, sector.Distance, isOver: true),
            _ => hit.Distance < other.Distance
        };

        private enum ModelPick
        {
            // The object is not shown, or the ray goes past it.
            Miss,
            Hit,

            // The object has no model, so it is shown by an icon.
            NoModel
        }

        // Finds the place where a ray hits the model of an object before the nearest one so far.
        private ModelPick TryPickModel(PositionBasedObjectInstance instance, LevelSettings settings, Ray ray, ref float nearest, out Vector3? normal)
        {
            normal = null;

            switch (instance)
            {
                case MoveableInstance moveableInstance:
                {
                    if (!ShowMoveables)
                        return ModelPick.Miss;

                    if (settings.WadTryGetMoveable(moveableInstance.WadObjectId) is not { } moveable)
                        return ModelPick.NoModel;

                    // Where the last frame left out the model of an emitter, a click takes the box that marks it.
                    bool isHit = _levelRenderer?.HiddenModels is { } hidden && hidden.Contains(moveableInstance)
                        ? hidden.TryPick(moveableInstance, settings, ray, ref nearest)
                        : _wadGeometry.TryPick(moveable, settings, moveableInstance.GameObjectMatrix, ray, ref nearest, HideTransparentFaces, BilinearFilter);

                    return isHit ? ModelPick.Hit : ModelPick.Miss;
                }

                case StaticInstance staticInstance:
                {
                    if (!ShowStatics)
                        return ModelPick.Miss;

                    if (settings.WadTryGetStatic(staticInstance.WadObjectId) is not { } model)
                        return ModelPick.NoModel;

                    if (!_wadGeometry.Picker.TryPick(model.Mesh, instance.ObjectMatrix, ray, ref nearest, out Vector3 ofStatic, HideTransparentFaces, BilinearFilter))
                        return ModelPick.Miss;

                    normal = ofStatic;
                    return ModelPick.Hit;
                }

                case ImportedGeometryInstance geometry:
                {
                    if (!ShowImportedGeometry || DisablePickingForImportedGeometry)
                        return ModelPick.Miss;

                    if (geometry.Hidden || geometry.Model?.LoadedModel is not { Meshes.Count: > 0 } model)
                        return ModelPick.NoModel;

                    bool alphaTest = HideTransparentFaces && settings.Engine.Objects.HasAlphaTestOfImportedGeometry &&
                        geometry.UseAlphaTestInsteadOfAlphaBlend && geometry != _highlightedObjects.SingleSelection;

                    if (!model.TryPick(geometry.ObjectMatrix, ray, ref nearest, out Vector3 ofGeometry, alphaTest, BilinearFilter, HideTransparentFaces))
                        return ModelPick.Miss;

                    normal = ofGeometry;
                    return ModelPick.Hit;
                }

                default:
                    return ModelPick.NoModel;
            }
        }

        private bool TryPickIcon(PositionBasedObjectInstance instance, Level level, in BillboardProjection projection, Ray ray, out float distance)
        {
            var center = instance.WorldPosition;
            float cameraDistance = Vector3.Distance(_displayedCameraPosition, center);
            float iconDistance = instance is VolumeInstance
                ? ServiceObjectRenderer.GetIconDistance(instance, _highlightedObjects.Contains(instance), cameraDistance, Height, SelectedVolumeIconSize * RenderingDpi.GetScale(this))
                : cameraDistance;

            return projection.TryPickMarker(ray, center, iconDistance, out distance, out var uv) &&
                ServiceObjectRenderer.HasIconCoverage(instance, level, uv, iconDistance, Height);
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
            if (instance is VolumeInstance ? !DrawsVolumes : !ShowOtherObjects)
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
                    return new PickingResultObject(distance, instance) { IsServiceIcon = icon, IsMarker = true };
                }
            }

            return result;
        }
    }
}
