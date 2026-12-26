#nullable enable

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
using TombEditor.Composition;
using TombEditor.Features.ColorEditing;
using TombEditor.Features.Dialogs;
using TombEditor.Features.Dialogs.ChooseRoom;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Features.Dialogs.FindTextures;
using TombEditor.Features.Dialogs.QuickItemGroup;
using TombEditor.Features.Dialogs.ReplaceObject;
using TombEditor.Features.Dialogs.ResizeRoom;
using TombEditor.Features.Dialogs.RoomProperties;
using TombEditor.Features.Dialogs.Search;
using TombEditor.Features.Dialogs.SelectRoomByTags;
using TombEditor.Features.Dialogs.TextureRemap;
using TombEditor.Features.Dialogs.Trigger;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF;

namespace TombEditor
{
    public static class CommandHandler
    {
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();
        private static List<CommandObj> _commands = new List<CommandObj>();
        public static IEnumerable<CommandObj> Commands => _commands;

        public static CommandObj GetCommand(string name)
        {
            CommandObj? command = _commands.FirstOrDefault(cmd => cmd.Name.Equals(name, StringComparison.InvariantCultureIgnoreCase));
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

            // The window announces every change of the object itself.
            DialogHost.Show(transformViewModel, args.Window);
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
            var table = new InteractiveCommandTable(AddCommand);

            GeneralInteractiveCommands.AddTo(table);

            ViewInteractiveCommands.AddTo(table);

            // The Objects family declares its entries itself; what opens a window of a feature slice comes from here.
            ObjectInteractiveCommands.AddTo(
                table,
                askForTrigger: (args, area, target) => TriggerDialog.Add(args.Editor, args.Editor.SelectedRoom, area, target, args.Window),
                editObject: ObjectWindows.EditSelected,
                editVolume: InteractiveCommandTable.Body<EventSetEditorTool, VolumeInstance>(static (tool, args, volume) => tool.Open(global: false, args.Window, volume)),
                makeItemGroup: QuickItemGroupDialog.Make,
                editObjectTransform: EditObjectTransform);

            // The Geometry family declares its entries itself; the choice of the room that a portal leads to opens a window of a feature slice and comes from here.
            GeometryInteractiveCommands.AddTo(table, choosePortalDestination: PortalDestinationDialog.Choose);

            // The Textures family declares its entries itself; the remap and the search open windows of feature slices and get their bodies from here.
            TexturingInteractiveCommands.AddTo(
                table,
                remapTexture: InteractiveCommandTable.Body<LevelWindows>(static (windows, args) => windows.Show(windows.Create<TextureRemapWindowViewModel>(), args.Window)),
                searchTextures: InteractiveCommandTable.Body<ToolWindows>(static (windows, args) => windows.ShowOrActivate<FindTexturesWindowViewModel>(args.Window)));

            // The Rooms family declares its entries itself; the ones that open a window of a feature slice get their bodies from here.
            RoomInteractiveCommands.AddTo(
                table,
                editAmbientLight: args => AmbientLightEditor.Edit(args.Editor),
                // Surface the existing window if one is already open instead of stacking duplicates.
                applyRoomProperties: InteractiveCommandTable.Body<ToolWindows>(static (windows, args) => windows.ShowOrActivate<RoomPropertiesWindowViewModel>(System.Windows.Application.Current?.MainWindow)),
                cropRoom: args => RoomCropDialog.Crop(args.Editor, args.Editor.SelectedRoom, args.Editor.SelectedSectors.Bounds, args.Window),
                selectRoomsByTags: args => RoomTagsDialog.Select(args.Editor, args.Window));

            LevelFileInteractiveCommands.AddTo(table);

            // The Edit family declares its entries itself; the searches open windows of feature slices and get their bodies from here.
            EditInteractiveCommands.AddTo(
                table,
                search: InteractiveCommandTable.Body<ToolWindows>(static (windows, args) => windows.ShowOrActivate<SearchWindowViewModel>(System.Windows.Application.Current?.MainWindow)),
                editEventSets: InteractiveCommandTable.Body<EventSetEditorTool, bool>(static (tool, args, global) => tool.Open(global, args.Window)),
                replaceObjects: InteractiveCommandTable.Body<ToolWindows>(static (windows, args) => windows.ShowOrActivate<ReplaceObjectWindowViewModel>(args.Window)));

            WindowInteractiveCommands.AddTo(table);

            // The level settings and the editor options open windows of feature slices, so their bodies are given here.
            SettingsInteractiveCommands.AddTo(
                table,
                editLevelSettings: args => DialogHost.Show(new TombEditor.Features.Dialogs.LevelSettings.LevelSettingsWindowViewModel(args.Editor), args.Window),
                editOptions: args => DialogHost.Show(new TombEditor.Features.Dialogs.Options.OptionsWindowViewModel(args.Editor), args.Window));

            LightInteractiveCommands.AddTo(table);

            SectorInteractiveCommands.AddTo(table);

            _commands = _commands.OrderBy(o => o.Type).ToList();
        }
    }
}
