#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Windows.Input;
using TombEditor.Events;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.DockableViews.PalettePanel;

internal partial class PaletteViewModel : ObservableObject
{
    private readonly ViewMessages _messages;
    private readonly ISettings _settings;

    [ObservableProperty] private bool _isTextureSamplingMode;
    [ObservableProperty] private bool _canResetPalette;
    [ObservableProperty] private bool _canEditPalette;
    [ObservableProperty] private bool _canEditColor;

    public ICommand ResetPaletteCommand { get; }
    public ICommand SampleFromTexturesCommand { get; }
    public ICommand EditObjectColorCommand { get; }

    private IReadOnlyList<ColorC>? _lastTexturePalette;

    /// <summary>Initializes a new instance of the <see cref="PaletteViewModel"/> class, which tells what the buttons of the palette can do until <see cref="Cleanup"/>.</summary>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="settings">The settings, with the source of the colors.</param>
    /// <param name="actions">The interactive commands.</param>
    public PaletteViewModel(ViewMessages messages, ISettings settings, IPanelActions actions)
    {
        _messages = messages;
        _settings = settings;

        messages.For(this)
            .On<ObjectSelectionChangedMessage>(static (panel, change) => panel.CanEditColor = change.Current.CanBeColored())
            .On<LevelTextureShownMessage>(static (panel, change) => panel.OnLevelTextureShown(change))
            .On<SettingsAppliedMessage>(static (panel, _) => panel.UpdateControlState());

        ResetPaletteCommand = actions.GetCommand("ResetPalette");
        SampleFromTexturesCommand = actions.GetCommand("SamplePaletteFromTextures");
        EditObjectColorCommand = actions.GetCommand("EditObjectColor");

        UpdateControlState();
    }

    public void Cleanup()
        => _messages.Stop(this);

    private void OnLevelTextureShown(LevelTextureShownMessage change)
    {
        var palette = change.Texture?.Image.Palette;
        _lastTexturePalette = palette is null ? null : [.. palette];
        UpdateControlState();
    }

    public IReadOnlyList<ColorC>? GetLastTexturePalette() => _lastTexturePalette;

    private void UpdateControlState()
    {
        bool useTexture = _settings.Get(UiStateSettings.PaletteTextureSamplingMode);

        IsTextureSamplingMode = useTexture;
        CanResetPalette = !useTexture;
        CanEditPalette = !useTexture;
    }
}
