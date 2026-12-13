#nullable enable

using Nickelony.Toolkit.Undo;
using SoundTool.Undo;
using System;
using System.ComponentModel;
using System.Linq;

namespace SoundTool.ViewModels;

/// <summary>
/// The undo of the catalog: every change of the sounds, from a command and from a binding of a view alike, is one step of the history, which swaps whole
/// snapshots of the catalog (<see cref="CatalogState"/>).
/// </summary>
/// <remarks>
/// <para>
/// A change that a command makes goes through <see cref="Edit{T}"/>, which captures the catalog before and after. The run of the command has opened an undo group
/// (the command host does it for every run), so all the captures of the run are one step with the name of the command.
/// </para>
/// <para>
/// A change that a view makes by a binding (a text box, a check box, a number box of the selected sound) reaches the view model as the change of a property of the
/// sound, with no command. <see cref="Hook"/> captures it from the <c>PropertyChanging</c> and <c>PropertyChanged</c> pair of the property, and the capture merges with the
/// one before it when both change the same property of the same sound, so typing a name is one step.
/// </para>
/// <para>
/// The history also holds the saved point, so <see cref="IsDirty"/>, the title and Save follow an undo back to the file.
/// </para>
/// </remarks>
public partial class MainViewModel
{
    private int _trackingSuspended;
    private UndoCaptureHandle<CatalogState>? _propertyEdit;
    private string? _propertyEditName;

    /// <summary>Makes a change of the catalog that the undo history records as one step; a change inside another one joins it.</summary>
    /// <typeparam name="T">The type that the change answers.</typeparam>
    /// <param name="descriptionKey">The key of the name of the step in the Undo section of the texts; a command run gives the step the name of the command.</param>
    /// <param name="change">The change.</param>
    /// <returns>What the change answered.</returns>
    private T Edit<T>(string descriptionKey, Func<T> change)
    {
        if (_trackingSuspended > 0)
            return change();

        AbandonPropertyEdit();

        using var capture = _history.BeginCapture(CreateCaptureRequest(Describe(descriptionKey), mergeKey: null));

        _trackingSuspended++;

        try
        {
            return change();
        }
        finally
        {
            _trackingSuspended--;

            // What was changed is changed, whether or not the change ended: the step records it.
            capture.Commit();
        }
    }

    private void Edit(string descriptionKey, Action change)
        => Edit(descriptionKey, () =>
        {
            change();

            return 0;
        });

    private UndoCaptureRequest<CatalogState> CreateCaptureRequest(string description, object? mergeKey)
        => new()
        {
            Description = description,
            CaptureState = CaptureCatalog,
            ApplyState = ApplyCatalog,
            MergeKey = mergeKey
        };

    private CatalogState CaptureCatalog()
        => new([.. Sounds.Select(static sound => sound.ToState())], SelectedSound?.Id);

    // Puts a snapshot back into the live sounds: the sounds that the snapshot lacks go, the others take their state in place (so a view that binds to one follows), the ones that
    // are missing come back in their place, and the selection is the one of the snapshot.
    private void ApplyCatalog(CatalogState state)
    {
        _trackingSuspended++;

        try
        {
            AbandonPropertyEdit();

            var wanted = state.Sounds.Select(static sound => sound.Id).ToHashSet();

            foreach (var gone in Sounds.Where(sound => !wanted.Contains(sound.Id)).ToArray())
            {
                Unhook(gone);
                Sounds.Remove(gone);
            }

            for (int index = 0; index < state.Sounds.Count; index++)
            {
                var target = state.Sounds[index];
                var sound = Sounds.FirstOrDefault(existing => existing.Id == target.Id);

                if (sound is null)
                {
                    sound = new SoundInfoViewModel(target.ToSoundInfo());
                    Hook(sound);
                    Sounds.Insert(index, sound);

                    continue;
                }

                sound.Apply(target);

                int current = Sounds.IndexOf(sound);

                if (current != index)
                    Sounds.Move(current, index);
            }

            SelectedSound = state.SelectedId is { } id ? Sounds.FirstOrDefault(sound => sound.Id == id) : null;
        }
        finally
        {
            _trackingSuspended--;
        }

        OnPropertyChanged(nameof(Status));
    }

    private void Hook(SoundInfoViewModel sound)
    {
        sound.Changed += SoundChanged;
        sound.PropertyChanging += SoundPropertyChanging;
        sound.PropertyChanged += SoundPropertyChanged;
    }

    private void Unhook(SoundInfoViewModel sound)
    {
        sound.Changed -= SoundChanged;
        sound.PropertyChanging -= SoundPropertyChanging;
        sound.PropertyChanged -= SoundPropertyChanged;
    }

    private void SoundPropertyChanging(object? sender, PropertyChangingEventArgs e)
    {
        if (_trackingSuspended > 0 || sender is not SoundInfoViewModel sound || e.PropertyName is not { } name)
            return;

        AbandonPropertyEdit();

        string description = string.Format(Describe("EditProperty"), Describe("Property" + name));

        _propertyEdit = _history.BeginCapture(CreateCaptureRequest(description, (sound.Id, name)));
        _propertyEditName = name;
    }

    private void SoundPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_propertyEdit is not { } edit || e.PropertyName != _propertyEditName)
            return;

        _propertyEdit = null;
        _propertyEditName = null;

        using (edit)
            edit.Commit();
    }

    // A property that announced its change and never finished it leaves nothing to record.
    private void AbandonPropertyEdit()
    {
        _propertyEdit?.Dispose();
        _propertyEdit = null;
        _propertyEditName = null;
    }

    // A new, opened or imported catalog starts a history of its own, at its saved point; an imported file has no XML file yet, so it starts unsaved.
    private void ResetHistory(bool isSaved)
    {
        AbandonPropertyEdit();
        _history.Clear();

        if (isSaved)
            _history.MarkSaved();
        else
            _history.MarkUnsaved();
    }

    private string Describe(string key)
        => _text["~SoundTool.Undo." + key];
}
