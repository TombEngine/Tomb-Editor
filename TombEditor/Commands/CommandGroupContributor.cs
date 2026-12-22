#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// The base of the contributor of a command group: it declares the interactive commands that it claims (<see cref="CommandGroupClaim"/>: some types, single commands included, single commands excluded)
/// under their interactive ids, and the Action cores of the group under their <c>area.action</c> ids. Every entry of the table is claimed by one group, which is how it reaches the catalog of the host.
/// </summary>
/// <remarks>
/// <para>
/// <b>Two ids for a command.</b> The interactive id (the name in <see cref="CommandHandler"/>) is what the menu, the toolbar, the keys, the view models and the characterization goldens run. Its
/// descriptor is the one of every entry of the table (<see cref="InteractiveCommandDescriptors"/>): Interactive, with the friendly name as the title and no availability, because the old rules of the
/// menu and the toolbar gate the surfaces only (<see cref="InteractiveCommandStates"/>), and the keys keep working as they did. It runs the body of its entry in the command table, which is a few lines
/// that read the selection and call the same wrapper of the group as every other caller. The new id is the core of the command, an Action with explicit typed arguments (see <see cref="Core{TArguments, TResult}"/>),
/// which an agent can run. It shows no dialog and no toast: a bad argument ends the run as invalid arguments, and a refusal of the state (<see cref="CommandRefusedException"/>) as unavailable.
/// </para>
/// <para>
/// A core has required arguments, so it has no key scope: nothing in <see cref="TombEditorKeyContributor"/> binds it, and no key runs it.
/// </para>
/// <para>
/// <b>Layout.</b> A new group goes in a folder of its own, with its own namespace, as the Objects group does (<c>Commands/Objects</c>); the groups that came earlier still keep their files in <c>Commands</c>.
/// </para>
/// </remarks>
public abstract class CommandGroupContributor : ICommandContributor, ICommandGroup
{
    private const string TextPrefix = "~TombEditor.Commands.";

    private readonly IReadOnlyList<CommandObj> _commands;
    private readonly string[] _claimedIds;
    private readonly EditorAccessor _editor;
    private readonly InteractiveCommandStates _states;
    private readonly ILocalizationService? _text;
    private readonly Func<IWindowOwner?> _getWindowOwner;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandGroupContributor"/> class.
    /// </summary>
    /// <param name="claim">The interactive commands that the group declares.</param>
    /// <param name="editor">Gives the editor that the interactive commands run on.</param>
    /// <param name="states">Tells which commands are toggles and whether they are on.</param>
    /// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
    /// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment (see <see cref="InteractiveCommandDescriptors.GetWindowOwnerSource"/>).</param>
    /// <exception cref="InvalidOperationException">The claim names a command that is not in the command table.</exception>
    protected CommandGroupContributor(CommandGroupClaim claim, EditorAccessor editor, InteractiveCommandStates states, ILocalizationService? text, Func<IWindowOwner?>? getWindowOwner)
    {
        _commands = claim.Resolve();
        _claimedIds = [.. _commands.Select(static command => command.Name)];
        _editor = editor;
        _states = states;
        _text = text;
        _getWindowOwner = InteractiveCommandDescriptors.GetWindowOwnerSource(getWindowOwner);
    }

    /// <inheritdoc />
    public abstract string Contributor { get; }

    /// <inheritdoc />
    public IReadOnlyCollection<string> ClaimedIds
        => _claimedIds;

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
        => [.. _commands.Select(command => InteractiveCommandDescriptors.Create(command, _states, Run)), .. CreateCores()];

    /// <summary>
    /// Creates the descriptors of the cores of the group.
    /// </summary>
    /// <returns>The descriptors, each made with <see cref="Core{TArguments, TResult}"/>, <see cref="CancellableCore{TArguments, TResult}"/>, <see cref="Core{TResult}"/> or <see cref="Query{TArguments, TResult}"/>.</returns>
    protected abstract IEnumerable<CommandDescriptor> CreateCores();

    /// <summary>
    /// Gets the key of the category of the cores, below <c>TombEditor.Commands</c>, for example <c>Geometry.Category</c>.
    /// </summary>
    protected abstract string CategoryKey { get; }

    /// <summary>
    /// Creates the descriptor of the core of a command: an Action that takes an arguments record and answers with data.
    /// </summary>
    /// <typeparam name="TArguments">The arguments record.</typeparam>
    /// <typeparam name="TResult">The answer.</typeparam>
    /// <param name="id">The id of the core, <c>area.action</c>.</param>
    /// <param name="textKey">The key of the title below <c>TombEditor.Commands</c>, with the block of the group, for example <c>Geometry.Raise</c>; the description has the same key followed by <c>Description</c>.</param>
    /// <param name="run">Runs the core. It must show nothing: it throws <see cref="CommandInvalidArgumentsException"/> for an argument that names something that does not exist, and <see cref="CommandRefusedException"/> for a state that cannot take the change.</param>
    /// <returns>The descriptor.</returns>
    protected CommandDescriptor Core<TArguments, TResult>(string id, string textKey, Func<TArguments, TResult> run)
    {
        return CommandDescriptor.Create<TArguments, TResult>(
                id,
                CommandKind.Action,
                (arguments, _, _) => Task.FromResult(Invoke(arguments, run)))
            .WithTitle(Text(textKey))
            .WithCategory(Text(CategoryKey))
            .WithDescription(Text(textKey + "Description"));
    }

    /// <summary>
    /// Creates the descriptor of the core of a long command that can be cancelled: an Action that takes an arguments record and the token of the run, and answers with data. It runs on the
    /// thread of the call, as the other cores do, and stops when the token of the run is cancelled.
    /// </summary>
    /// <typeparam name="TArguments">The arguments record.</typeparam>
    /// <typeparam name="TResult">The answer.</typeparam>
    /// <param name="id">The id of the core, <c>area.action</c>.</param>
    /// <param name="textKey">The key of the title below <c>TombEditor.Commands</c>, as for <see cref="Core{TArguments, TResult}"/>.</param>
    /// <param name="run">Runs the core, with the same rules as for <see cref="Core{TArguments, TResult}"/>.</param>
    /// <returns>The descriptor.</returns>
    protected CommandDescriptor CancellableCore<TArguments, TResult>(string id, string textKey, Func<TArguments, CancellationToken, TResult> run)
    {
        return CommandDescriptor.Create<TArguments, TResult>(
                id,
                CommandKind.Action,
                (arguments, _, cancellationToken) => Task.FromResult(Invoke(() => run(arguments, cancellationToken))))
            .WithTitle(Text(textKey))
            .WithCategory(Text(CategoryKey))
            .WithDescription(Text(textKey + "Description"));
    }

    /// <summary>
    /// Creates the descriptor of the core of a command that takes no arguments: an Action that answers with data.
    /// </summary>
    /// <typeparam name="TResult">The answer.</typeparam>
    /// <param name="id">The id of the core, <c>area.action</c>.</param>
    /// <param name="textKey">The key of the title below <c>TombEditor.Commands</c>, as for <see cref="Core{TArguments, TResult}"/>.</param>
    /// <param name="run">Runs the core, with the same rules as for <see cref="Core{TArguments, TResult}"/>.</param>
    /// <returns>The descriptor.</returns>
    protected CommandDescriptor Core<TResult>(string id, string textKey, Func<TResult> run)
    {
        return CommandDescriptor.Create<TResult>(
                id,
                CommandKind.Action,
                (_, _) => Task.FromResult(Invoke(run)))
            .WithTitle(Text(textKey))
            .WithCategory(Text(CategoryKey))
            .WithDescription(Text(textKey + "Description"));
    }

    /// <summary>
    /// Creates the descriptor of a query that takes no arguments: a command that only reads the editor and answers with data. A refusal of the state ends the run as unavailable, as for <see cref="Core{TArguments, TResult}"/>.
    /// </summary>
    /// <typeparam name="TResult">The answer.</typeparam>
    /// <param name="id">The id of the query, <c>area.action</c>.</param>
    /// <param name="textKey">The key of the title below <c>TombEditor.Commands</c>, as for <see cref="Core{TArguments, TResult}"/>.</param>
    /// <param name="run">Runs the query.</param>
    /// <returns>The descriptor.</returns>
    protected CommandDescriptor Query<TResult>(string id, string textKey, Func<TResult> run)
    {
        return CommandDescriptor.Create<TResult>(
                id,
                CommandKind.Query,
                (_, _) => Task.FromResult(Invoke(run)))
            .WithTitle(Text(textKey))
            .WithCategory(Text(CategoryKey))
            .WithDescription(Text(textKey + "Description"));
    }

    /// <summary>
    /// Creates the descriptor of a query: a command that only reads the editor and answers with data. A refusal of the state (an address of an object whose list changed since) ends the run as
    /// unavailable, as for <see cref="Core{TArguments, TResult}"/>.
    /// </summary>
    /// <typeparam name="TArguments">The arguments record.</typeparam>
    /// <typeparam name="TResult">The answer.</typeparam>
    /// <param name="id">The id of the query, <c>area.action</c>.</param>
    /// <param name="textKey">The key of the title below <c>TombEditor.Commands</c>, as for <see cref="Core{TArguments, TResult}"/>.</param>
    /// <param name="run">Runs the query.</param>
    /// <returns>The descriptor.</returns>
    protected CommandDescriptor Query<TArguments, TResult>(string id, string textKey, Func<TArguments, TResult> run)
    {
        return CommandDescriptor.Create<TArguments, TResult>(
                id,
                CommandKind.Query,
                (arguments, _, _) => Task.FromResult(Invoke(arguments, run)))
            .WithTitle(Text(textKey))
            .WithCategory(Text(CategoryKey))
            .WithDescription(Text(textKey + "Description"));
    }

    /// <summary>
    /// Creates the descriptor of a query that answers with data and with attachments, such as pictures: the query adds them to the context of the run. A refusal of the state ends the
    /// run as unavailable, as for <see cref="Core{TArguments, TResult}"/>.
    /// </summary>
    /// <typeparam name="TArguments">The arguments record.</typeparam>
    /// <typeparam name="TResult">The answer.</typeparam>
    /// <param name="id">The id of the query, <c>area.action</c>.</param>
    /// <param name="textKey">The key of the title below <c>TombEditor.Commands</c>, as for <see cref="Core{TArguments, TResult}"/>.</param>
    /// <param name="run">Runs the query; it attaches through the context (<see cref="CommandContext.Attach"/>).</param>
    /// <returns>The descriptor.</returns>
    protected CommandDescriptor Query<TArguments, TResult>(string id, string textKey, Func<TArguments, CommandContext, TResult> run)
    {
        return CommandDescriptor.Create<TArguments, TResult>(
                id,
                CommandKind.Query,
                (arguments, context, _) => Task.FromResult(Invoke(() => run(arguments, context))))
            .WithTitle(Text(textKey))
            .WithCategory(Text(CategoryKey))
            .WithDescription(Text(textKey + "Description"));
    }

    /// <summary>
    /// Gets the text of a key, or the key itself when the language service has none (a container that has no language service).
    /// </summary>
    /// <param name="key">The key below <c>TombEditor.Commands</c>.</param>
    /// <returns>The text.</returns>
    protected string Text(string key)
        => _text is not null && _text.TryGet(TextPrefix + key, out string? text) ? text : key;

    private static TResult Invoke<TResult>(Func<TResult> run)
    {
        try
        {
            return run();
        }
        catch (CommandRefusedException exception)
        {
            throw new CommandUnavailableException(exception.Message, exception);
        }
    }

    private static TResult Invoke<TArguments, TResult>(TArguments arguments, Func<TArguments, TResult> run)
        => Invoke(() => run(arguments));

    private void Run(CommandObj command)
        => InteractiveCommandDescriptors.Run(command, _editor, _getWindowOwner);
}
