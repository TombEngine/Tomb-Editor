#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.Wad.Catalog;
using TombLib.Workbench.Settings;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.ResizeRoom;

internal partial class ResizeRoomWindowViewModel : DialogViewModel
{
    private readonly ILocalizationService _localizationService;

    private bool _updatingBounds;

    public Room Room { get; }

    /// <summary>Gets the settings of the user, which the preview of the room draws with.</summary>
    public ISettings Settings { get; }

    /// <summary>Gets the coloring of the sectors, which the preview of the room draws with.</summary>
    public ISectorColoring Coloring { get; }

    public int RecommendedDimensions { get; }
    public string VisibleDimensions { get; }

    [ObservableProperty] private int _expandXNegative;
    [ObservableProperty] private int _expandXPositive;
    [ObservableProperty] private int _expandZNegative;
    [ObservableProperty] private int _expandZPositive;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOversized))]
    private bool _allowOversizedRooms;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UseWalls))]
    private bool _useFloor = true;

    public bool UseWalls
    {
        get => !UseFloor;
        set => UseFloor = !value;
    }

    [ObservableProperty] private int _minXNegative;
    [ObservableProperty] private int _maxXNegative;
    [ObservableProperty] private int _minXPositive;
    [ObservableProperty] private int _maxXPositive;
    [ObservableProperty] private int _minZNegative;
    [ObservableProperty] private int _maxZNegative;
    [ObservableProperty] private int _minZPositive;
    [ObservableProperty] private int _maxZPositive;

    public RectangleInt2 NewArea
        => RoomResize.NewArea(Room.SectorSize, new RoomSides(ExpandXNegative, ExpandXPositive, ExpandZNegative, ExpandZPositive));

    public bool IsOversized
        => AllowOversizedRooms && RoomResize.IsOversized(NewArea, RecommendedDimensions);

    public string AllowOversizedText => _localizationService.Format("AllowOversizedRooms", RecommendedDimensions - 2);

    public string OversizedWarning => _localizationService.Format("OversizedWarning", VisibleDimensions);

    public event System.Action? AreaChanged;

    public ResizeRoomWindowViewModel(
        Room roomToResize,
        RectangleInt2 newArea,
        LevelSession session,
        ISettings settings,
        ISectorColoring coloring,
        ILocalizationService? localizationService = null)
    {
        Room = roomToResize;
        Settings = settings;
        Coloring = coloring;
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        RecommendedDimensions = session.Level.Settings.Engine.LimitOf(Limit.RoomDimensions);
        VisibleDimensions = $"{RecommendedDimensions - 2}x{RecommendedDimensions - 2}";

        _updatingBounds = true;
        _expandXNegative = -newArea.X0;
        _expandZNegative = -newArea.Y0;
        _expandXPositive = newArea.X1 + 1 - roomToResize.NumXSectors;
        _expandZPositive = newArea.Y1 + 1 - roomToResize.NumZSectors;

        // A room that is too large already keeps its size until the user changes it, and the window says that it is too large.
        _allowOversizedRooms = RoomResize.IsOversized(NewArea, RecommendedDimensions);
        _updatingBounds = false;

        UpdateBounds();
    }

    partial void OnExpandXNegativeChanged(int value) => UpdateBounds();
    partial void OnExpandXPositiveChanged(int value) => UpdateBounds();
    partial void OnExpandZNegativeChanged(int value) => UpdateBounds();
    partial void OnExpandZPositiveChanged(int value) => UpdateBounds();
    partial void OnAllowOversizedRoomsChanged(bool value) => UpdateBounds();
    partial void OnUseFloorChanged(bool value) => AreaChanged?.Invoke();

    private void UpdateBounds()
    {
        if (_updatingBounds)
            return;

        _updatingBounds = true;

        int maxDimensions = RoomResize.MaxDimensions(RecommendedDimensions, AllowOversizedRooms);

        // The boxes show no number above their limit, so the numbers behind them follow the limit too.
        (ExpandXNegative, ExpandXPositive) = RoomResize.FitSides(Room.NumXSectors, ExpandXNegative, ExpandXPositive, maxDimensions);
        (ExpandZNegative, ExpandZPositive) = RoomResize.FitSides(Room.NumZSectors, ExpandZNegative, ExpandZPositive, maxDimensions);

        (MinXNegative, MaxXNegative) = RoomResize.SideRange(Room.NumXSectors, ExpandXPositive, maxDimensions);
        (MinXPositive, MaxXPositive) = RoomResize.SideRange(Room.NumXSectors, ExpandXNegative, maxDimensions);
        (MinZNegative, MaxZNegative) = RoomResize.SideRange(Room.NumZSectors, ExpandZPositive, maxDimensions);
        (MinZPositive, MaxZPositive) = RoomResize.SideRange(Room.NumZSectors, ExpandZNegative, maxDimensions);

        OnPropertyChanged(nameof(NewArea));
        OnPropertyChanged(nameof(IsOversized));
        OnPropertyChanged(nameof(OversizedWarning));

        _updatingBounds = false;

        AreaChanged?.Invoke();
    }

    [RelayCommand]
    private void Confirm() => RequestClose(true);

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
