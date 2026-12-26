#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using TombEditor.Selection;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.StatusBar;

/// <summary>
/// The status bar shown at the very bottom of the window. It has five fields: the selected room
/// summary, the world-space selection area, the local selection size, a hint about a selected diagonal
/// step that the engine of the level does not collide with as it is drawn, and the autosave status.
/// The texts of the other fields and their formatting are fixed; users and documentation rely on them.
/// </summary>
public partial class StatusBarViewModel : ObservableObject
{
    private readonly Editor _editor;
    private ILocalizationService? _localizationService;
    private bool _disposed;

    [ObservableProperty] private string _selectedRoomText = "Selected room: None";
    [ObservableProperty] private string _selectionAreaText = "Area: None";
    [ObservableProperty] private string _selectionSizeText = "Size: None";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasStepHint))] private string _stepHintText = string.Empty;
    [ObservableProperty] private string? _stepHintTooltip;
    [ObservableProperty] private string _autosaveText = string.Empty;
    [ObservableProperty] private bool _autosaveFailed;

    public StatusBarViewModel(Editor editor)
    {
        _editor = editor;
        _editor.EditorEventRaised += OnEditorEventRaised;

        UpdateRoom();
        UpdateSelection();
    }

    /// <summary>Gets a value indicating whether the hint about a diagonal step is shown.</summary>
    public bool HasStepHint
        => StepHintText.Length > 0;

    /// <summary>Starts to show the hints about diagonal steps; without a call the bar shows none.</summary>
    /// <param name="localizationService">The texts of the program.</param>
    public void ShowStepHints(ILocalizationService localizationService)
    {
        _localizationService = localizationService.WithKeysFor(this);
        UpdateStepHint();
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
            UpdateStepHint();
        }

        // Another engine can hold a step that the last one did not, and a ghost block can have a step of its own.
        if (obj is Editor.GameVersionChangedEvent or Editor.LevelChangedEvent or Editor.SelectedObjectChangedEvent or Editor.ObjectChangedEvent { Object: GhostBlockInstance })
            UpdateStepHint();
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

        SelectionAreaText = "Area: " +
            "(" + (room.Position.X + _editor.SelectedSectors.Bounds.X0) + ", " + (room.Position.Z + _editor.SelectedSectors.Bounds.Y0) + ") \u2192 " +
            "(" + (room.Position.X + _editor.SelectedSectors.Bounds.X1) + ", " + (room.Position.Z + _editor.SelectedSectors.Bounds.Y1) + ")" +
            " | y = [" + (minHeight == int.MaxValue || maxHeight == int.MinValue ? "N/A" : posY + minHeight + ", " + (posY + maxHeight)) + "]";

        // A selection of another shape than a rectangle also says how many of the sectors of its bounds it holds.
        SelectionSizeText = "Size: " + (1 + Math.Abs(_editor.SelectedSectors.Size.X)) +
            " x " + (1 + Math.Abs(_editor.SelectedSectors.Size.Y)) +
            (region.IsWholeRectangle ? string.Empty : " (" + region.Count + " sectors)");
    }

    private void UpdateStepHint()
    {
        if (_localizationService is null)
            return;

        string engine = _editor.Level.Settings.Engine.Name;

        // A property that keeps its value raises nothing, so a drag that goes on over the limit changes the bar once.
        (StepHintText, StepHintTooltip) = FindSelectedIssue() switch
        {
            DiagonalStepIssue.Uneven => (_localizationService.Format("UnevenDiagonalStep", engine), _localizationService.Format("UnevenDiagonalStepTooltip", engine)),
            DiagonalStepIssue.OneSlopeStep => (_localizationService.Format("OneSlopeDiagonalStep", engine), _localizationService.Format("OneSlopeDiagonalStepTooltip", engine)),
            DiagonalStepIssue.Crossing => (_localizationService.Format("CrossingDiagonalStep", engine), _localizationService.Format("CrossingDiagonalStepTooltip", engine)),
            DiagonalStepIssue.MissedStep => (_localizationService.Format("MissedDiagonalStep", engine), _localizationService.Format("MissedDiagonalStepTooltip", engine)),
            DiagonalStepIssue.OneSlope => (_localizationService.Format("OneSlopeGhostBlock", engine), _localizationService.Format("OneSlopeGhostBlockTooltip", engine)),
            DiagonalStepIssue.ReplacedDiagonal => (_localizationService["ReplacedDiagonal"], _localizationService["ReplacedDiagonalTooltip"]),
            _ => (string.Empty, null)
        };
    }

    // The worst issue of a diagonal step of the selected sectors or of the sector of the selected ghost block.
    private DiagonalStepIssue FindSelectedIssue()
    {
        var found = DiagonalStepIssue.None;

        if (_editor.SelectedObject is GhostBlockInstance { Room: { } roomOfGhostBlock } ghostBlock)
            found = FindIssue(roomOfGhostBlock, ghostBlock.SectorPosition);

        if (_editor.SelectedRoom is not { } room || !_editor.SelectedSectors.Valid)
            return found;

        // An undo that makes the room smaller tells about the room before it puts the selection back.
        foreach (VectorInt2 position in _editor.SelectedSectors.Region.Intersect(room.LocalArea).SectorsWidened())
        {
            DiagonalStepIssue issue = FindIssue(room, position);

            if (issue > found)
                found = issue;
        }

        return found;
    }

    private static DiagonalStepIssue FindIssue(Room room, VectorInt2 position)
    {
        DiagonalStepIssue floor = DiagonalStepIssues.Find(room, position, floor: true);
        DiagonalStepIssue ceiling = DiagonalStepIssues.Find(room, position, floor: false);

        return floor > ceiling ? floor : ceiling;
    }
}
