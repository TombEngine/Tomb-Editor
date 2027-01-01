#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using TombEditor.ExtensionHosting;
using TombEditor.Rendering;
using TombEditor.Selection;
using TombLib.LevelData;
using TombLib.Rendering.Graphics.Text;
using TombLib.Utils;

namespace TombEditor.Controls.Panel3D
{
    // text overlay. Builds the list of TextLabels the renderer draws
    // every frame - the same strings the legacy renderer produced in
    // Panel3DDraw.DrawText / DrawPlaceholders / DrawLights / ... - and hands
    // them to the renderer through RenderScene. All editor-specific string
    // formatting stays here; the renderer only projects and rasterises.
    internal partial class Panel3D
    {
        private readonly List<TextLabel> _sceneLabels = [];
        private readonly Stopwatch _fpsWatch = Stopwatch.StartNew();
        private double _fps;

        private static readonly Vector4 _textWhite = new(1f, 1f, 1f, 1f);

        // Object tags sit 10 pixels right of and below the anchor, as in the classic renderer.
        private static readonly Vector2 _objectTagOffset = new(10f, 10f);
        // The sentences of a tag are broken after this many characters, because a tag starts at its object and would leave the view.
        private const int LongestTagLine = 60;

        private static readonly Vector2 _alignTopLeft    = new(0f, 0f);
        private static readonly Vector2 _alignCenter     = new(0.5f, 0.5f);

        /// <summary>
        /// Collects every text label for the current frame. Mirrors the legacy
        /// Panel3DDraw.DrawText: room names, cardinal directions, FPS + selected
        /// object read-out, the selected object's detailed tag, and memos
        /// flagged "always display".
        /// </summary>
        internal IReadOnlyList<TextLabel> BuildSceneLabels(ReadOnlySpan<Room> rooms, out (Vector3 From, Vector3 To)? heightLine)
        {
            heightLine = null;
            var labels = _sceneLabels;
            labels.Clear();

            ISelectionService selection = _selection.Value;
            ObjectInstance? selected = selection.Object;

            bool overlay = View.DrawFontOverlays;

            // --- Room names --------------------------------------------------
            if (ShowRoomNames)
                AddRoomNames(labels, rooms, _visibility, overlay);

            // --- Cardinal directions ----------------------------------------
            if (ShowCardinalDirections && selection.Room is { } selectedRoom)
                AddCardinalDirections(labels, selectedRoom, overlay);

            // --- FPS and selected object (top-left, screen-space) ------------
            AddDebugString(labels, selected, overlay);

            // --- Selected object detailed tag -------------------------------
            // The gizmo stands at the anchor of the tag, so what a drag changes is written there too.
            string? drag = _gizmo?.DescribeDrag();

            if (selected is ObjectGroup group)
            {
                labels.Add(TextLabel.World(
                    "Group of " + group.Count() + " objects\n" +
                    GetObjectPositionString(group.Room, group) + (drag is null ? string.Empty : "\n" + drag),
                    group.Room.WorldPos + group.Position,
                    _textWhite, overlay, _alignTopLeft, _objectTagOffset));
            }
            else if (selected is not null && ShowObjectTag(selected, rooms))
            {
                if (selected is PositionBasedObjectInstance position && selected is not (MemoInstance or VolumeInstance))
                    heightLine = BuildHeightLine(position);

                string? text = GetObjectLabelString(selected);

                if (drag is not null)
                    text = string.IsNullOrEmpty(text) ? drag : text.TrimEnd() + "\n" + drag;

                // The preview of a camera shows the level as the game does, without the floor of the enemy.
                if (_viewport.CameraPreview == CameraPreviewType.None && _enemyReachText.Describe(_enemyReach.Value.Current, selected) is { } reach)
                    text = text?.TrimEnd() + "\n" + LabelText.BreakLines(reach, LongestTagLine);

                if (!string.IsNullOrEmpty(text) && TryGetLabelAnchor(selected, out Vector3 anchor))
                    labels.Add(TextLabel.World(text, anchor, _textWhite, overlay,
                                               _alignTopLeft, _objectTagOffset));
            }

            if (ShowOtherObjects)
            {
                foreach (var room in rooms)
                {
                    if (room is null)
                        continue;

                    foreach (var memo in _visibility.GetMemos(room))
                    {
                        if (memo.AlwaysDisplay && !ReferenceEquals(memo, selected) && !string.IsNullOrEmpty(memo.Text))
                            labels.Add(TextLabel.World(memo.Text, memo.WorldPosition, _textWhite, overlay, _alignTopLeft, _objectTagOffset));
                    }
                }
            }

            // --- Texts of extensions ----------------------------------------
            if (_marks.Labels.Count > 0)
                AddMarkLabels(labels, rooms, overlay);

            return labels;
        }

        private static void AddRoomNames(List<TextLabel> labels, ReadOnlySpan<Room> rooms, RoomVisibility visibility, bool overlay)
        {
            foreach (Room room in rooms)
            {
                if (room is not null)
                    labels.Add(TextLabel.World(room.Name, visibility.GetWorldCenter(room), _textWhite, overlay, _alignCenter));
            }
        }

        private void AddMarkLabels(List<TextLabel> labels, ReadOnlySpan<Room> rooms, bool overlay)
        {
            foreach (Room room in rooms)
            {
                if (room is null || !_marks.Labels.TryGetValue(room, out List<LevelMarks.PlacedLabel>? marks))
                    continue;

                foreach (LevelMarks.PlacedLabel mark in marks)
                    labels.Add(TextLabel.World(mark.Text, room.WorldPos + mark.Position, mark.Color, overlay, _alignTopLeft, _objectTagOffset));
            }
        }

        private void AddCardinalDirections(List<TextLabel> labels, Room room, bool overlay)
        {
            bool legacyDirections = View.UseRoomEditorDirections;
            var center = _visibility.GetWorldCenter(room);
            var east = Vector3.UnitX * (room.NumXSectors * Level.HalfSectorSizeUnit);
            var north = Vector3.UnitZ * (room.NumZSectors * Level.HalfSectorSizeUnit);

            labels.Add(TextLabel.World(legacyDirections ? "+Z (East)" : "+Z (North)", center + north, _textWhite, overlay, _alignCenter));
            labels.Add(TextLabel.World(legacyDirections ? "-Z (West)" : "-Z (South)", center - north, _textWhite, overlay, _alignCenter));
            labels.Add(TextLabel.World(legacyDirections ? "+X (South)" : "+X (East)", center + east, _textWhite, overlay, _alignCenter));
            labels.Add(TextLabel.World(legacyDirections ? "-X (North)" : "-X (West)", center - east, _textWhite, overlay, _alignCenter));
        }

        private void AddDebugString(List<TextLabel> labels, ObjectInstance? selected, bool overlay)
        {
            string debug = "";

            if (View.ShowFps)
            {
                double dt = _fpsWatch.Elapsed.TotalSeconds;
                _fpsWatch.Restart();
                if (dt > 0)
                {
                    double instant = 1.0 / dt;
                    // Light smoothing so the read-out doesn't flicker.
                    _fps = _fps <= 0 ? instant : _fps * 0.9 + instant * 0.1;
                }
                debug += "FPS: " + Math.Round(_fps, 1) + "\n";
            }

            if (selected != null)
                debug += "Selected Object: " + selected.ToShortString() + "\n";

            if (GetFogNote() is not FogNote.None and var note)
                debug = debug.TrimEnd('\n') + "\n" + _localization[GetFogNoteKey(note)];

            if (debug.Length > 0)
                labels.Add(TextLabel.Screen(debug.Trim('\n'), new Vector2(10f, 10f),
                                            _textWhite, overlay, _alignTopLeft));
        }

        private static string GetFogNoteKey(FogNote note) => note switch
        {
            FogNote.NoLevel => "~TombEditor.Viewport.FogNoLevel",
            FogNote.NotPlain => "~TombEditor.Viewport.FogNotPlain",
            FogNote.NoDistance => "~TombEditor.Viewport.FogNoDistance",
            FogNote.NoBulbs => "~TombEditor.Viewport.FogNoBulbs",
            _ => "~TombEditor.Viewport.FogNoScript"
        };

        private bool ShowObjectTag(ObjectInstance instance, ReadOnlySpan<Room> rooms)
        {
            if (instance.Room is null || !rooms.Contains(instance.Room))
                return false;

            // Missing models and hidden imported geometry use the service marker pass.
            var settings = _document.Value.Level.Settings;
            return instance switch
            {
                GhostBlockInstance => ShowGhostBlocks,
                VolumeInstance => DrawsVolumes,
                MoveableInstance moveable => ShowMoveables && (ShowOtherObjects || settings.WadTryGetMoveable(moveable.WadObjectId) is not null),
                StaticInstance stat => ShowStatics && (ShowOtherObjects || settings.WadTryGetStatic(stat.WadObjectId) is not null),
                ImportedGeometryInstance geometry => ShowImportedGeometry &&
                    (ShowOtherObjects || (!geometry.Hidden && geometry.Model?.LoadedModel is { Meshes.Count: > 0 })),
                CameraInstance or FlybyCameraInstance => ShowOtherObjects && _viewport.CameraPreview == CameraPreviewType.None,
                _ => ShowOtherObjects
            };
        }

        private static (Vector3 From, Vector3 To) BuildHeightLine(PositionBasedObjectInstance instance)
        {
            var floor = instance.Position;
            floor.Y = GetFloorHeight(instance.Room, floor);
            return (instance.WorldPosition, instance.Room.WorldPos + floor);
        }

        // World-space anchor for an object's detailed tag. For position-based
        // objects this is the object origin; ghost blocks use their centre.
        private static bool TryGetLabelAnchor(ObjectInstance obj, out Vector3 anchor)
        {
            if (obj is PositionBasedObjectInstance pbi && pbi.Room != null)
            {
                anchor = pbi.Room.WorldPos + pbi.Position;
                return true;
            }
            if (obj is GhostBlockInstance ghost && ghost.Room != null)
            {
                anchor = ghost.CenterMatrix(ghost.SelectedFloor).Translation;
                return true;
            }
            anchor = default;
            return false;
        }

        // The per-type detailed label, ported verbatim from the legacy
        // Panel3DDraw text tags. Returns null for object kinds the legacy
        // renderer never labelled (portals, sector triggers, ...).
        private string? GetObjectLabelString(ObjectInstance obj)
        {
            switch (obj)
            {
                case LightInstance light:
                    return light.Type.ToString().SplitCamelcase() + " Light" + "\n" +
                           GetObjectPositionString(light.Room, light);

                case CameraInstance camera:
                    return "Camera " +
                           (camera.CameraMode == CameraInstanceMode.Locked ? "(Locked)" :
                            camera.CameraMode == CameraInstanceMode.Sniper ? "(Sniper)" : "") +
                           camera.GetScriptIDOrName() + "\n" +
                           GetObjectPositionString(camera.Room, camera) + GetObjectTriggerString(camera);

                case FlybyCameraInstance flyby:
                    return "Flyby cam (" + flyby.Sequence + ":" + flyby.Number + ") " +
                           flyby.GetScriptIDOrName() + "\n" +
                           GetObjectPositionString(flyby.Room, flyby) + GetObjectTriggerString(flyby);

                case SinkInstance sink:
                    return sink.ToShortString() + "\n" +
                           GetObjectPositionString(sink.Room, sink) + GetObjectTriggerString(sink);

                case SoundSourceInstance sound:
                    return "Sound source ID " +
                           (sound.SoundId != -1 ? sound.SoundId + ": " + sound.SoundNameToDisplay
                                                : "No sound assigned yet") +
                           sound.GetScriptIDOrName() + "\n" +
                           GetObjectPositionString(sound.Room, sound);

                case SpriteInstance sprite:
                    return sprite.ShortName() + "\n" +
                           GetObjectPositionString(sprite.Room, sprite);

                case MemoInstance memo:
                    return memo.Text;

                case GhostBlockInstance ghost:
                    return ghost.InfoMessage();

                case VolumeInstance volume:
                    return volume.ToString();

                case MoveableInstance moveable:
                    if (_document.Value.Level.Settings.WadTryGetMoveable(moveable.WadObjectId) != null)
                        return moveable.ItemType.MoveableId.ShortName(_document.Value.Level.Settings.GameVersion) +
                               moveable.GetScriptIDOrName() + "\n" +
                               GetObjectPositionString(moveable.Room, moveable) + "\n" +
                               GetObjectRotationString(moveable) +
                               (moveable.Ocb == 0 ? string.Empty : "\nOCB: " + moveable.Ocb) +
                               GetObjectTriggerString(moveable);
                    return moveable.ShortName() + "\nUnavailable " + moveable.ItemType +
                           moveable.GetScriptIDOrName() + "\n" +
                           GetObjectPositionString(moveable.Room, moveable) + GetObjectTriggerString(moveable);

                case StaticInstance stat:
                    if (_document.Value.Level.Settings.WadTryGetStatic(stat.WadObjectId) != null)
                        return stat.ItemType.StaticId.ToString(_document.Value.Level.Settings.GameVersion) +
                               stat.GetScriptIDOrName() + "\n" +
                               GetObjectPositionString(stat.Room, stat) + "\n" +
                               "Rotation Y: " + Math.Round(stat.RotationY, 2) +
                               GetObjectTriggerString(stat);
                    return stat.ShortName() + "\nUnavailable " + stat.ItemType +
                           GetObjectTriggerString(stat);

                case ImportedGeometryInstance imported:
                    if (imported.Model?.LoadedModel != null
                        && imported.Model.LoadedModel.Meshes.Count != 0 && !imported.Hidden)
                        return imported + "\n" +
                               GetObjectPositionString(imported.Room, imported) + "\n" +
                               GetObjectRotationString(imported) + "\n" +
                               "Scale: " + imported.Scale + "\n" +
                               "Triangles: " + imported.Model.LoadedModel.TotalTriangles;
                    return imported.ToString();

                default:
                    return null;
            }
        }
    }
}
