#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using NLog.Extensions.Logging;
using System;
using TombEditor.Commands;
using TombEditor.Services;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.DependencyInjection;

namespace TombEditor.Composition;

/// <summary>
/// The composition root of Tomb Editor: what the program needs besides what <c>WPFInitializer</c> registers (WPF, the theme and the dialog services).
/// </summary>
public static class TombEditorServiceCollectionExtensions
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Registers the editor accessor and the narrow views of the editor, the focus probe of the key bindings, the command host of the workbench and the legacy commands.
    /// </summary>
    /// <param name="services">The service collection, as <c>WPFInitializer.InitializeWPF</c> made it.</param>
    /// <param name="getEditor">Returns the editor, or <see langword="null"/> to use <see cref="Editor.Instance"/>; a test gives the editor it owns.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <para>
    /// Every registration is lazy: nothing is created until a service is asked for, so batch mode and a second instance, which build the container and never
    /// use the host, pay nothing. The container is built before the <see cref="Editor"/> exists, so the editor comes through the <see cref="EditorAccessor"/>.
    /// </para>
    /// <para>
    /// The probe that tells where the editor tier of the key bindings applies is registered before <c>AddWorkbenchWpf</c>, which keeps what is there
    /// (see <see cref="TombEditorEditingFocus"/>). No key is bound to the host yet, and the commands of the host (<see cref="LegacyCommandContributor"/>) are not
    /// bound to a menu, a button or a key either.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddTombEditor(this IServiceCollection services, Func<Editor?>? getEditor = null)
    {
        services.AddLogging(static builder => builder.AddNLog());

        services.AddSingleton(getEditor is null ? new EditorAccessor() : new EditorAccessor(getEditor));
        AddEditorViews(services);

        services.AddSingleton<IEditorFocusProbe, TombEditorEditingFocus>();
        services.AddWorkbenchWpf();
        services.AddWorkbenchCommands(CreateHostOptions);
        services.AddCommandContributor<LegacyCommandContributor>();

        return services;
    }

    // The narrow interfaces that the editor implements, for the commands of the suite architecture to take instead of the whole editor. All of them are the one editor,
    // read from the accessor when first asked for. The container disposes what a factory made when it is disposed itself, and the editor is disposable: the program
    // never disposes its container and the editor has an owner of its own, so a test that disposes a provider disposes the editor it gave, as a second Dispose.
    private static void AddEditorViews(IServiceCollection services)
    {
        AddEditorView<IEditorChanges>(services);
        AddEditorView<IEditorConfiguration>(services);
        AddEditorView<IEditorMode>(services);
        AddEditorView<ILevelContext>(services);
        AddEditorView<ISelection>(services);
        AddEditorView<IShellCommands>(services);
        AddEditorView<IUndoService>(services);
    }

    private static void AddEditorView<TView>(IServiceCollection services)
        where TView : class
        => services.AddSingleton(static provider => (TView)(object)provider.GetRequiredService<EditorAccessor>().Current);

    private static CommandHostOptions CreateHostOptions(IServiceProvider provider)
        => new()
        {
            Dispatcher = provider.GetService<IUiDispatcher>(),
            ReportFault = static exception => s_logger.Error(exception, "A command or a surface of Tomb Editor failed.")
        };
}
