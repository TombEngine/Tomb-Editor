using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Posts what extensions are told of to a turn of its own.
/// </summary>
public static class NoticePosting
{
    /// <summary>
    /// Posts a call that does not belong to the work of the caller. An undo step that is open there, or an undo that runs, would otherwise take in what an extension does when it hears of it.
    /// </summary>
    /// <param name="dispatcher">The dispatcher of the UI thread.</param>
    /// <param name="tell">Tells the extensions.</param>
    /// <param name="priority">When the call comes in turn.</param>
    public static void PostNotice(this IUiDispatcher dispatcher, Action tell, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
    {
        // The dispatcher hands the async flow of the caller on with a post, and the steps of the history follow it.
        using (ExecutionContext.SuppressFlow())
            dispatcher.Post(tell, priority);
    }
}
