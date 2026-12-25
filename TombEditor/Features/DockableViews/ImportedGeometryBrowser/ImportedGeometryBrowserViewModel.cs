#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Features.DockableViews.ResourcePreview;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.DockableViews.ImportedGeometryBrowser;

public sealed class ImportedGeometryItem
{
    public ImportedGeometry Geometry { get; }
    public string DisplayName { get; }

    public ImportedGeometryItem(ImportedGeometry geometry, TRVersion.Game gameVersion)
    {
        Geometry = geometry;
        DisplayName = geometry.ToString(gameVersion);
    }
}

internal partial class ImportedGeometryBrowserViewModel : ObservableObject
{
    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<IPickService> _picks;
    private readonly ICurrent<ObjectSelectionCommands> _search;
    private readonly ISettings _settings;
    private bool _suppressEditorSync;
    private bool _disposed;

    /// <summary>Gets the preview loading state and resource replacement action.</summary>
    public ResourcePreviewViewModel Preview { get; }

    public ObservableCollection<ImportedGeometryItem> Geometries { get; } = new();

    /// <summary>Gets a value indicating whether the panel is choosing the geometry that it shows by itself, which is no reason to bring it to the front.</summary>
    public bool IsChoosingShownGeometry { get; private set; }

    private ImportedGeometryItem? _selectedGeometry;
    public ImportedGeometryItem? SelectedGeometry
    {
        get => _selectedGeometry;
        set
        {
            if (!SetProperty(ref _selectedGeometry, value))
                return;

            ((RelayCommand)PreviousCommand).NotifyCanExecuteChanged();
            ((RelayCommand)NextCommand).NotifyCanExecuteChanged();
            ((RelayCommand)LocateCommand).NotifyCanExecuteChanged();

            SelectedGeometryChanged?.Invoke(this, value?.Geometry);

            if (_suppressEditorSync)
                return;

            if (value?.Geometry is { } geo)
                _picks.Value.ChooseItems([geo]);
        }
    }

    // The preview also reframes when a different tool chooses the displayed geometry again.
    public event EventHandler<ImportedGeometry?>? SelectedGeometryChanged;

    /// <summary>Raised when the panel asks to be brought to the front, because a geometry was chosen elsewhere.</summary>
    public event EventHandler? ActivationRequested;

    /// <summary>Raised when the settings of the preview may have changed.</summary>
    public event EventHandler? PreviewSettingsChanged;

    /// <summary>Gets a value indicating whether the preview turns the geometry that it shows.</summary>
    public bool AnimatesPreview => _settings.Get(ItemPreviewSettings.Animate);

    public ICommand AddCommand { get; }
    public ICommand PreviousCommand { get; }
    public ICommand NextCommand { get; }
    public ICommand LocateCommand { get; }

    /// <summary>Initializes a new instance of the <see cref="ImportedGeometryBrowserViewModel"/> class, which follows the open level until <see cref="Cleanup"/>.</summary>
    /// <param name="preview">The state of the preview, which ends with this view model.</param>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="sessions">Holds the open level.</param>
    /// <param name="picks">The items that the user chose.</param>
    /// <param name="search">Shows the objects of a geometry.</param>
    /// <param name="settings">The settings of the editor.</param>
    /// <param name="actions">Gives the commands.</param>
    public ImportedGeometryBrowserViewModel(
        ResourcePreviewViewModel preview,
        ViewMessages messages,
        ILevelSessionHost sessions,
        ICurrent<IPickService> picks,
        ICurrent<ObjectSelectionCommands> search,
        ISettings settings,
        IPanelActions actions)
    {
        Preview = preview;
        _messages = messages;
        _sessions = sessions;
        _picks = picks;
        _search = search;
        _settings = settings;

        messages.For(this)
            .On<LoadedImportedGeometriesChangedMessage>(static (browser, _) => browser.OnGeometriesChanged())
            .On<GameVersionChangedMessage>(static (browser, _) => browser.OnGeometriesChanged())
            .On<ChosenItemsChangedMessage>(static (browser, change) => browser.OnChosenItemsChanged(change))
            .On<SettingsAppliedMessage>(static (browser, _) => browser.PreviewSettingsChanged?.Invoke(browser, EventArgs.Empty));

        ICommand place = actions.GetCommand("AddImportedGeometry");

        AddCommand = new RelayCommand(() => PlaceSelected(place));

        PreviousCommand = new RelayCommand(SelectPrevious, () => Geometries.Count > 0);
        NextCommand = new RelayCommand(SelectNext, () => Geometries.Count > 0);
        LocateCommand = new RelayCommand(LocateSelected, () => SelectedGeometry is not null);
    }

    public void Cleanup()
    {
        if (_disposed)
            return;
        _disposed = true;
        Preview.Dispose();
        _messages.Stop(this);
    }

    private void OnGeometriesChanged()
    {
        RebuildList();
        ChooseShownGeometry();
    }

    private void OnChosenItemsChanged(ChosenItemsChangedMessage change)
    {
        if (change.Current.OfType<ImportedGeometry>().FirstOrDefault() is not { } geo)
            return;

        ShowChosenGeometry(geo);

        if (!IsChoosingShownGeometry)
            ActivationRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ShowChosenGeometry(ImportedGeometry geo)
    {
        if (SelectedGeometry?.Geometry == geo)
        {
            SelectedGeometryChanged?.Invoke(this, geo);
            return;
        }

        _suppressEditorSync = true;

        try
        {
            SelectedGeometry = Geometries.FirstOrDefault(g => g.Geometry == geo);
        }
        finally
        {
            _suppressEditorSync = false;
        }
    }

    private void RebuildList()
    {
        _suppressEditorSync = true;
        try
        {
            var previousGeometry = SelectedGeometry?.Geometry;

            Geometries.Clear();

            if (_sessions.Current?.Level.Settings is not { } settings)
            {
                SelectedGeometry = null;
                return;
            }

            var gameVersion = settings.GameVersion;
            foreach (var geo in settings.ImportedGeometries
                .Where(g => g.LoadException is null && g.LoadedModel is not null))
            {
                Geometries.Add(new ImportedGeometryItem(geo, gameVersion));
            }

            // Preserve current selection across rebuilds; fall back to first item.
            SelectedGeometry =
                Geometries.FirstOrDefault(g => g.Geometry == previousGeometry)
                ?? Geometries.FirstOrDefault();
        }
        finally
        {
            _suppressEditorSync = false;
            ((RelayCommand)PreviousCommand).NotifyCanExecuteChanged();
            ((RelayCommand)NextCommand).NotifyCanExecuteChanged();
        }
    }

    // The geometry that the list shows is chosen when nothing else is, or when the chosen geometries are gone.
    private void ChooseShownGeometry()
    {
        if (SelectedGeometry?.Geometry is not { } shown)
            return;

        if (_picks.Value.ChosenItems.Any(item => item is not ImportedGeometry geo || Geometries.Any(entry => entry.Geometry == geo)))
            return;

        IsChoosingShownGeometry = true;

        try
        {
            _picks.Value.ChooseItems([shown]);
        }
        finally
        {
            IsChoosingShownGeometry = false;
        }
    }

    // The command places the chosen geometry of the editor. An item chosen in another browser
    // leaves the selection of the list as it is, so the geometry that the panel shows is chosen first.
    private void PlaceSelected(ICommand place)
    {
        if (SelectedGeometry?.Geometry is { } geo && !_picks.Value.ChosenItems.Contains(geo))
            _picks.Value.ChooseItems([geo]);

        place.Execute(null);
    }

    private void SelectPrevious()
    {
        if (Geometries.Count == 0)
            return;

        var index = SelectedGeometry is null ? 0 : Geometries.IndexOf(SelectedGeometry);
        SelectedGeometry = Geometries[(index - 1 + Geometries.Count) % Geometries.Count];
    }

    private void SelectNext()
    {
        if (Geometries.Count == 0)
            return;

        var index = SelectedGeometry is null ? -1 : Geometries.IndexOf(SelectedGeometry);
        SelectedGeometry = Geometries[(index + 1) % Geometries.Count];
    }

    private void LocateSelected()
    {
        if (SelectedGeometry?.Geometry is { } geo)
            _search.Value.LocateImportedGeometry(geo);
    }
}
