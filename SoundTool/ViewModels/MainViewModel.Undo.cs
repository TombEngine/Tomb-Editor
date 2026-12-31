#nullable enable

using Nickelony.Toolkit.Undo;
using NLog;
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
/// (the command host does it for every run), so all the captures of the run are one step with the name of the command. The step has the description of the group; the
/// generic description of <see cref="Edit{T}"/> shows only for a direct call outside a run, which only a test makes.
/// </para>
/// <para>
/// A command that fails after it changed something keeps what it changed as a step: the state did change, and the undo can take it back. The failure still reaches the caller.
/// </para>
/// <para>
/// A change that a view makes by a binding (a text box, a check box, a number box of the selected sound) reaches the view model as the change of a property of the
/// sound, with no command. <see cref="Hook"/> captures it from the <c>PropertyChanging</c> and <c>PropertyChanged</c> pair of the property, and the capture merges with the
/// one before it when both change the same property of the same sound in the same run of edits, so typing a name is one step. A run of edits ends (<see cref="EndEditRun"/>) when the
/// selection changes, when the keyboard focus moves, and after every <see cref="Edit{T}"/>, so the same property edited again later is a step of its own.
/// </para>
/// <para>
/// A change of a collection inside a sound (its samples) does not raise <c>PropertyChanging</c>, so it must go through <see cref="Edit{T}"/>. A binding that holds its value until
/// it is committed (a box that commits when it loses the focus) records its step when the commit arrives, which can be after an undo that ran meanwhile; the step then
/// belongs to the state that the undo made. Every change of the catalog is made on the UI thread, and a dialog is shown before or after an <see cref="Edit{T}"/> and never inside it.
/// </para>
/// <para>
/// The history also holds the saved point, so <see cref="IsDirty"/>, the title and Save follow an undo back to the file.
/// </para>
/// </remarks>
public partial class MainViewModel
{
    private static readonly Logger s_undoLogger = LogManager.GetCurrentClassLogger();

    /// <summary>Gets what stands for the open catalog, whose sounds change in place when another one is opened.</summary>
    internal object OpenCatalog { get; private set; } = new();

    /// <summary>Gets the history of the open catalog.</summary>
    internal UndoHistory History => _history;

    private int _trackingSuspended;
    private int _editRun;
    private UndoCaptureHandle<CatalogState>? _propertyEdit;
    private string? _propertyEditName;

    /// <summary>Ends the run of the edits that merge into one step: the next edit of a property is a step of its own.</summary>
    /// <remarks>The window calls it when the keyboard focus moves; the view model calls it when the selection changes and after every command change.</remarks>
    public void EndEditRun()
        => _editRun++;

    /// <summary>Makes a change of the catalog that the undo history records as one step; a change inside another one joins it.</summary>
    /// <typeparam name="T">The type that the change answers.</typeparam>
    /// <param name="change">The change. It makes no dialog: the user is asked before the change.</param>
    /// <remarks>It is internal so the tests can run a change that fails in the middle; the operations of the view model are the callers.</remarks>
    /// <returns>What the change answered.</returns>
    internal T Edit<T>(Func<T> change)
    {
        if (_trackingSuspended > 0)
            return change();

        AbandonPropertyEdit();

        using var capture = _history.BeginCapture(CreateCaptureRequest(Describe("EditCatalog"), mergeKey: null));

        _trackingSuspended++;

        T result;

        try
        {
            result = change();
        }
        catch
        {
            _trackingSuspended--;

            // What was changed before the failure is changed: the step records it, and the failure is the one that the change threw.
            CommitAfterFailure(capture);
            EndEditRun();

            throw;
        }

        _trackingSuspended--;
        capture.Commit();
        EndEditRun();

        return result;
    }

    internal void Edit(Action change)
    {
        _ = Edit(() =>
        {
            change();

            return 0;
        });
    }

    // A commit that fails must not hide the failure of the change: it is logged and the original goes on.
    private static void CommitAfterFailure(UndoCaptureHandle<CatalogState> capture)
    {
        try
        {
            _ = capture.Commit();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_undoLogger.Error(exception, "The step of a change that failed could not be recorded.");
        }
    }

    private UndoCaptureRequest<CatalogState> CreateCaptureRequest(string description, object? mergeKey, string? author = null)
        => new()
        {
            Description = description,
            CaptureState = CaptureCatalog,
            ApplyState = ApplyCatalog,
            MergeKey = mergeKey,
            Author = author
        };

    private CatalogState CaptureCatalog()
        => new([.. Sounds.Select(static sound => sound.ToState())], SelectedSound?.Id);

    // Puts a snapshot back into the live sounds: the sounds that the snapshot lacks go, the others take their state in place (so a view that binds to one follows), the ones that
    // are missing come back in their place, and the selection is the one of the snapshot.
    private void ApplyCatalog(CatalogState state)
        => ApplyCatalog(state, state.SelectedId is { } id ? state.Sounds.TakeWhile(sound => sound.Id != id).Count() : null);

    // A caller that knows the place of the selected sound gives it, because the sounds of an old file can share an id.
    private void ApplyCatalog(CatalogState state, int? selectedPlace)
    {
        _trackingSuspended++;

        // An undo or a redo ends the run of edits: typing after it is a step of its own.
        EndEditRun();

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

                // The sounds of an old file can share an id, so the ones that have their place already are left out.
                var sound = Sounds.Skip(index).FirstOrDefault(existing => existing.Id == target.Id);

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

            while (Sounds.Count > state.Sounds.Count)
            {
                Unhook(Sounds[^1]);
                Sounds.RemoveAt(Sounds.Count - 1);
            }

            SelectedSound = selectedPlace is { } place ? Sounds.ElementAtOrDefault(place) : null;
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

        string description = _text.Format("~SoundTool.Undo.EditProperty", Describe("Property" + name));

        _propertyEdit = _history.BeginCapture(CreateCaptureRequest(description, (sound.Id, name, _editRun)));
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
        OpenCatalog = new object();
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
