#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using TombEditor.Selection;
using TombLib.LevelData;

namespace TombEditor.Features.StatusBar;

/// <summary>
/// The status bar shown at the very bottom of the window. It has four fields: the selected room
/// summary, the world-space selection area, the local selection size and the autosave status.
/// The texts and their formatting are fixed; users and documentation rely on them.
/// </summary>
public partial class StatusBarViewModel : ObservableObject
{
    private readonly Editor _editor;
    private bool _disposed;

    [ObservableProperty] private string _selectedRoomText = "Selected room: None";
    [ObservableProperty] private string _selectionAreaText = "Area: None";
    [ObservableProperty] private string _selectionSizeText = "Size: None";
    [ObservableProperty] private string _autosaveText = string.Empty;
    [ObservableProperty] private bool _autosaveFailed;

    public StatusBarViewModel(Editor editor)
    {
        _editor = editor;
        _editor.EditorEventRaised += OnEditorEventRaised;

        UpdateRoom();
        UpdateSelection();
    }

    public void Cleanup()
    {
        if (_disposed)
            return;
        _disposed = true;
        _editor.EditorEventRaised -= OnEditorEventRaised;
    }

    private void OnEditorEventRaised(IEditorEvent obj)
    {
        // Clear autosave information
        if (obj is Editor.LevelChangedEvent or Editor.LevelFileNameChangedEvent)
        {
            AutosaveText = string.Empty;
            AutosaveFailed = false;
        }

        // Update autosave status
        if (obj is Editor.AutosaveEvent autosave)
        {
            bool success = autosave.Exception == null;
            AutosaveText = success ? "Autosave OK: " + autosave.Time : "Autosave failed!";
            AutosaveFailed = !success;
        }

        // Update room information
        if (obj is Editor.InitEvent
            or Editor.LevelChangedEvent
            or Editor.SelectedRoomChangedEvent
            || _editor.IsSelectedRoomEvent(obj as Editor.RoomGeometryChangedEvent)
            || _editor.IsSelectedRoomEvent(obj as Editor.RoomPositionChangedEvent)
            || _editor.IsSelectedRoomEvent(obj as Editor.RoomSectorPropertiesChangedEvent)
            || obj is Editor.RoomPropertiesChangedEvent)
        {
            UpdateRoom();
        }

        // Update selection information
        if (obj is Editor.SelectedRoomChangedEvent
            || _editor.IsSelectedRoomEvent(obj as Editor.RoomGeometryChangedEvent)
            || _editor.IsSelectedRoomEvent(obj as Editor.RoomPositionChangedEvent)
            || _editor.IsSelectedRoomEvent(obj as Editor.RoomSectorPropertiesChangedEvent)
            || obj is Editor.SelectedSectorsChangedEvent)
        {
            UpdateSelection();
        }
    }

    private void UpdateRoom()
    {
        var room = _editor.SelectedRoom;
        if (room == null)
        {
            SelectedRoomText = "Selected room: None";
            return;
        }

        float
            posY = room.Position.Y / (float)Level.FullClickHeight,
            lowestCorner = room.GetLowestCorner() / (float)Level.FullClickHeight,
            highestCorner = room.GetHighestCorner() / (float)Level.FullClickHeight;

        SelectedRoomText = "Selected room: " +
            "Name = " + room + " | " +
            "Size = " + (room.NumXSectors - 2) + " x " + (room.NumZSectors - 2) + " | " +
            "Pos = (" + room.Position.X + ", " + posY + ", " + room.Position.Z + ") | " +
            "Floor = " + (posY + lowestCorner) + " | " +
            "Ceiling = " + (posY + highestCorner);
    }

    private void UpdateSelection()
    {
        var room = _editor.SelectedRoom;
        if (room == null || !_editor.SelectedSectors.Valid)
        {
            SelectionAreaText = "Area: None";
            SelectionSizeText = "Size: None";
            return;
        }

        SectorRegion region = _editor.SelectedSectors.Region;

        float
            posY = room.Position.Y / (float)Level.FullClickHeight,
            minHeight = SectorRegionHeights.LowestFloor(room, region) / (float)Level.FullClickHeight,
            maxHeight = SectorRegionHeights.HighestCeiling(room, region) / (float)Level.FullClickHeight;

        SelectionAreaText = "Area = " +
            "(" + (room.Position.X + _editor.SelectedSectors.Bounds.X0) + ", " + (room.Position.Z + _editor.SelectedSectors.Bounds.Y0) + ") \u2192 " +
            "(" + (room.Position.X + _editor.SelectedSectors.Bounds.X1) + ", " + (room.Position.Z + _editor.SelectedSectors.Bounds.Y1) + ")" +
            " | y = [" + (minHeight == int.MaxValue || maxHeight == int.MinValue ? "N/A" : posY + minHeight + ", " + (posY + maxHeight)) + "]";

        // A selection of another shape than a rectangle also says how many of the sectors of its bounds it holds.
        SelectionSizeText = "Size = " + (1 + Math.Abs(_editor.SelectedSectors.Size.X)) +
            " x " + (1 + Math.Abs(_editor.SelectedSectors.Size.Y)) +
            (region.IsWholeRectangle ? string.Empty : " (" + region.Count + " sectors)");
    }
}
