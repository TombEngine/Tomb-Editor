#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.FootStepSounds;

public partial class FootStepSoundsWindowViewModel : DialogViewModel
{
    private readonly Editor _editor;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAssign))]
    private LevelTexture? _selectedTexture;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAssign))]
    private int _selectedSoundIndex;

    public ObservableCollection<LevelTexture> Textures { get; } = new();
    public IReadOnlyList<string> SoundTypes { get; }

    public bool CanAssign => SelectedSoundIndex >= 0 && SelectedTexture is not null;

    public event EventHandler<LevelTexture?>? RequestResetVisibleTexture;
    public event EventHandler? RequestInvalidate;

    /// <summary>Set by the view: the current selection of the dialog's own texture map
    /// (not the editor-wide selection).</summary>
    public Func<TextureArea>? MapSelectionProvider { get; set; }

    public FootStepSoundsWindowViewModel(
        LevelTexture? texture,
        Editor? editor = null,
        ILocalizationService? localizationService = null)
    {
        _editor = editor ?? Editor.Instance;
        _ = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        SoundTypes = TextureFootStep.GetNames(_editor.Level.Settings).ToList();

        foreach (var tex in _editor.Level.Settings.Textures)
            Textures.Add(tex);

        _selectedTexture = texture ?? Textures.FirstOrDefault();
        _selectedSoundIndex = 0;
    }

    partial void OnSelectedTextureChanged(LevelTexture? value)
    {
        RequestResetVisibleTexture?.Invoke(this, value);
    }

    [RelayCommand]
    private void AssignSound()
    {
        if (SelectedTexture is not { } texture || SelectedSoundIndex < 0)
            return;

        TextureArea selected = MapSelectionProvider?.Invoke() ?? TextureArea.None;
        if (selected.TextureIsInvisible)
            return;

        var sound = (TextureFootStep.Type)SelectedSoundIndex;

        var tiles = TextureTileRange.Of(selected, LevelTexture.FootStepSoundGranularity);

        for (int y = tiles.YMin; y < tiles.YMax; y++)
            for (int x = tiles.XMin; x < tiles.XMax; x++)
                texture.SetFootStepSound(x, y, sound);

        RequestInvalidate?.Invoke(this, EventArgs.Empty);
        _editor.TextureSoundsChange();
    }

    [RelayCommand]
    private void Confirm()
    {
        RequestClose(true);
    }
}
