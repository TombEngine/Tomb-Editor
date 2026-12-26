#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Media;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Imaging;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.Sprite;

internal partial class SpriteWindowViewModel : DialogViewModel
{
    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ISettings _settings;
    private readonly SpriteInstance _instance;
    private List<WadSprite> _previewSprites = [];

    [ObservableProperty] private ImageSource? _previewImage;
    [ObservableProperty] private Brush _previewBackground;
    [ObservableProperty] private int _selectedSpriteIndex = -1;

    /// <summary>Gets the names of available sprite frames.</summary>
    public ObservableCollection<string> Sprites { get; } = [];

    public SpriteWindowViewModel(
        SpriteInstance instance,
        ViewMessages messages,
        ILevelSessionHost sessions,
        ISettings settings,
        ILocalizationService? localizationService = null)
    {
        _instance = instance;
        _messages = messages;
        _sessions = sessions;
        _settings = settings;
        _previewBackground = ViewColorScheme.Get(_settings, ThemeSettings.Background3D).ToWPFBrush();
        _ = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        messages.For(this)
            .On<LoadedWadsChangedMessage>(static (window, _) => window.Populate())
            .On<LevelOpenedMessage>(static (window, _) => window.Populate())
            .On<SettingsAppliedMessage>(static (window, _) => window.PreviewBackground = ViewColorScheme.Get(window._settings, ThemeSettings.Background3D).ToWPFBrush());

        Populate();
    }

    partial void OnSelectedSpriteIndexChanged(int value) => UpdatePreview();

    private void Populate()
    {
        TombLib.LevelData.LevelSettings settings = _sessions.Current!.Level.Settings;

        Sprites.Clear();
        _previewSprites = settings.WadGetAllSprites();
        var sequences = settings.WadGetAllSpriteSequences();
        var version = settings.GameVersion;

        foreach (var sequence in sequences.Values)
        {
            string name = TrCatalog.GetSpriteSequenceName(version, sequence.Id.TypeId);

            for (int frame = 0; frame < sequence.Sprites.Count; frame++)
                Sprites.Add($"{name}, Frame {frame}");
        }

        SelectedSpriteIndex = _instance.SpriteID >= 0 && _instance.SpriteID < Sprites.Count ? _instance.SpriteID : -1;
        UpdatePreview();
    }

    private void UpdatePreview() => PreviewImage = SelectedSpriteIndex >= 0 && SelectedSpriteIndex < _previewSprites.Count
        ? ImageSourceFactory.FromImage(_previewSprites[SelectedSpriteIndex].Texture.Image)
        : null;

    /// <summary>Stops listening when the dialog closes.</summary>
    public void Detach() => _messages.Stop(this);

    [RelayCommand]
    private void Confirm()
    {
        if (SelectedSpriteIndex >= 0)
            _instance.SetSequenceAndFrame(SelectedSpriteIndex);

        RequestClose(true);
    }

    [RelayCommand]
    private void Cancel() => RequestClose(false);
}
