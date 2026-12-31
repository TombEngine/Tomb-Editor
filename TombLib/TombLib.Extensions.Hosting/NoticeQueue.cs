using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Collects what happened while the program works, and tells it in a turn of its own on the UI thread, each thing once. The messages of a program come in the middle of its work, where an
/// extension would see half of it.
/// </summary>
/// <typeparam name="T">The kind of the things.</typeparam>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to tell each thing at once.</param>
/// <param name="raise">Tells the extensions of one thing, with the id of the extension that alone has done it, or <see langword="null"/> when the user or several did.</param>
/// <param name="notices">Knows which extension does something, or <see langword="null"/> when that does not matter.</param>
public sealed class NoticeQueue<T>(IUiDispatcher? dispatcher, Action<T, string?> raise, ExtensionNotices? notices = null)
    where T : notnull
{
    private readonly SortedDictionary<T, string?> _waiting = [];

    /// <summary>
    /// Adds a thing that happened, on the UI thread.
    /// </summary>
    /// <param name="happened">The thing.</param>
    public void Add(T happened)
    {
        bool isPosted = _waiting.Count > 0;

        _waiting[happened] = !_waiting.TryGetValue(happened, out string? author) || author == notices?.Author ? notices?.Author : null;

        if (isPosted)
            return;

        if (dispatcher is null)
            RaiseAll();
        else
            dispatcher.PostNotice(RaiseAll);
    }

    /// <summary>
    /// Tells at once what waits, on the UI thread, because the program goes on to something after which it is not true any more. The caller has to be at a point where an extension sees no half done work.
    /// </summary>
    public void TellNow()
        => RaiseAll();

    private void RaiseAll()
    {
        KeyValuePair<T, string?>[] happened = [.. _waiting];

        // What the handlers do is told in a turn after this one.
        _waiting.Clear();

        foreach ((T thing, string? author) in happened)
            raise(thing, author);
    }
}
