#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TestSupport;

/// <summary>
/// A command of an extension that goes on until the test ends it, and works between the things that the test does.
/// </summary>
/// <param name="title">The title of the command.</param>
/// <param name="pump">Runs what waits for the UI thread.</param>
internal sealed class LongCommand(string title, Action pump)
{
    private TaskCompletionSource<Action?> _next = new();
    private int _done;

    /// <summary>Gets the command, whose name is <c>Long</c>.</summary>
    public ExtensionCommand Command => new("Long", title, _ => RunAsync());

    /// <summary>Has the command do something, and waits for it.</summary>
    public void Do(Action work)
    {
        int done = _done;

        Give(work);
        WaitUntil(() => _done > done);
    }

    /// <summary>Has the command end, and waits for the end of its run.</summary>
    public void End(Task run)
    {
        Give(null);
        WaitUntil(() => run.IsCompleted);
    }

    private async Task RunAsync()
    {
        while (await _next.Task is { } work)
        {
            work();
            _done++;
        }
    }

    private void Give(Action? work)
    {
        TaskCompletionSource<Action?> next = _next;

        _next = new();
        next.SetResult(work);
    }

    private void WaitUntil(Func<bool> isReached)
    {
        for (int i = 0; i < 200 && !isReached(); i++)
        {
            pump();
            Thread.Sleep(5);
        }

        Assert.IsTrue(isReached(), "The command did not go on.");
    }
}
