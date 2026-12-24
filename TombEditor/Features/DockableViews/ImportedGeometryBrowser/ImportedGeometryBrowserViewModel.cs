#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Features.DockableViews.ResourcePreview;
using TombLib.LevelData;
using TombLib.Wad;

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

public partial class ImportedGeometryBrowserViewModel : ObservableObject
{
    private readonly Editor _editor;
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
                _editor.ChosenItems = new IWadObject[] { geo };
        }
    }

    // The preview also reframes when a different tool chooses the displayed geometry again.
    public event EventHandler<ImportedGeometry?>? SelectedGeometryChanged;

    public ICommand AddCommand { get; }
    public ICommand PreviousCommand { get; }
    public ICommand NextCommand { get; }
    public ICommand LocateCommand { get; }

    public ImportedGeometryBrowserViewModel(Editor editor)
    {
        _editor = editor;
        Preview = new ResourcePreviewViewModel(editor, importedGeometry: true);
        _editor.EditorEventRaised += OnEditorEventRaised;

        ICommand place = HostedCommands.GetCommand("AddImportedGeometry", _editor);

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
        _editor.EditorEventRaised -= OnEditorEventRaised;
    }

    private void OnEditorEventRaised(IEditorEvent obj)
    {
        if (obj is Editor.LoadedImportedGeometriesChangedEvent || obj is Editor.GameVersionChangedEvent)
        {
            RebuildList();
            ChooseShownGeometry();
            return;
        }

        if (obj is Editor.ChosenItemsChangedEvent itemsChanged)
        {
            var geo = itemsChanged.Current?.OfType<ImportedGeometry>().FirstOrDefault();
            if (geo is null)
                return;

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
    }

    private void RebuildList()
    {
        _suppressEditorSync = true;
        try
        {
            var previousGeometry = SelectedGeometry?.Geometry;

            Geometries.Clear();

            if (_editor.Level?.Settings is not { } settings)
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

        if (_editor.ChosenItems.Any(item => item is not ImportedGeometry geo || Geometries.Any(entry => entry.Geometry == geo)))
            return;

        IsChoosingShownGeometry = true;

        try
        {
            _editor.ChosenItems = new IWadObject[] { shown };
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
        if (SelectedGeometry?.Geometry is { } geo && !_editor.ChosenItems.Contains(geo))
            _editor.ChosenItems = new IWadObject[] { geo };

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
            ObjectInteractiveCommands.LocateImportedGeometry(_editor, geo);
    }
}
