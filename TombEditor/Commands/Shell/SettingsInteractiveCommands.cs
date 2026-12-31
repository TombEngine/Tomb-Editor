#nullable enable

using NLog;
using System;
using System.Diagnostics;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands.Shell;

/// <summary>
/// The interactive commands of the type <see cref="CommandType.Settings"/>: their entries in the command table (<see cref="AddTo"/>) and the bodies that are more than one call. Every caller of an interactive id
/// (the menu, the keys, the host) runs the body of its entry, so every path runs the same code.
/// </summary>
/// <remarks>
/// <c>Commands/</c> adds no new reference to a feature slice (AGENTS.md, Feature Slices). The level settings and the editor options are windows of feature slices, so the table that builds the family
/// passes their bodies in. The keyboard layout dialog is reached through the existing <see cref="KeyboardDialogLauncher"/>; the body reads the services that it passes to the launcher from the
/// service locator, because the command table that runs the body has no container.
/// </remarks>
/// <param name="session">The session of the level.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="extensionCommands">The commands of the extensions, which the keyboard layout dialog lists.</param>
internal sealed class SettingsInteractiveCommands(LevelSession session, INotificationService notifications, ExtensionCommands extensionCommands)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Adds the entries of the type <see cref="CommandType.Settings"/> to the command table, in the order that the keyboard layout dialog and the default hotkeys show.
    /// </summary>
    /// <param name="commands">The command table.</param>
    /// <param name="editLevelSettings">The body of the level settings command, which opens the window of a feature slice.</param>
    /// <param name="editOptions">The body of the editor options command, which opens the window of a feature slice.</param>
    public static void AddTo(InteractiveCommandTable commands, Action<CommandArgs> editLevelSettings, Action<CommandArgs> editOptions)
    {
        InteractiveCommandTable<SettingsInteractiveCommands> table = commands.For<SettingsInteractiveCommands>();

        table.Add("EditLevelSettings", "Level settings...", CommandType.Settings, editLevelSettings);
        table.Add("EditOptions", "Editor options...", CommandType.Settings, editOptions);
        table.Add("StartWadTool", "Start Wad Tool...", CommandType.Settings, static (tools, _) => tools.StartTool(DefaultPaths.WadToolExecutable, "Wad Tool", static settings => settings.LevelFilePath));
        table.Add("StartSoundTool", "Start Sound Tool...", CommandType.Settings, static (tools, _) => tools.StartTool(DefaultPaths.SoundToolExecutable, "Sound Tool", static settings => settings.MakeAbsolute(settings.LevelFilePath)));
        table.Add("EditKeyboardLayout", "Edit keyboard layout...", CommandType.Settings, static (tools, args) => tools.EditKeyboardLayout(args));
    }

    /// <summary>
    /// Starts another program of the suite, with the level when it has a file (<c>-r "path"</c>). A failure to start is logged and shown as an error message.
    /// </summary>
    /// <param name="executable">The path of the program.</param>
    /// <param name="name">The name of the program in the messages.</param>
    /// <param name="levelPath">Gives the path of the level file that the program opens, from the settings of a level that has a file.</param>
    private void StartTool(string executable, string name, Func<LevelSettings, string> levelPath)
    {
        try
        {
            if (!string.IsNullOrEmpty(session.Level.Settings.LevelFilePath))
                Process.Start(executable, "-r \"" + levelPath(session.Level.Settings) + "\"");
            else
                Process.Start(executable);
        }
        catch (Exception exc)
        {
            s_logger.Error(exc, "Error while starting " + name + ".");
            notifications.NotifyOrClear("Error while starting " + name + ".", PopupType.Error);
        }
    }

    /// <summary>Opens the keyboard layout dialog over the key bindings, which are loaded when the main window opens; before that it shows an error message.</summary>
    /// <param name="args">The arguments of the command.</param>
    private void EditKeyboardLayout(CommandArgs args)
    {
        // The dialog needs the message service, which is asked for first as the view model did when it built itself, and the key bindings, which are loaded when the main window opens.
        var messages = ServiceLocator.ResolveService<IMessageService>();
        var localization = ServiceLocator.ResolveService<ILocalizationService>();

        if (ServiceLocator.GetService<WorkbenchKeyBindingsFactory>()?.GetAsync() is not { IsCompletedSuccessfully: true } keys)
        {
            notifications.Refuse("The keyboard shortcuts are not available.", PopupType.Error);
            return;
        }

        args.End = CommandEnd.InBackground(KeyboardDialogLauncher.ShowAsync(notifications, args.Window, keys.Result, extensionCommands.All, messages, localization));
    }
}
