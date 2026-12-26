using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.SingleInstance;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace TombLib.Updates;

/// <summary>
/// The name under which one running tool answers the request to close that an update sends (<see cref="SingleInstanceCloser"/>), so the update never
/// ends a tool that holds unsaved work. The first instance of a tool takes <see cref="SuiteApp.CloseName"/>, a second one the next free name.
/// </summary>
/// <remarks>
/// The slot is apart from the single instance of each tool (Tomb Editor and SoundTool keep their mutex, TombIDE its own gate): it only answers the
/// request to close, and it hands no command line over.
/// </remarks>
public sealed class SuiteCloseSlot : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly SingleInstanceGate _gate;

    private SuiteCloseSlot(string name, SingleInstanceGate gate)
    {
        Name = name;
        _gate = gate;
    }

    /// <summary>Gets the slot this process holds, or <see langword="null"/> when it holds none; an update leaves it out of its request to close.</summary>
    public static SuiteCloseSlot? Current { get; private set; }

    /// <summary>Gets the name this instance answers under.</summary>
    public string Name { get; }

    /// <summary>
    /// Takes the first free name of a tool and answers the request to close with a handler. The tool keeps the slot until its process ends, so
    /// an update waits for the whole shutdown of the tool before it replaces the files.
    /// </summary>
    /// <param name="app">The tool.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, where the handler runs, or <see langword="null"/> for a thread-pool thread.</param>
    /// <param name="handleCloseRequestAsync">Saves or asks the user, and answers.</param>
    /// <returns>The slot, or <see langword="null"/> when every name is taken or the lock cannot be taken.</returns>
    public static SuiteCloseSlot? Acquire(SuiteApp app, Dispatcher? dispatcher, Func<string, CancellationToken, Task<SingleInstanceCloseDecision>> handleCloseRequestAsync)
    {
        var options = new SingleInstanceGateOptions
        {
            Dispatcher = dispatcher is null ? null : UiDispatcher.From(dispatcher),
            HandleCloseRequestAsync = handleCloseRequestAsync,
            ReportFault = static exception => s_logger.Warn(exception, "A request to close was not answered.")
        };

        foreach (string name in app.GetCloseNames())
        {
            SingleInstanceAcquireResult result = SingleInstanceGate.Acquire(name, options);

            switch (result.Outcome)
            {
                case SingleInstanceAcquireOutcome.Owner when result.Gate is not null:
                    Current = new SuiteCloseSlot(name, result.Gate);

                    return Current;

                case SingleInstanceAcquireOutcome.AlreadyOwned:
                    continue;

                default:
                    s_logger.Warn(result.Exception, "{0} cannot answer a request to close: the name {1} is not available.", app.DisplayName, name);

                    return null;
            }
        }

        s_logger.Warn("{0} cannot answer a request to close: {1} instances already answer.", app.DisplayName, SuiteApp.MaxInstances);

        return null;
    }

    /// <summary>
    /// Takes the first free name of a tool for its main window: the request asks the window whether it may close (which saves or asks the user), and
    /// closes it once the answer has reached the requester. A requester that gave up waiting gets no close: the tool stays open and asks again on
    /// its next close.
    /// </summary>
    /// <param name="app">The tool.</param>
    /// <param name="window">The main window.</param>
    /// <param name="confirmClose">Asks the user to save unsaved work; <see langword="false"/> keeps the tool open.</param>
    /// <param name="closeConfirmed">Closes the window without asking again; it runs only when the answer reached the requester.</param>
    /// <returns>The slot, or <see langword="null"/> when no name is free.</returns>
    public static SuiteCloseSlot? AcquireForWindow(SuiteApp app, Window window, Func<bool> confirmClose, Action closeConfirmed)
    {
        return Acquire(app, window.Dispatcher, (_, _) =>
        {
            BringToFront(window);

            SingleInstanceCloseDecision decision = confirmClose()
                ? SingleInstanceCloseDecision.Agree(exit: () => window.Dispatcher.BeginInvoke(closeConfirmed))
                : SingleInstanceCloseDecision.Refuse(app.DisplayName + " has unsaved work.");

            return Task.FromResult(decision);
        });
    }

    /// <summary>
    /// Takes the first free name of a tool that runs without a window, such as a batch build: it refuses every request to close, so an update waits
    /// until the work ends.
    /// </summary>
    /// <param name="app">The tool.</param>
    /// <param name="reason">What the requester tells its user, such as "Tomb Editor is building levels."</param>
    /// <returns>The slot, or <see langword="null"/> when no name is free.</returns>
    public static SuiteCloseSlot? AcquireBusy(SuiteApp app, string reason)
        => Acquire(app, null, (_, _) => Task.FromResult(SingleInstanceCloseDecision.Refuse(reason)));

    /// <summary>
    /// Stops answering and frees the name. A tool does not call it: the process exit frees the name after the tool has released its files.
    /// </summary>
    public void Dispose()
    {
        if (Current == this)
            Current = null;

        _gate.Dispose();
    }

    private static void BringToFront(Window window)
    {
        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;

        _ = window.Activate();
    }
}
