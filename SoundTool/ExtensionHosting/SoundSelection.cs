#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using SoundTool.Extensions;
using SoundTool.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Threading;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Tells the extensions which sounds are selected in the list of the main window, and selects others for them.
/// </summary>
public sealed class SoundSelection : ISoundSelection
{
    private readonly MainViewModel _viewModel;
    private readonly IProgramActivity _activity;
    private readonly IUiDispatcher? _dispatcher;

    private IReadOnlyList<int> _told = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundSelection"/> class and starts listening.
    /// </summary>
    /// <param name="viewModel">Holds the selection.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="activity">Tells whether SoundTool waits for the user in a window.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public SoundSelection(MainViewModel viewModel, ExtensionNotices notices, IProgramActivity activity, IUiDispatcher? dispatcher = null)
    {
        _viewModel = viewModel;
        _activity = activity;
        _dispatcher = dispatcher;

        // The list reports a selection in several parts, and also one that stays as it is. There is one kind of notice, so what it carries counts for nothing.
        var queue = new NoticeQueue<bool>(dispatcher, (_, _) => TellChange(notices));

        viewModel.ChosenSoundsChanged += () => queue.Add(true);
    }

    /// <inheritdoc />
    public event Func<SoundSelectionNotice, Task>? Changed;

    /// <inheritdoc />
    public IReadOnlyList<int> Get()
    {
        IReadOnlyList<int> ids = [];

        _dispatcher.RunOnUiThread(() => ids = [.. _viewModel.ChosenSounds.OrderByDescending(sound => sound == _viewModel.SelectedSound).Select(static sound => sound.Id)]);

        return ids;
    }

    /// <inheritdoc />
    public void Select(IReadOnlyList<int> sounds)
    {
        ArgumentNullException.ThrowIfNull(sounds);

        _dispatcher.RunOnUiThread(() =>
        {
            if (_activity.GetBusyReason() is { } reason)
                throw new InvalidOperationException(reason);

            foreach (int id in sounds)
            {
                if (_viewModel.Sounds.All(sound => sound.Id != id))
                    throw new ArgumentException($"The catalog has no sound {id}.", nameof(sounds));
            }

            _viewModel.Select([.. sounds.Distinct().SelectMany(id => _viewModel.Sounds.Where(sound => sound.Id == id))]);
        });
    }

    private void TellChange(ExtensionNotices notices)
    {
        IReadOnlyList<int> selected = Get();

        if (selected.SequenceEqual(_told))
            return;

        _told = selected;
        notices.Raise(Changed, new SoundSelectionNotice(selected));
    }
}
