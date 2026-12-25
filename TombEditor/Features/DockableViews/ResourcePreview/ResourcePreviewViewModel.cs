#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Linq;
using TombEditor.LevelResources;
using TombLib.LevelData;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.DockableViews.ResourcePreview;

/// <summary>Shows load failures and resource replacement actions beside native previews.</summary>
public partial class ResourcePreviewViewModel : ObservableObject, IDisposable
{
    private readonly Editor _editor;
    private readonly bool _importedGeometry;
    private readonly ILocalizationService _localizationService;

    [ObservableProperty] private bool _isAvailable;
    [ObservableProperty] private string _message = string.Empty;

    public ResourcePreviewViewModel(Editor editor, bool importedGeometry, ILocalizationService? localizationService = null)
    {
        _editor = editor;
        _importedGeometry = importedGeometry;
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);
        _editor.EditorEventRaised += OnEditorEvent;
        Refresh();
    }

    private void OnEditorEvent(IEditorEvent editorEvent)
    {
        if (editorEvent is Editor.LoadedWadsChangedEvent or Editor.LoadedImportedGeometriesChangedEvent or Editor.LevelChangedEvent or Editor.InitEvent)
            Refresh();
    }

    private void Refresh()
    {
        var settings = _editor.Level.Settings;
        IReloadableResource? failed;

        if (_importedGeometry)
        {
            IsAvailable = settings.ImportedGeometries.Any(geometry => geometry.LoadException is null);
            failed = settings.ImportedGeometries.FirstOrDefault(geometry => geometry.LoadException is not null);
        }
        else
        {
            IsAvailable = settings.Wads.Any(wad => wad.LoadException is null);
            failed = settings.Wads.FirstOrDefault(wad => wad.LoadException is not null);
        }

        Message = IsAvailable
            ? string.Empty
            : ResourceLoadHint.For(_localizationService, _importedGeometry ? ReloadableResourceType.ImportedGeometry : ReloadableResourceType.Wad, failed, settings);
    }

    [RelayCommand]
    private void Reload()
    {
        var owner = WPFUtils.GetWindowOwner();
        var settings = _editor.Level.Settings;

        if (_importedGeometry)
        {
            var geometry = settings.ImportedGeometries.FirstOrDefault(resource => resource.LoadException is not null);

            if (geometry is not null)
                _editor.Service<ResourceReplacement>().Ask(owner, settings, geometry);
            else
                _editor.Service<ImportedGeometryFiles>().Add(owner);
        }
        else
        {
            var wad = settings.Wads.FirstOrDefault(resource => resource.LoadException is not null);

            if (wad is not null)
                _editor.Service<ResourceReplacement>().Ask(owner, settings, wad);
            else
                _editor.Service<LevelWadFiles>().Add(owner);
        }
    }

    /// <summary>Releases the editor subscription.</summary>
    public void Dispose() => _editor.EditorEventRaised -= OnEditorEvent;
}
