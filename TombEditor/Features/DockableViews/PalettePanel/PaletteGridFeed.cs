#nullable enable

using System.Collections.Generic;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.DockableViews.PalettePanel;

/// <summary>
/// Gives the grid of the palette panel its colors: the ones of the open level, or the ones of the shown texture when the user samples them from there.
/// </summary>
internal sealed class PaletteGridFeed
{
    private readonly PaletteGrid _grid;
    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<ISelectionService> _selection;
    private readonly ICurrent<IPickService> _picks;
    private readonly ICurrent<LevelSettingsChoices> _choices;
    private readonly ISettings _settings;

    // The picture whose palette the user can sample. The palette takes long to calculate, so it is read only for a user who samples it.
    private ImageC? _lastTexture;

    /// <summary>Initializes a new instance of the <see cref="PaletteGridFeed"/> class, which gives the grid its colors until <see cref="Cleanup"/>.</summary>
    /// <param name="grid">The grid.</param>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="sessions">Holds the open level.</param>
    /// <param name="selection">The selection of the user.</param>
    /// <param name="picks">Takes the color that the user uses.</param>
    /// <param name="choices">Stores the palette in the level.</param>
    /// <param name="settings">The settings, with the source of the colors.</param>
    public PaletteGridFeed(
        PaletteGrid grid,
        ViewMessages messages,
        ILevelSessionHost sessions,
        ICurrent<ISelectionService> selection,
        ICurrent<IPickService> picks,
        ICurrent<LevelSettingsChoices> choices,
        ISettings settings)
    {
        _grid = grid;
        _messages = messages;
        _sessions = sessions;
        _selection = selection;
        _picks = picks;
        _choices = choices;
        _settings = settings;

        messages.For(this)
            .On<LevelOpenedMessage>(static (feed, _) => feed.ShowPaletteOfNewLevel())
            .On<ObjectSelectionChangedMessage>(static (feed, _) => feed._grid.PickColor())
            .On<ObjectChangedMessage>(static (feed, change) =>
            {
                if (change.ChangeType == ObjectChangeType.Change &&
                    change.Object == feed._selection.Value.Object &&
                    change.Object is IColorable)
                    feed._grid.PickColor();
            })
            .On<LevelTextureShownMessage>(static (feed, change) =>
            {
                feed._lastTexture = change.Texture?.Image;
                feed.UpdatePalette();
            })
            .On<SettingsAppliedMessage>(static (feed, _) => feed.UpdatePalette())
            .On<PaletteRestoredMessage>(static (feed, _) => feed.UpdatePalette());
    }

    /// <summary>Stops giving the grid its colors.</summary>
    public void Cleanup()
        => _messages.Stop(this);

    /// <summary>Shows the default colors and leaves the level as it is.</summary>
    public void ShowDefaultPalette()
    {
        _grid.LoadPalette(LevelSettings.LoadPalette());
        UpdateEditable();
    }

    /// <summary>Gives the grid and the level the default colors, unless the grid takes its colors from the texture.</summary>
    public void ResetPalette()
    {
        if (_settings.Get(UiStateSettings.PaletteTextureSamplingMode))
            return;

        _grid.LoadPalette(LevelSettings.LoadPalette());
        _choices.Value.SetPalette(_grid.Palette);
    }

    private void ShowPaletteOfNewLevel()
    {
        _lastTexture = null;
        _grid.LoadPalette(_sessions.Current!.Level.Settings.Palette);

        // The new level session starts with the default palette color, so it takes the color of the cell that the grid keeps selected, which a new light then uses.
        _picks.Value.UsePaletteColor(_grid.SelectedColorC);
    }

    private void UpdateEditable()
        => _grid.Editable = !_settings.Get(UiStateSettings.PaletteTextureSamplingMode);

    private void UpdatePalette()
    {
        UpdateEditable();

        bool useTexture = _settings.Get(UiStateSettings.PaletteTextureSamplingMode);

        if (useTexture && _lastTexture?.Palette is { Count: > 0 } palette)
            _grid.LoadPalette(palette);
        else
            _grid.LoadPalette(_sessions.Current!.Level.Settings.Palette);

        _picks.Value.UsePaletteColor(_grid.SelectedColorC);
    }
}
