using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;
using TombLib.Workbench.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Tells the extensions that something happened. The program goes on whatever they do, so one that fails is logged and named to the user, and the others are told.
/// </summary>
/// <param name="messages">Shows the user what an extension failed with.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to call the handlers on the thread of the caller.</param>
/// <param name="logger">Logs the handlers of the program itself that failed.</param>
/// <param name="runs">Knows the runs of the commands, to which the handlers do not belong, or <see langword="null"/> when no extension has a command.</param>
/// <param name="logs">Logs the handlers of the extensions that failed, or <see langword="null"/>.</param>
public sealed class ExtensionNotices(IExtensionMessages messages, IUiDispatcher? dispatcher = null, ILogger<ExtensionNotices>? logger = null, ExtensionRuns? runs = null,
    ExtensionLogs? logs = null)
{
    /// <summary>Gets the id of the extension that changes the open file at this moment (<see cref="ChangeAs"/>), or <see langword="null"/> when it is the user or the program.</summary>
    public string? Author { get; private set; }

    /// <summary>
    /// Tells whether what an extension has registered with a service of the program counts. An extension that failed while it started takes part in nothing, although its handlers are still there.
    /// </summary>
    /// <param name="handler">The method that the extension registered.</param>
    /// <returns><see langword="false"/> when the method belongs to an extension that does not run.</returns>
    public static bool Counts(Delegate handler)
        => GetExtension(handler) is not { IsRunning: false };

    /// <summary>
    /// Changes the open file for an extension, on the UI thread. What the program tells meanwhile is by this extension.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="extensionId">The id of the extension.</param>
    /// <param name="change">Makes the change.</param>
    /// <returns>The result of the change.</returns>
    public T ChangeAs<T>(string extensionId, Func<T> change)
    {
        string? before = Author;

        Author = extensionId;

        try
        {
            return change();
        }
        finally
        {
            Author = before;
        }
    }

    /// <summary>
    /// Calls the handlers of an event on the UI thread. The program does not wait for what they do after their first <c>await</c>.
    /// </summary>
    /// <typeparam name="TNotice">What the handlers are told.</typeparam>
    /// <param name="handlers">The event.</param>
    /// <param name="notice">The notice.</param>
    public void Raise<TNotice>(Func<TNotice, Task>? handlers, TNotice notice)
        => _ = RaiseAsync(handlers, _ => notice);

    /// <summary>
    /// Calls the handlers of an event on the UI thread.
    /// </summary>
    /// <typeparam name="TNotice">What the handlers are told.</typeparam>
    /// <param name="handlers">The event.</param>
    /// <param name="create">Makes the notice for the extension with the id, or for a handler of the program itself, which has <see langword="null"/>.</param>
    /// <returns>A task that ends with the last handler. It does not fail.</returns>
    public Task RaiseAsync<TNotice>(Func<TNotice, Task>? handlers, Func<string?, TNotice> create)
    {
        if (handlers is null)
            return Task.CompletedTask;

        Task all = Task.CompletedTask;

        dispatcher.RunOnUiThread(() =>
        {
            if (runs is null)
                all = Call();
            else
                runs.CallOutside(() => all = Call());
        });

        return all;

        Task Call()
            => dispatcher.CallWithNormalPriority(() => CallAllAsync(handlers, create));
    }

    /// <summary>
    /// Logs that an extension failed and tells the user.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <param name="text">What failed, for the log.</param>
    /// <param name="exception">The exception.</param>
    /// <param name="isShown">Whether the user is told. An extension that fails again and again is only logged.</param>
    public void Report(ExtensionManifest extension, string text, Exception exception, bool isShown = true)
    {
        logs?.For(extension.Id).Fail(text, exception);

        if (isShown)
            Show(extension.Name, exception);
    }

    private static ExtensionLoadContext? GetExtension(Delegate handler)
        => AssemblyLoadContext.GetLoadContext(handler.Method.Module.Assembly) as ExtensionLoadContext;

    private Task CallAllAsync<TNotice>(Func<TNotice, Task> handlers, Func<string?, TNotice> create)
    {
        var calls = new List<Task>();

        foreach (Func<TNotice, Task> handler in Delegate.EnumerateInvocationList(handlers))
        {
            if (Counts(handler))
                calls.Add(CallAsync(handler, create));
        }

        return Task.WhenAll(calls);
    }

    private async Task CallAsync<TNotice>(Func<TNotice, Task> handler, Func<string?, TNotice> create)
    {
        ExtensionManifest? extension = GetExtension(handler)?.Manifest;

        try
        {
            // A handler of an extension can return the task of work that never began, which is null.
            if (handler(create(extension?.Id)) is { } task)
                await task;
        }
        catch (OperationCanceledException)
        {
            // The extension gave up by itself, as a command can.
        }
        catch (Exception exception)
        {
            string name = extension?.Name ?? handler.Method.Module.Assembly.GetName().Name!;

            if (extension is null)
            {
                logger?.LogError(exception, "{Name} failed in a notice.", name);
                Show(name, exception);
            }
            else
            {
                Report(extension, $"The extension {name} failed in a notice ({typeof(TNotice).Name}).", exception);
            }
        }
    }

    private void Show(string name, Exception exception)
        => messages.Show($"The extension {name} failed: {exception.Message}", MessageKind.Error);
}
