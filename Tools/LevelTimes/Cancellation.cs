using System.Runtime.InteropServices;

namespace LevelTimes;

/// <summary>
/// Turns Ctrl+C, a closed window and a request to end into a cancelled token, so that the program can clean up before it ends. Windows gives a program whose window was closed about five seconds for that.
/// </summary>
internal sealed class Cancellation : IDisposable
{
    private readonly CancellationTokenSource _source = new();
    private readonly ManualResetEventSlim _isDone = new();
    private readonly PosixSignalRegistration[] _signals;

    /// <summary>Starts to listen.</summary>
    public Cancellation()
    {
        Console.CancelKeyPress += Cancel;

        // The first is a closed window, the second the end of the session or a request of another program.
        _signals = [PosixSignalRegistration.Create(PosixSignal.SIGHUP, CancelAndWait), PosixSignalRegistration.Create(PosixSignal.SIGTERM, CancelAndWait)];
    }

    /// <summary>Gets the token.</summary>
    public CancellationToken Token => _source.Token;

    /// <summary>Lets the system end the program, which has cleaned up.</summary>
    public void Dispose()
    {
        _isDone.Set();
        Console.CancelKeyPress -= Cancel;

        foreach (PosixSignalRegistration signal in _signals)
            signal.Dispose();
    }

    private void Cancel(object? sender, ConsoleCancelEventArgs e)
    {
        e.Cancel = true;
        _source.Cancel();
    }

    // Windows ends the program as soon as this returns, whatever it says.
    private void CancelAndWait(PosixSignalContext context)
    {
        context.Cancel = true;
        _source.Cancel();
        _isDone.Wait();
    }
}
