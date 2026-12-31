#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.LevelResources;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.DockableViews.ResourcePreview;

/// <summary>Shows load failures and resource replacement actions beside native previews.</summary>
internal partial class ResourcePreviewViewModel : ObservableObject, IDisposable
{
    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ResourceReplacement> _replacement;
    private readonly ICurrent<LevelWadFiles> _wads;
    private readonly ICurrent<ImportedGeometryFiles> _models;
    private readonly bool _importedGeometry;
    private readonly ILocalizationService _localizationService;

    [ObservableProperty] private bool _isAvailable;
    [ObservableProperty] private string _message = string.Empty;

    private LevelSettings Settings => (_sessions.Current ?? throw new InvalidOperationException("The preview needs an open level.")).Level.Settings;

    /// <summary>Initializes a new instance of the <see cref="ResourcePreviewViewModel"/> class, which follows the resources of the open level until it is disposed.</summary>
    /// <param name="importedGeometry">Whether the preview shows models and not the objects of the wads.</param>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="sessions">Holds the open level.</param>
    /// <param name="replacement">Gives a resource that could not be loaded another file.</param>
    /// <param name="wads">Loads wads.</param>
    /// <param name="models">Loads models.</param>
    /// <param name="localizationService">Gives the texts.</param>
    public ResourcePreviewViewModel(
        bool importedGeometry,
        ViewMessages messages,
        ILevelSessionHost sessions,
        ICurrent<ResourceReplacement> replacement,
        ICurrent<LevelWadFiles> wads,
        ICurrent<ImportedGeometryFiles> models,
        ILocalizationService localizationService)
    {
        _importedGeometry = importedGeometry;
        _messages = messages;
        _sessions = sessions;
        _replacement = replacement;
        _wads = wads;
        _models = models;
        _localizationService = localizationService.WithKeysFor(this);

        messages.For(this)
            .On<LoadedWadsChangedMessage>(static (preview, _) => preview.Refresh())
            .On<LoadedImportedGeometriesChangedMessage>(static (preview, _) => preview.Refresh())
            .On<LevelOpenedMessage>(static (preview, _) => preview.Refresh());

        Refresh();
    }

    private void Refresh()
    {
        var settings = Settings;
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
        var settings = Settings;

        if (_importedGeometry)
        {
            var geometry = settings.ImportedGeometries.FirstOrDefault(resource => resource.LoadException is not null);

            if (geometry is not null)
                _replacement.Value.Ask(owner, settings, geometry);
            else
                _models.Value.Add(owner);
        }
        else
        {
            var wad = settings.Wads.FirstOrDefault(resource => resource.LoadException is not null);

            if (wad is not null)
                _replacement.Value.Ask(owner, settings, wad);
            else
                _wads.Value.Add(owner);
        }
    }

    /// <summary>Stops following the resources of the level.</summary>
    public void Dispose() => _messages.Stop(this);
}
