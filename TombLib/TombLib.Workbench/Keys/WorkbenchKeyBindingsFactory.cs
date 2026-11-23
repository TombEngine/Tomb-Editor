using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.KeyBindings;
using TombLib.Workbench.Commands;

namespace TombLib.Workbench.Keys;

/// <summary>
/// Creates the one <see cref="WorkbenchKeyBindings"/> of the application once, asynchronously, because the override file is read
/// when the service starts and the UI thread must never wait for it.
/// </summary>
/// <remarks>
/// The composition root awaits <see cref="GetAsync"/> before it shows the window. Later callers get the same instance.
/// </remarks>
public sealed class WorkbenchKeyBindingsFactory
{
    private readonly CommandHost _host;
    private readonly IEnumerable<IKeyBindingContributor> _contributors;
    private readonly IEditorFocusProbe _editorFocus;
    private readonly string _overridesPath;
    private readonly IUiDispatcher? _dispatcher;
    private readonly ILogger? _logger;
    private readonly object _gate = new();

    private Task<WorkbenchKeyBindings>? _task;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkbenchKeyBindingsFactory"/> class.
    /// </summary>
    /// <param name="host">The command host whose commands the keys run.</param>
    /// <param name="contributors">The slices that declare key bindings.</param>
    /// <param name="editorFocus">Tells whether an editor has the keyboard focus.</param>
    /// <param name="overridesPath">The full path of the override file.</param>
    /// <param name="dispatcher">The UI dispatcher, or <see langword="null"/>.</param>
    /// <param name="logger">The logger, or <see langword="null"/>.</param>
    public WorkbenchKeyBindingsFactory(
        CommandHost host,
        IEnumerable<IKeyBindingContributor> contributors,
        IEditorFocusProbe editorFocus,
        string overridesPath,
        IUiDispatcher? dispatcher = null,
        ILogger? logger = null)
    {
        _host = host;
        _contributors = contributors;
        _editorFocus = editorFocus;
        _overridesPath = overridesPath;
        _dispatcher = dispatcher;
        _logger = logger;
    }

    /// <summary>Gets the key bindings, creating them on the first call.</summary>
    /// <param name="cancellationToken">Cancels the load of the override file of the first call.</param>
    /// <returns>The key bindings.</returns>
    public Task<WorkbenchKeyBindings> GetAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return _task ??= CreateAsync(cancellationToken);
    }

    private Task<WorkbenchKeyBindings> CreateAsync(CancellationToken cancellationToken)
    {
        PrimaryModifierProfile primary = PrimaryModifierProfile.ForCurrentPlatform;
        WorkbenchKeyBinding[] declarations = [.. _contributors.SelectMany(contributor => contributor.CreateKeyBindings(primary))];

        return WorkbenchKeyBindings.CreateAsync(
            _host,
            declarations,
            _overridesPath,
            _editorFocus,
            new WorkbenchKeyBindingsOptions { Dispatcher = _dispatcher, Logger = _logger },
            cancellationToken);
    }
}
