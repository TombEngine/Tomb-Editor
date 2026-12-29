using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Collects what happened while the program works, and tells it in a turn of its own on the UI thread, each thing once. The messages of a program come in the middle of its work, where an
/// extension would see half of it.
/// </summary>
/// <typeparam name="T">The kind of the things.</typeparam>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to tell each thing at once.</param>
/// <param name="raise">Tells the extensions of one thing.</param>
public sealed class NoticeQueue<T>(IUiDispatcher? dispatcher, Action<T> raise)
{
    private readonly SortedSet<T> _waiting = [];

    /// <summary>
    /// Adds a thing that happened, on the UI thread.
    /// </summary>
    /// <param name="happened">The thing.</param>
    public void Add(T happened)
    {
        bool isPosted = _waiting.Count > 0;

        _waiting.Add(happened);

        if (isPosted)
            return;

        if (dispatcher is null)
            RaiseAll();
        else
            dispatcher.Post(RaiseAll);
    }

    private void RaiseAll()
    {
        T[] happened = [.. _waiting];

        // What the handlers do is told in a turn after this one.
        _waiting.Clear();

        Array.ForEach(happened, raise);
    }
}
