#nullable enable

using Keys = TombLib.Input.EditorKey;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Modes;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Shell;
using TombEditor.Commands.Texturing;
using TombEditor.Commands.View;
using TombEditor.Features.ColorEditing;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF;

#nullable restore

namespace TombEditor
{
    public enum CommandType
    {
        General,
        File,
        Edit,
        Rooms,
        Geometry,
        Sectors,
        Objects,
        Textures,
        Lighting,
        View,
        Windows,
        Settings
    }

    public class CommandObj
    {
        public string Name { get; set; }
        public string FriendlyName { get; set; }
        public Action<CommandArgs> Execute { get; set; }
        public CommandType Type { get; set; }
    }

    public class CommandArgs
    {
        public Editor Editor;
        public IWindowOwner Window;
        public Keys KeyData = Keys.None;

        public CommandArgs() { }

        public CommandArgs(IWindowOwner window, Editor editor)
        {
            Window = window;
            Editor = editor;
        }
    }

    public static class CommandHandler
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();
        private static List<CommandObj> _commands = new List<CommandObj>();
        public static IEnumerable<CommandObj> Commands => _commands;

        public static CommandObj GetCommand(string name)
        {
            CommandObj command = _commands.FirstOrDefault(cmd => cmd.Name.Equals(name, StringComparison.InvariantCultureIgnoreCase));
            if (command is null)
                throw new KeyNotFoundException("Command with name '" + name + "' not found.");

            return command;
        }

        public static System.Windows.Input.ICommand GetCommand(string name, CommandArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);

            var command = GetCommand(name);
            return new CommunityToolkit.Mvvm.Input.RelayCommand(
                () => command.Execute?.Invoke(ResolveCommandArgs(args)),
                () => args.Editor is not null);
        }

        public static System.Windows.Input.ICommand GetCommand(string name, Func<CommandArgs> argsFactory)
        {
            ArgumentNullException.ThrowIfNull(argsFactory);

            var command = GetCommand(name);
            return new CommunityToolkit.Mvvm.Input.RelayCommand(
                () => command.Execute?.Invoke(argsFactory()));
        }

        private static CommandArgs ResolveCommandArgs(CommandArgs args)
        {
            ArgumentNullException.ThrowIfNull(args);

            var window = args.Window;

            if (!window.IsValid())
                window = WPFUtils.GetWindowOwner();

            return new CommandArgs
            {
                Editor = args.Editor,
                Window = window,
                KeyData = args.KeyData
            };
        }

        private static void EditObjectTransform(CommandArgs args)
        {
            if (args.Editor.SelectedObject is not PositionBasedObjectInstance)
            {
                args.Editor.SendMessage("Select a position-based object first.", PopupType.Warning);
                return;
            }

            var transformViewModel = new TombEditor.Features.Dialogs.Transform.TransformWindowViewModel(
                (PositionBasedObjectInstance)args.Editor.SelectedObject,
                args.Editor);

            DialogHost.Show(transformViewModel, args.Window);

            if (transformViewModel.DialogResult != true)
                return;

            args.Editor.ObjectChange(args.Editor.SelectedObject, ObjectChangeType.Change);
        }

        private static void AddCommand(string commandName, string friendlyName, CommandType type, Action<CommandArgs> command)
        {
            if (_commands.Any(cmd => cmd.Name.Equals(commandName, StringComparison.InvariantCultureIgnoreCase)))
                throw new InvalidOperationException("You cannot add multiple commands with the same name.");

            command += delegate { logger.Info(commandName); };
            _commands.Add(new CommandObj() { Name = commandName, FriendlyName = friendlyName, Execute = command, Type = type });
        }

        static CommandHandler()
        {
            var table = new LegacyCommandTable(AddCommand);

            GeneralLegacyCommands.AddTo(table);

            ViewLegacyCommands.AddTo(table);

            // The Objects family declares its entries itself; the transform opens a window of a feature slice and gets its body from here.
            ObjectLegacyCommands.AddTo(table, editObjectTransform: EditObjectTransform);

            GeometryLegacyCommands.AddTo(table);

            // The Textures family declares its entries itself; the remap and the search open windows of feature slices and get their bodies from here.
            TexturingLegacyCommands.AddTo(
                table,
                remapTexture: args => DialogHost.Show(new TombEditor.Features.Dialogs.TextureRemap.TextureRemapWindowViewModel(args.Editor), args.Window),
                searchTextures: args => DialogHost.Current.ShowOrActivateTool(() => new TombEditor.Features.Dialogs.FindTextures.FindTexturesWindowViewModel(args.Editor), args.Window));

            // The Rooms family declares its entries itself; the two that open a window of a feature slice get their bodies from here.
            RoomLegacyCommands.AddTo(
                table,
                editAmbientLight: args => AmbientLightEditor.Edit(args.Editor),
                // Surface the existing window if one is already open instead of stacking duplicates.
                applyRoomProperties: args => DialogHost.Current.ShowOrActivateTool(() => new TombEditor.Features.Dialogs.RoomProperties.RoomPropertiesWindowViewModel(), System.Windows.Application.Current.MainWindow));

            LevelFileLegacyCommands.AddTo(table);

            // The Edit family declares its entries itself; the search opens a window of a feature slice and gets its body from here.
            EditLegacyCommands.AddTo(
                table,
                search: args => DialogHost.Current.ShowOrActivateTool(() => new TombEditor.Features.Dialogs.Search.SearchWindowViewModel(args.Editor), System.Windows.Application.Current.MainWindow));

            WindowLegacyCommands.AddTo(table);

            // The level settings and the editor options open windows of feature slices, so their bodies are given here.
            SettingsLegacyCommands.AddTo(
                table,
                editLevelSettings: args => DialogHost.Show(new TombEditor.Features.Dialogs.LevelSettings.LevelSettingsWindowViewModel(args.Editor), args.Window),
                editOptions: args => DialogHost.Show(new TombEditor.Features.Dialogs.Options.OptionsWindowViewModel(args.Editor), args.Window));

            LightLegacyCommands.AddTo(table);

            SectorLegacyCommands.AddTo(table);

            _commands = _commands.OrderBy(o => o.Type).ToList();
        }
    }
}
