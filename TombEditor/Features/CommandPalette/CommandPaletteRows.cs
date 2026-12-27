#nullable enable

using Nickelony.Toolkit.QuickPick;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands;
using TombEditor.ExtensionHosting;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.CommandPalette;

/// <summary>
/// Decides which commands the command palette lists and which of them it shows dimmed, by the same rules that the main menu follows.
/// </summary>
/// <remarks>
/// <para>
/// The palette lists the commands of the command table (<c>CommandHandler.Commands</c>), the commands of the extensions (<see cref="ExtensionCommands"/>) and nothing else of the command host (<c>CommandHost</c>). The interactive commands carry the hotkeys, the menu
/// rules and the behavior that the user knows. The host also holds the undo and redo of its history (<c>edit.undo</c>, <c>edit.redo</c>), which duplicate an interactive command under another title,
/// have no shortcut and report a refusal only as a run result, so they stay out. What the host cannot know is how the editor presents an interactive command: the menu
/// hides the commands that the engine of the level does not use (<see cref="InteractiveCommandStates.IsVisible"/>) and dims the ones that need a selection or a state that is not there
/// (<see cref="InteractiveCommandStates.IsEnabled"/>). The palette is a surface of the same kind, so it follows both; a key still runs a dimmed command, as before (see <see cref="InteractiveCommandStates"/>).
/// </para>
/// <para>
/// <b>Left out.</b> The command that opens the palette, which is the way the user got here, and <c>HighlightSplit1</c> to <c>HighlightSplit9</c>, which show a split only while their key is held
/// (the 3D view clears the highlight when the key is released), so a run from the palette would leave the highlight on with no key to end it.
/// </para>
/// </remarks>
public sealed class CommandPaletteRows
{
    /// <summary>The icon key of a row whose command has no icon. The palette shows an empty picture for it, so the names of all rows start at the same place.</summary>
    public const string NoIconKey = "";

    private const string SplitHighlightPrefix = "HighlightSplit";

    private static readonly HashSet<string> s_interactiveIds = [.. CommandHandler.Commands.Select(static command => command.Name)];

    private readonly InteractiveCommandStates _states;
    private readonly ExtensionCommands _extensionCommands;
    private readonly ILocalizationService _text;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandPaletteRows"/> class.
    /// </summary>
    /// <param name="states">The rules by which the menu shows a command.</param>
    /// <param name="extensionCommands">The commands of the extensions, which are listed too.</param>
    /// <param name="text">The language of the user.</param>
    public CommandPaletteRows(InteractiveCommandStates states, ExtensionCommands extensionCommands, ILocalizationService text)
    {
        _states = states;
        _extensionCommands = extensionCommands;
        _text = text;
    }

    /// <summary>
    /// Refines the row of a command of the palette.
    /// </summary>
    /// <param name="item">The row, whose key is the id of the command.</param>
    /// <returns>The row with the icon of the command, dimmed when the menu would dim the command; <see langword="null"/> when the palette does not list the command.</returns>
    public QuickPickItem? Refine(QuickPickItem item)
    {
        // A command of an extension declares its availability, which the palette shows by itself.
        if (_extensionCommands.Find(item.Key) is { } entry)
            return item with { IconKey = entry.Command.Icon is null ? NoIconKey : entry.Id };

        if (!IsListed(item.Key))
            return null;

        // The palette gives every row the category of its command as the icon key, which is no icon here.
        QuickPickItem row = item with { IconKey = CommandIcons.GetPath(item.Key) ?? NoIconKey };

        return _states.IsEnabled(item.Key, CommandSurface.Menu) ? row : row with { IsEnabled = false, Detail = GetUnavailableText() };
    }

    /// <summary>
    /// Tells whether the palette lists a command now.
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns><see langword="false"/> for a command that is not of the command table, that makes no sense from the palette, or that the menu hides now.</returns>
    private bool IsListed(string commandId)
    {
        return s_interactiveIds.Contains(commandId)
            && !string.Equals(commandId, CommandPaletteCommand.Name, StringComparison.Ordinal)
            && !commandId.StartsWith(SplitHighlightPrefix, StringComparison.Ordinal)
            && _states.IsVisible(commandId);
    }

    private string GetUnavailableText()
        => _text["~TombEditor.CommandPalette.Unavailable"];
}
