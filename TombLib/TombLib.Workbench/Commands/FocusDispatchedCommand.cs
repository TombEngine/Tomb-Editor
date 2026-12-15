using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.Commands;

/// <summary>
/// One command that runs the handler of the place that has the focus, for a key that means different things in different places.
/// </summary>
/// <remarks>
/// <para>
/// One chord belongs to one command (<see cref="Keys.WorkbenchKeyBindings"/>), so F2 cannot rename a symbol in the editor and a file in
/// the explorer as two commands. It is one command, <c>edit.rename</c>, and each place adds its handler under the name of its focus
/// context, which the UI half reads from the keyboard focus. While no handler serves the current context the command is unavailable,
/// so the key falls through to the control, which is what a control that owns the key itself needs.
/// </para>
/// <para>
/// A slice that lives for one opened project adds its handler when its scope starts and disposes the handle with the scope; the key
/// itself is declared once, up front, by a key binding contributor.
/// </para>
/// </remarks>
public sealed class FocusDispatchedCommand
{
    private readonly string _commandId;
    private readonly Func<string?> _getFocusContext;
    private readonly ICommandStateNotifier? _state;
    private readonly string _noHandlerReason;
    private readonly object _gate = new();

    private Handler[] _handlers = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="FocusDispatchedCommand"/> class.
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <param name="getFocusContext">Returns the name of the place that has the keyboard focus, or <see langword="null"/> for none.</param>
    /// <param name="state">Told when a handler is added or removed, so the menus and keys read the availability again, or <see langword="null"/>.</param>
    /// <param name="noHandlerReason">Why the command is unavailable while no handler serves the focus context; the studio passes its translation (T3).</param>
    public FocusDispatchedCommand(
        string commandId,
        Func<string?> getFocusContext,
        ICommandStateNotifier? state = null,
        string noHandlerReason = "The command is not available here.")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandId);

        _commandId = commandId;
        _getFocusContext = getFocusContext;
        _state = state;
        _noHandlerReason = noHandlerReason;
    }

    /// <summary>
    /// Adds the handler of a focus context.
    /// </summary>
    /// <param name="context">The name of the focus context, compared ordinally.</param>
    /// <param name="run">Runs the command for the context.</param>
    /// <param name="getUnavailableReason">Returns why the command cannot run for the context now, or <see langword="null"/> when it can.</param>
    /// <returns>The handle that removes the handler.</returns>
    /// <exception cref="ArgumentException">The context already has a handler.</exception>
    public IDisposable Add(string context, Func<Task> run, Func<string?>? getUnavailableReason = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(context);

        var handler = new Handler(context, run, getUnavailableReason);

        lock (_gate)
        {
            if (_handlers.Any(existing => string.Equals(existing.Context, context, StringComparison.Ordinal)))
                throw new ArgumentException($"The focus context '{context}' already has a handler for '{_commandId}'.", nameof(context));

            _handlers = [.. _handlers, handler];
        }

        _state?.RaiseCommandStateChanged(_commandId);

        return new Registration(this, handler);
    }

    /// <summary>
    /// Creates the descriptor to register for the command.
    /// </summary>
    /// <param name="kind">The kind of the command.</param>
    /// <returns>The descriptor, which the caller may give a title, a category and a placement.</returns>
    public CommandDescriptor CreateDescriptor(CommandKind kind = CommandKind.Action)
        => CommandDescriptor.CreateWithoutResult(_commandId, kind, (_, _) => FindHandler()?.Run() ?? Task.CompletedTask)
            .WithAvailability(GetUnavailableReason);

    private Handler? FindHandler()
    {
        string? context = _getFocusContext();

        return context is null ? null : Array.Find(_handlers, handler => string.Equals(handler.Context, context, StringComparison.Ordinal));
    }

    private string? GetUnavailableReason()
        => FindHandler() is { } handler ? handler.GetUnavailableReason?.Invoke() : _noHandlerReason;

    private void Remove(Handler handler)
    {
        lock (_gate)
        {
            if (!Array.Exists(_handlers, existing => ReferenceEquals(existing, handler)))
                return;

            _handlers = [.. _handlers.Where(existing => !ReferenceEquals(existing, handler))];
        }

        _state?.RaiseCommandStateChanged(_commandId);
    }

    private sealed class Handler(string context, Func<Task> run, Func<string?>? getUnavailableReason)
    {
        public string Context => context;

        public Func<Task> Run => run;

        public Func<string?>? GetUnavailableReason => getUnavailableReason;
    }

    private sealed class Registration(FocusDispatchedCommand owner, Handler handler) : IDisposable
    {
        public void Dispose()
            => owner.Remove(handler);
    }
}
