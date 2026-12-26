using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombLib.Workbench.Palette;

/// <summary>
/// The commands that open the palette in each mode of the table, with their default keys.
/// </summary>
/// <remarks>
/// <para>
/// Each row of <see cref="PaletteModes"/> has a command (<c>palette.commands</c>, <c>palette.files</c>, ...). A command is
/// unavailable while no provider serves its mode, so its key falls through to the control (the key dispatch consumes a stroke only
/// for a command that can run) and its menu item and palette row are dimmed with the reason.
/// </para>
/// <para>
/// The commands are interactive: the user is present, so the agent bridge never offers them. The host is asked lazily, and this is
/// the one contributor that needs a lazy accessor: the palette host takes the command host, and the command host resolves its
/// contributors inside its own factory, so a palette host taken in the constructor would recurse into the factory that is
/// resolving this contributor.
/// </para>
/// <para>
/// The keys are part of the one chord catalog of the application (<see cref="WorkbenchKeyBindings"/>), where a chord belongs to one
/// command: Ctrl+Shift+P, Ctrl+P, Ctrl+G, Ctrl+Shift+O and Ctrl+T are claimed here, so a command of the studio that also wants one
/// of them must be one of these commands (go to line is <c>palette.line</c>) or take another chord.
/// </para>
/// </remarks>
public sealed class PaletteCommands : ICommandContributor, IKeyBindingContributor
{
    private readonly Func<PaletteHost> _getHost;
    private readonly PaletteCommandLabels _labels;

    /// <summary>
    /// Initializes a new instance of the <see cref="PaletteCommands"/> class.
    /// </summary>
    /// <param name="getHost">Returns the palette host, called when a command runs or is checked.</param>
    /// <param name="labels">The texts of the commands, or <see langword="null"/> for English.</param>
    public PaletteCommands(Func<PaletteHost> getHost, PaletteCommandLabels? labels = null)
    {
        _getHost = getHost;
        _labels = labels ?? new PaletteCommandLabels();
    }

    /// <inheritdoc />
    public string Contributor => "palette";

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        foreach (PaletteMode mode in PaletteModes.All)
            yield return CreateCommand(mode);
    }

    /// <summary>
    /// Gets the default key of the command that opens the palette in the command mode (Ctrl+Shift+P with the Windows profile). It is the one definition of that key: an application that
    /// opens the command mode with a command of its own takes its default from here, so the key never drifts from the one of the other applications.
    /// </summary>
    /// <param name="primary">The modifier profile of the platform.</param>
    /// <returns>The stroke.</returns>
    public static KeyStroke GetCommandsStroke(PrimaryModifierProfile primary)
        => primary.Stroke(KeyCode.P, KeyModifiers.Shift);

    /// <inheritdoc />
    public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
    {
        yield return WorkbenchKeyBinding.Create(PaletteModes.Commands.CommandId, KeyScope.Global, GetCommandsStroke(primary));

        yield return WorkbenchKeyBinding.Create(PaletteModes.Files.CommandId, KeyScope.Global, primary.Stroke(KeyCode.P));
        yield return WorkbenchKeyBinding.Create(PaletteModes.Line.CommandId, KeyScope.Global, primary.Stroke(KeyCode.G));
        yield return WorkbenchKeyBinding.Create(PaletteModes.DocumentSymbols.CommandId, KeyScope.Global, primary.Stroke(KeyCode.O, KeyModifiers.Shift));
        yield return WorkbenchKeyBinding.Create(PaletteModes.WorkspaceSymbols.CommandId, KeyScope.Global, primary.Stroke(KeyCode.T));

        // A command without a default key is declared too, so the user can bind it.
        yield return new WorkbenchKeyBinding(PaletteModes.DocumentSymbolsByKind.CommandId, KeyScope.Global, []);
        yield return new WorkbenchKeyBinding(PaletteModes.OpenEditors.CommandId, KeyScope.Global, []);
        yield return new WorkbenchKeyBinding(PaletteModes.ScriptCatalog.CommandId, KeyScope.Global, []);
        yield return new WorkbenchKeyBinding(PaletteModes.TabSize.CommandId, KeyScope.Global, []);
        yield return new WorkbenchKeyBinding(PaletteModes.Modes.CommandId, KeyScope.Global, []);
    }

    private CommandDescriptor CreateCommand(PaletteMode mode)
        => CommandDescriptor.CreateWithoutResult(
                mode.CommandId,
                CommandKind.Interactive,
                (_, _) =>
                {
                    _getHost().Open(mode);

                    return Task.CompletedTask;
                })
            .WithTitle(_labels.GetTitle(mode))
            .WithCategory(_labels.Category)
            .WithAvailability(() => _getHost().IsAvailable(mode) ? null : _labels.GetUnavailableReason(mode));
}
