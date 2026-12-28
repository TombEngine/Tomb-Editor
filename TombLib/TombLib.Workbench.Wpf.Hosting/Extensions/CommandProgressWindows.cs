using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Dialogs;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Shows how far a command is in a small window beside the main window, which stays usable.
/// </summary>
/// <param name="getDialogs">Gets what shows the window. It is asked when there is a window to show, so a program without windows can have the commands too.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to show each report at once on the thread of the caller.</param>
public sealed class CommandProgressWindows(Func<DialogHost> getDialogs, IUiDispatcher? dispatcher = null) : ICommandProgressWindows
{
    /// <inheritdoc />
    public ICommandProgressWindow Begin(ExtensionCommandEntry entry, Action cancel)
        => new Run(entry.Command.Title, cancel, getDialogs, dispatcher);

    private sealed class Run(string title, Action cancel, Func<DialogHost> getDialogs, IUiDispatcher? dispatcher) : ICommandProgressWindow
    {
        private readonly object _lock = new();
        private CommandProgress? _waiting;
        private CommandProgressViewModel? _shown;
        private bool _hasEnded;

        /// <inheritdoc />
        public void Report(CommandProgress value)
        {
            lock (_lock)
            {
                bool isPosted = _waiting is not null;

                _waiting = value;

                // A command can report much faster than the window draws, so only the newest report counts.
                if (isPosted)
                    return;
            }

            Post(Show);
        }

        /// <inheritdoc />
        public void Dispose()
            => Post(() =>
            {
                _hasEnded = true;

                if (_shown is not null)
                    _ = getDialogs().CloseTool(_shown);
            });

        private void Show()
        {
            CommandProgress? progress;

            lock (_lock)
                (progress, _waiting) = (_waiting, null);

            if (_hasEnded || progress is null)
                return;

            if (_shown is null)
            {
                _shown = new CommandProgressViewModel(title);
                _shown.Show(progress);
                getDialogs().ShowTool(_shown, closed: OnClosed);
            }
            else
            {
                _shown.Show(progress);
            }
        }

        private void Post(Action action)
        {
            if (dispatcher is null)
                action();
            else
                dispatcher.Post(action);
        }

        private void OnClosed()
        {
            if (_hasEnded)
                return;

            // The user closed the window or pressed its button. The command can need a while to end, and it does not get the window back.
            _hasEnded = true;
            cancel();
        }
    }
}
