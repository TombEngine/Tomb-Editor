#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System;
using TombEditor.AutoSave;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.StatusBar;

/// <summary>
/// The status bar shown at the very bottom of the window. It has five fields: the selected room
/// summary, the world-space selection area, the local selection size, a hint about a selected diagonal
/// step that the engine of the level does not collide with as it is drawn, and, in the middle, the autosave status.
/// The texts of the other fields and their formatting are fixed; users and documentation rely on them.
/// </summary>
internal partial class StatusBarViewModel : ObservableObject
{
    private readonly ICurrent<ISelectionService> _selection;
    private readonly ICurrent<ILevelDocument> _document;
    private readonly ViewMessages _messages;
    private ILocalizationService? _localizationService;
    private bool _disposed;

    [ObservableProperty] private string _selectedRoomText = "Selected room: None";
    [ObservableProperty] private string _selectionAreaText = "Area: None";
    [ObservableProperty] private string _selectionSizeText = "Size: None";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasStepHint))] private string _stepHintText = string.Empty;
    [ObservableProperty] private string? _stepHintTooltip;
    [ObservableProperty] private string _autosaveText = string.Empty;
    [ObservableProperty] private string _autosaveShortText = string.Empty;
    [ObservableProperty] private string? _autosaveTooltip;
    [ObservableProperty] private bool _autosaveFailed;

    /// <summary>Initializes a new instance of the <see cref="StatusBarViewModel"/> class, which hears the messages from now on, until <see cref="Cleanup"/>.</summary>
    /// <param name="selection">The selection of the open level.</param>
    /// <param name="document">The document of the open level.</param>
    /// <param name="messages">Hands the messages to the bar.</param>
    public StatusBarViewModel(ICurrent<ISelectionService> selection, ICurrent<ILevelDocument> document, ViewMessages messages)
    {
        _selection = selection;
        _document = document;
        _messages = messages;

        messages.For(this)
            .On<LevelOpenedMessage>(static (bar, _) => bar.ShowLevel())
            .On<LevelFileNameChangedMessage>(static (bar, _) => bar.ClearAutosave())
            .On<AutoSaveCompletedMessage>(static (bar, message) => bar.ShowAutosave(message))
            .On<RoomSelectionChangedMessage>(static (bar, message) =>
            {
                if (message.IsOtherRoom)
                    bar.ShowSelectedRoom();
            })
            .On<RoomGeometryChangedMessage>(static (bar, message) => bar.ShowChange(message.Room))
            .On<RoomPositionChangedMessage>(static (bar, message) => bar.ShowChange(message.Room))
            .On<RoomSectorPropertiesChangedMessage>(static (bar, message) => bar.ShowChange(message.Room))
            .On<RoomPropertiesChangedMessage>(static (bar, _) => bar.UpdateRoom())
            .On<SectorSelectionChangedMessage>(static (bar, _) => bar.ShowSectors())

            // Another engine can hold a step that the last one did not, and a ghost block can have a step of its own.
            .On<GameVersionChangedMessage>(static (bar, _) => bar.UpdateStepHint())
            .On<ObjectSelectionChangedMessage>(static (bar, _) => bar.UpdateStepHint())
            .On<ObjectChangedMessage>(static (bar, message) =>
            {
                if (message.Object is GhostBlockInstance)
                    bar.UpdateStepHint();
            });

        UpdateRoom();
        UpdateSelection();
    }

    /// <summary>Gets a value indicating whether the hint about a diagonal step is shown.</summary>
    public bool HasStepHint
        => StepHintText.Length > 0;

    /// <summary>Starts to show the hints about diagonal steps and the autosave status; without a call the bar shows neither.</summary>
    /// <param name="localizationService">The texts of the program.</param>
    public void Translate(ILocalizationService localizationService)
    {
        _localizationService = localizationService.WithKeysFor(this);
        UpdateStepHint();
    }

    public void Cleanup()
    {
        if (_disposed)
            return;
        _disposed = true;
        _messages.Stop(this);
    }

    private void ClearAutosave()
    {
        AutosaveText = AutosaveShortText = string.Empty;
        AutosaveTooltip = null;
        AutosaveFailed = false;
    }

    private void ShowAutosave(AutoSaveCompletedMessage autosave)
    {
        if (_localizationService is null)
            return;

        // The time in the bar is short, in the format of the user; the tooltip has the rest.
        bool success = autosave.Error is null;

        AutosaveText = success ? _localizationService.Format("Autosaved", autosave.Time.ToString("t")) : _localizationService["AutosaveFailed"];
        AutosaveFailed = !success;
        AutosaveShortText = success ? _localizationService["AutosavedShort"] : string.Empty;
        AutosaveTooltip = (success ? autosave.FileName : autosave.Error!.Message) + Environment.NewLine + autosave.Time;
    }

    private void ShowLevel()
    {
        ClearAutosave();
        UpdateRoom();
        UpdateStepHint();
    }

    private void ShowChange(Room room)
    {
        if (room == _selection.Value.Room)
            ShowSelectedRoom();
        else if (_selection.Value.Object is GhostBlockInstance ghostBlock && ghostBlock.Room == room) // Its room need not be the selected one.
            UpdateStepHint();
    }

    private void ShowSelectedRoom()
    {
        UpdateRoom();
        ShowSectors();
    }

    private void ShowSectors()
    {
        UpdateSelection();
        UpdateStepHint();
    }

    private void UpdateRoom()
    {
        var room = _selection.Value.Room;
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
        ISelectionService selection = _selection.Value;
        var room = selection.Room;
        SectorSelection sectors = selection.Sectors;

        if (room == null || !sectors.Valid)
        {
            SelectionAreaText = "Area: None";
            SelectionSizeText = "Size: None";
            return;
        }

        SectorRegion region = sectors.Region;

        float
            posY = room.Position.Y / (float)Level.FullClickHeight,
            minHeight = SectorRegionHeights.LowestFloor(room, region) / (float)Level.FullClickHeight,
            maxHeight = SectorRegionHeights.HighestCeiling(room, region) / (float)Level.FullClickHeight;

        SelectionAreaText = "Area: " +
            "(" + (room.Position.X + sectors.Bounds.X0) + ", " + (room.Position.Z + sectors.Bounds.Y0) + ") \u2192 " +
            "(" + (room.Position.X + sectors.Bounds.X1) + ", " + (room.Position.Z + sectors.Bounds.Y1) + ")" +
            " | y = [" + (minHeight == int.MaxValue || maxHeight == int.MinValue ? "N/A" : posY + minHeight + ", " + (posY + maxHeight)) + "]";

        // A selection of another shape than a rectangle also says how many of the sectors of its bounds it holds.
        SelectionSizeText = "Size: " + (1 + Math.Abs(sectors.Size.X)) +
            " x " + (1 + Math.Abs(sectors.Size.Y)) +
            (region.IsWholeRectangle ? string.Empty : " (" + region.Count + " sectors)");
    }

    private void UpdateStepHint()
    {
        if (_localizationService is null)
            return;

        string engine = _document.Value.Level.Settings.Engine.Name;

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
        ISelectionService selection = _selection.Value;
        SectorSelection sectors = selection.Sectors;

        if (selection.Object is GhostBlockInstance { Room: { } roomOfGhostBlock } ghostBlock)
            found = FindIssue(roomOfGhostBlock, ghostBlock.SectorPosition);

        if (selection.Room is not { } room || !sectors.Valid)
            return found;

        // An undo that makes the room smaller tells about the room before it puts the selection back.
        foreach (VectorInt2 position in sectors.Region.Intersect(room.LocalArea).SectorsWidened())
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
