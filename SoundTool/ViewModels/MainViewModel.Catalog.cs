#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace SoundTool.ViewModels;

/// <summary>
/// What the parts of the program that follow the catalog hear of it.
/// </summary>
public partial class MainViewModel
{
    private bool _isReplacing;
    private IReadOnlyList<SoundInfoViewModel> _selectedSounds = [];

    /// <summary>Raised after another catalog was opened, also a new one.</summary>
    public event Action? CatalogOpened;

    /// <summary>Raised after a sound was added, removed or changed, several times for a change of many sounds. Opening a catalog raises only <see cref="CatalogOpened"/>.</summary>
    public event Action? CatalogChanged;

    /// <summary>Raised after the catalog was saved.</summary>
    public event Action? CatalogSaved;

    /// <summary>Raised after <see cref="ChosenSounds"/> may have other sounds.</summary>
    public event Action? ChosenSoundsChanged;

    /// <summary>Gets or sets the sounds that are selected in the list. The search can hide some of them.</summary>
    public IReadOnlyList<SoundInfoViewModel> SelectedSounds
    {
        get => _selectedSounds;
        set
        {
            _selectedSounds = value;
            ChosenSoundsChanged?.Invoke();
        }
    }

    /// <summary>Gets the selected sounds that the list shows, which a command for them takes: the ones of the list, or else the one whose values the window shows.</summary>
    public IReadOnlyList<SoundInfoViewModel> ChosenSounds
        => [.. (SelectedSounds.Count > 0 ? SelectedSounds : SelectedSound is { } selected ? [selected] : []).Where(ShownSounds.IsShown)];

    // A catalog that is opened takes the place of the sounds one by one, which is no change of a catalog.
    private void Replace(Action replace)
    {
        _isReplacing = true;

        try
        {
            replace();
        }
        finally
        {
            _isReplacing = false;
            CatalogOpened?.Invoke();
        }
    }

    private void RaiseCatalogChanged()
    {
        if (!_isReplacing)
            CatalogChanged?.Invoke();
    }
}
