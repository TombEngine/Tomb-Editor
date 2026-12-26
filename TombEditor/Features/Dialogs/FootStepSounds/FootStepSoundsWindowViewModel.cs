#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TombEditor.Controls;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombEditor.Texturing;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.FootStepSounds;

/// <summary>
/// The Texture sounds window: assigns footstep sounds to the squares of the textures of the level, which the level shows at once. The changes of one opening of the
/// window are one undo step, pushed when the window closes, whatever the way, and only when they changed anything.
/// </summary>
internal partial class FootStepSoundsWindowViewModel : DialogViewModel
{
    private readonly LevelSession _session;
    private readonly ILevelDocument _document;
    private readonly TextureTileMapsUndoStep _undoStep;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAssign))]
    private LevelTexture? _selectedTexture;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAssign))]
    private int _selectedSoundIndex;

    /// <summary>Gets what the texture map of the window reads.</summary>
    public TextureMapSource MapSource { get; }

    public ObservableCollection<LevelTexture> Textures { get; } = new();
    public IReadOnlyList<string> SoundTypes { get; }

    public bool CanAssign => SelectedSoundIndex >= 0 && SelectedTexture is not null;

    public event EventHandler<LevelTexture?>? RequestResetVisibleTexture;
    public event EventHandler? RequestInvalidate;

    /// <summary>Set by the view: the current selection of the dialog's own texture map
    /// (not the editor-wide selection).</summary>
    public Func<TextureArea>? MapSelectionProvider { get; set; }

    public FootStepSoundsWindowViewModel(
        LevelSession session,
        ILevelDocument document,
        EditorUndoManager undo,
        TextureMapSource mapSource,
        ILocalizationService? localizationService = null,
        LevelTexture? texture = null)
    {
        _session = session;
        _document = document;
        _undoStep = new TextureTileMapsUndoStep(undo);
        MapSource = mapSource;
        _ = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        SoundTypes = TextureFootStep.GetNames(_session.Level.Settings).ToList();

        foreach (var tex in _session.Level.Settings.Textures)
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

        _undoStep.BeforeChange(texture);
        TextureTileMaps.SetFootStepSounds(texture, TextureTileRange.Of(selected, LevelTexture.FootStepSoundGranularity), sound);

        RequestInvalidate?.Invoke(this, EventArgs.Empty);
        _document.AnnounceTextureSoundsChange();
    }

    [RelayCommand]
    private void Confirm()
    {
        RequestClose(true);
    }

    /// <inheritdoc/>
    public override void OnClosed()
        => _undoStep.Push(Title);
}
