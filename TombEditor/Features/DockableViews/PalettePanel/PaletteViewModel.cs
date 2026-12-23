#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Windows.Input;
using TombEditor.Commands;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Features.DockableViews.PalettePanel;

public partial class PaletteViewModel : ObservableObject
{
    private readonly Editor _editor;

    [ObservableProperty] private bool _isTextureSamplingMode;
    [ObservableProperty] private bool _canResetPalette;
    [ObservableProperty] private bool _canEditPalette;
    [ObservableProperty] private bool _canEditColor;

    public ICommand ResetPaletteCommand { get; }
    public ICommand SampleFromTexturesCommand { get; }
    public ICommand EditObjectColorCommand { get; }

    private IReadOnlyList<ColorC>? _lastTexturePalette;

    public PaletteViewModel(Editor editor)
    {
        _editor = editor;
        _editor.EditorEventRaised += EditorEventRaised;

        ResetPaletteCommand = HostedCommands.GetCommand("ResetPalette", _editor);
        SampleFromTexturesCommand = HostedCommands.GetCommand("SamplePaletteFromTextures", _editor);
        EditObjectColorCommand = HostedCommands.GetCommand("EditObjectColor", _editor);

        UpdateControlState();
    }

    public void Cleanup()
        => _editor.EditorEventRaised -= EditorEventRaised;

    private void EditorEventRaised(IEditorEvent obj)
    {
        if (obj is Editor.SelectedObjectChangedEvent selectedObjChanged)
            CanEditColor = selectedObjChanged.Current.CanBeColored();

        if (obj is Editor.SelectedLevelTextureChangedSetEvent textureChanged)
        {
            var palette = textureChanged.Texture?.Image.Palette;
            _lastTexturePalette = palette is null ? null : [.. palette];
            UpdateControlState();
        }

        if (obj is Editor.ConfigurationChangedEvent)
            UpdateControlState();
    }

    public IReadOnlyList<ColorC>? GetLastTexturePalette() => _lastTexturePalette;

    private void UpdateControlState()
    {
        bool useTexture = _editor.Settings.Get(UiStateSettings.PaletteTextureSamplingMode);

        IsTextureSamplingMode = useTexture;
        CanResetPalette = !useTexture;
        CanEditPalette = !useTexture;
    }
}
