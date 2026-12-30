#nullable enable

using SoundTool.Undo;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SoundTool.ViewModels;

/// <summary>
/// What the parts of the program that follow the catalog hear of it, and the change of many sounds at once that they can make.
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

    /// <summary>Raised after another reference project was read, or the same one again, or after it was taken away.</summary>
    public event Action? ReferenceLevelChanged;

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

    /// <summary>
    /// Gets the selected sounds that the list shows, which a command for them takes: the ones of the list, or else the one whose values the window shows. There are none while the search hides that one,
    /// because the list then shows no selection at all.
    /// </summary>
    public IReadOnlyList<SoundInfoViewModel> ChosenSounds
    {
        get
        {
            if (SelectedSound is { } main && !ShownSounds.IsShown(main))
                return [];

            return [.. (SelectedSounds.Count > 0 ? SelectedSounds : SelectedSound is { } selected ? [selected] : []).Where(ShownSounds.IsShown)];
        }
    }

    /// <summary>Gets or sets what selects sounds in the list of the window and nothing else, or <see langword="null"/> without a window.</summary>
    public Action<IReadOnlyList<SoundInfoViewModel>>? SelectInList { get; set; }

    /// <summary>Selects sounds, as clicks in the list do. A search that hides one of them is cleared.</summary>
    /// <param name="sounds">Sounds of the catalog, the one whose values the window shows first.</param>
    public void Select(IReadOnlyList<SoundInfoViewModel> sounds)
    {
        if (!sounds.All(ShownSounds.IsShown))
            SearchText = string.Empty;

        SelectedSound = sounds.FirstOrDefault();
        SelectedSounds = sounds;
        SelectInList?.Invoke(sounds);
    }

    /// <summary>
    /// Changes many sounds at once, completely or not at all, as one step of the history. The selection stays on the sound that it is on, or goes on as after a delete.
    /// </summary>
    /// <param name="description">The text of the step.</param>
    /// <param name="kept">The new states of the sounds, in the order of <see cref="Sounds"/>, with <see langword="null"/> for a sound that goes.</param>
    /// <param name="added">The new sounds.</param>
    /// <param name="mergeKey">The step joins the one before it when both have the same key. <see langword="null"/> never joins.</param>
    /// <param name="author">The id of the extension that makes the change, or <see langword="null"/> for the user. Changes of two authors do not become one step.</param>
    /// <returns><see langword="false"/> when the catalog was already like that.</returns>
    internal bool ApplyChange(string description, IReadOnlyList<SoundState?> kept, IReadOnlyList<SoundState> added, object? mergeKey, string? author = null)
    {
        // The sounds of an old file can share an id, so the place in the list tells the selected one, and not the id.
        int? placeBefore = SelectedSound is { } current ? Sounds.IndexOf(current) : null;
        CatalogState before = CaptureCatalog();
        (CatalogState after, int? placeAfter) = CreateAfter(kept, added);

        if (after.Equals(before))
            return false;

        AbandonPropertyEdit();

        using var capture = _history.BeginCapture(CreateCaptureRequest(description, mergeKey, author));

        try
        {
            ApplyCatalog(after, placeAfter);
        }
        catch
        {
            ApplyCatalog(before, placeBefore);

            throw;
        }

        return capture.Commit();
    }

    /// <summary>Tells whether <see cref="ApplyChange"/> would change something.</summary>
    /// <param name="kept">The new states of the sounds, as for <see cref="ApplyChange"/>.</param>
    /// <param name="added">The new sounds.</param>
    /// <returns><see langword="false"/> when the catalog is already like that.</returns>
    internal bool IsChange(IReadOnlyList<SoundState?> kept, IReadOnlyList<SoundState> added)
        => !CreateAfter(kept, added).State.Equals(CaptureCatalog());

    private (CatalogState State, int? SelectedPlace) CreateAfter(IReadOnlyList<SoundState?> kept, IReadOnlyList<SoundState> added)
    {
        SoundInfoViewModel[] gone = [.. Sounds.Where((_, index) => kept[index] is null)];
        SoundInfoViewModel? selected = SelectedSound is null ? null : FindSelectionWithout(gone);
        int? place = selected is null ? null : kept.Take(Sounds.IndexOf(selected)).OfType<SoundState>().Count();

        return (new CatalogState([.. kept.OfType<SoundState>(), .. added], selected is null ? null : kept[Sounds.IndexOf(selected)]?.Id), place);
    }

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
