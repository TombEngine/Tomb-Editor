#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.QuickPick.Commands;
using System;
using TombEditor.Features.CommandPalette;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Palette;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Composition;

/// <summary>
/// The command palette slice of the composition root: the interactive commands in a popup of the main window.
/// </summary>
public static class TombEditorCommandPaletteServiceCollectionExtensions
{
    /// <summary>
    /// Registers the command palette (<see cref="CommandPaletteLauncher"/>), which lists the interactive commands (<see cref="CommandPaletteRows"/>) with the key that each has now.
    /// </summary>
    /// <param name="services">The service collection, with the command host slice, the surfaces slice and the key bindings slice.</param>
    /// <param name="recentsFile">The full path of the file that keeps the commands that the palette ran last.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// The palette is opened by the interactive command <c>ShowCommandPalette</c>, which has its key like every other command, so only the palette host is registered and not the palette
    /// commands of the workbench (<c>palette.commands</c> and its kind): their default keys, such as Ctrl+T, belong to commands of the editor. The editor has no files mode, so a text with
    /// no prefix lists the commands too (one mode, one list of recent commands), and the commands that were run last are kept between runs in a file beside the other files of the user.
    /// </remarks>
    public static IServiceCollection AddTombEditorCommandPalette(this IServiceCollection services, string recentsFile)
    {
        services.AddSingleton<CommandPaletteRows>();
        services.AddPaletteHost(provider => CreatePaletteOptions(provider, recentsFile));
        services.AddSingleton(static provider =>
        {
            // The palette shows the key that each command has now, which follows a rebinding.
            var host = provider.GetRequiredService<PaletteHost>();
            var shortcuts = provider.GetRequiredService<ShortcutTexts>();

            host.GetShortcutText = id => shortcuts[id];

            return new CommandPaletteLauncher(host, provider.GetRequiredService<ExtensionIcons>());
        });

        return services;
    }

    private static PaletteHostOptions CreatePaletteOptions(IServiceProvider provider, string recentsFile)
    {
        var text = provider.GetRequiredService<ILocalizationService>();

        var commands = CommandQuickPickOptions.Default with
        {
            Name = text["~TombEditor.CommandPalette.Name"],
            Placeholder = text["~TombEditor.CommandPalette.Placeholder"],
            EmptyText = text["~TombEditor.CommandPalette.Empty"],
            RecentGroupLabel = text["~TombEditor.CommandPalette.Recent"],
            OtherGroupLabel = text["~TombEditor.CommandPalette.Other"]
        };

        return new PaletteHostOptions
        {
            RefineCommandItem = provider.GetRequiredService<CommandPaletteRows>().Refine,
            RecentsPath = recentsFile,
            Commands = commands,
            CommandsWithoutPrefix = true
        };
    }
}
