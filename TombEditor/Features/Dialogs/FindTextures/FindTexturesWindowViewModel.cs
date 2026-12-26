#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Navigation;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Texturing;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.FindTextures;

public sealed record TextureSearchTypeItem(TextureSearchType Type, string DisplayName);

public sealed record FindTextureResult(Room Room, VectorInt2 Position)
{
    public string RoomName => Room.Name;
    public string Coordinates => $"{Position.X}, {Position.Y}";
}

internal partial class FindTexturesWindowViewModel : DialogViewModel
{
    private const uint MaxEntries = 1000;

    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ISelectionService> _selection;
    private readonly ICurrent<IPickService> _picks;
    private readonly ICurrent<RoomNavigation> _navigation;
    private readonly ICameraRequests _camera;
    private readonly ILocalizationService _localizationService;
    private bool _suppressNavigation = true;
    private bool _disposed;

    [ObservableProperty] private TextureSearchTypeItem _selectedSearchType;
    [ObservableProperty] private bool _onlySelectedRooms = true;
    [ObservableProperty] private string _statusText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NavigateToCommand))]
    private FindTextureResult? _selectedResult;

    public IReadOnlyList<TextureSearchTypeItem> SearchTypes { get; }
    public ObservableCollection<FindTextureResult> Results { get; } = new();

    public FindTexturesWindowViewModel(
        ViewMessages messages,
        ILevelSessionHost sessions,
        ICurrent<ISelectionService> selection,
        ICurrent<IPickService> picks,
        ICurrent<RoomNavigation> navigation,
        ICameraRequests camera,
        ILocalizationService? localizationService = null)
    {
        _messages = messages;
        _sessions = sessions;
        _selection = selection;
        _picks = picks;
        _navigation = navigation;
        _camera = camera;
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        SearchTypes = new List<TextureSearchTypeItem>
        {
            new(TextureSearchType.Empty, _localizationService["TypeEmpty"]),
            new(TextureSearchType.Invisible, _localizationService["TypeInvisible"]),
            new(TextureSearchType.Broken, _localizationService["TypeBroken"]),
            new(TextureSearchType.ExactMatch, _localizationService["TypeExactMatch"]),
            new(TextureSearchType.PartialMatch, _localizationService["TypePartialMatch"]),
            new(TextureSearchType.TextureSet, _localizationService["TypeTextureSet"])
        };

        _selectedSearchType = SearchTypes[0];

        messages.For(this)
            .On<LevelOpenedMessage>(static (window, _) => window.RunSearch())
            .On<RoomListChangedMessage>(static (window, _) => window.RemoveMissingRooms());
    }

    private Level Level => _sessions.Current!.Level;

    [RelayCommand]
    private void Close() => RequestClose(false);

    public void Cleanup()
    {
        if (_disposed)
            return;

        _disposed = true;
        _messages.Stop(this);
    }

    private void RemoveMissingRooms()
    {
        // Prune entries pointing at rooms that no longer exist.
        var alive = Results.Where(r => Level.Rooms.Contains(r.Room)).ToList();
        Results.Clear();
        foreach (FindTextureResult result in alive)
            Results.Add(result);
    }

    [RelayCommand]
    private void RunSearch()
    {
        TextureArea texture = _picks.Value.Texture;
        TextureArea canonical = texture.GetCanonicalTexture(texture.TextureIsTriangle);

        IReadOnlyList<(Room Room, VectorInt2 Sector)> hits = TextureSearch.Find(
            OnlySelectedRooms ? _selection.Value.Rooms : Level.ExistingRooms,
            Level.Settings,
            SelectedSearchType.Type,
            canonical,
            MaxEntries,
            out bool tooMany);

        _suppressNavigation = true;
        try
        {
            Results.Clear();
            foreach ((Room room, VectorInt2 sector) in hits)
                Results.Add(new FindTextureResult(room, sector));
            SelectedResult = null;
        }
        finally
        {
            _suppressNavigation = false;
        }

        if (tooMany)
            StatusText = _localizationService.Format("StatusTooMany", hits.Count);
        else if (hits.Count == 0)
            StatusText = _localizationService["StatusNoEntries"];
        else
            StatusText = _localizationService.Format("StatusFound", hits.Count);
    }

    private bool CanNavigateTo() => SelectedResult is not null;

    [RelayCommand(CanExecute = nameof(CanNavigateTo))]
    private void NavigateTo()
    {
        if (_suppressNavigation || SelectedResult is null)
            return;

        var entry = SelectedResult;

        if (Level.Rooms.Contains(entry.Room))
            _navigation.Value.SelectRoom(entry.Room);

        ISelectionService selection = _selection.Value;

        if (selection.Room is not null && !selection.Room.CoordinateInvalid(entry.Position))
            selection.SelectSectors(new SectorSelection { Start = entry.Position, End = entry.Position });

        _camera.MoveCameraToSector(entry.Position);
    }

    partial void OnSelectedResultChanged(FindTextureResult? value) => NavigateTo();
}
