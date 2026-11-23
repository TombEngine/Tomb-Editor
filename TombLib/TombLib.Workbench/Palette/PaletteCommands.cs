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
/// The commands are interactive: the user is present, so the agent bridge never offers them. The host is asked lazily, because
/// the palette host needs the command host that registers these commands.
/// </para>
/// </remarks>
public sealed class PaletteCommands : ICommandContributor, IKeyBindingContributor
{
    private const string Category = "Palette";

    private readonly Func<PaletteHost> _getHost;

    /// <summary>
    /// Initializes a new instance of the <see cref="PaletteCommands"/> class.
    /// </summary>
    /// <param name="getHost">Returns the palette host, called when a command runs or is checked.</param>
    public PaletteCommands(Func<PaletteHost> getHost)
    {
        ArgumentNullException.ThrowIfNull(getHost);

        _getHost = getHost;
    }

    /// <inheritdoc />
    public string Contributor => "palette";

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands()
    {
        foreach (PaletteMode mode in PaletteModes.All)
            yield return CreateCommand(mode);
    }

    /// <inheritdoc />
    public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
    {
        yield return new WorkbenchKeyBinding(
            PaletteModes.Commands.CommandId,
            KeyScope.Global,
            [new KeyChord(primary.Stroke(KeyCode.P, KeyModifiers.Shift)), new KeyChord(new KeyStroke(KeyCode.F1, KeyModifiers.None))]);

        yield return WorkbenchKeyBinding.Create(PaletteModes.Files.CommandId, KeyScope.Global, primary.Stroke(KeyCode.P));
        yield return WorkbenchKeyBinding.Create(PaletteModes.Line.CommandId, KeyScope.Global, primary.Stroke(KeyCode.G));
        yield return WorkbenchKeyBinding.Create(PaletteModes.DocumentSymbols.CommandId, KeyScope.Global, primary.Stroke(KeyCode.O, KeyModifiers.Shift));
        yield return WorkbenchKeyBinding.Create(PaletteModes.WorkspaceSymbols.CommandId, KeyScope.Global, primary.Stroke(KeyCode.T));

        // A command without a default key is declared too, so the user can bind it.
        yield return new WorkbenchKeyBinding(PaletteModes.DocumentSymbolsByKind.CommandId, KeyScope.Global, []);
        yield return new WorkbenchKeyBinding(PaletteModes.OpenEditors.CommandId, KeyScope.Global, []);
        yield return new WorkbenchKeyBinding(PaletteModes.ScriptCatalog.CommandId, KeyScope.Global, []);
        yield return new WorkbenchKeyBinding(PaletteModes.Modes.CommandId, KeyScope.Global, []);
    }

    private static string TitleOf(PaletteMode mode)
        => mode == PaletteModes.Commands ? "Show All Commands"
        : mode == PaletteModes.Files ? "Go to File..."
        : mode == PaletteModes.Modes ? "Show Palette Modes"
        : $"{mode.Name}...";

    private CommandDescriptor CreateCommand(PaletteMode mode)
        => CommandDescriptor.CreateWithoutResult(
                mode.CommandId,
                CommandKind.Interactive,
                (_, _) =>
                {
                    _getHost().Open(mode);

                    return Task.CompletedTask;
                })
            .WithTitle(TitleOf(mode))
            .WithCategory(Category)
            .WithAvailability(() => _getHost().IsAvailable(mode) ? null : $"The {mode.Name} mode is not available.");
}
