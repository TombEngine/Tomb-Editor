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
using TombLib.LevelData.SectorEnums;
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

            AddCommand("SwitchBlendMode", "Switch blending mode", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.CycleBlendMode(args.Editor);
            });

            AddCommand("SetBlendModeNormal", "Set blending mode: Normal", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.SetBlendMode(args.Editor, BlendMode.Normal);
            });

            AddCommand("SetBlendModeAdd", "Set blending mode: Add", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.SetBlendMode(args.Editor, BlendMode.Additive);
            });

            AddCommand("SetBlendModeSubtract", "Set blending mode: Subtract", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.SetBlendMode(args.Editor, BlendMode.Subtract);
            });

            AddCommand("SetBlendModeExclude", "Set blending mode: Exclude", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.SetBlendMode(args.Editor, BlendMode.Exclude);
            });

            AddCommand("SetBlendModeScreen", "Set blending mode: Screen", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.SetBlendMode(args.Editor, BlendMode.Screen);
            });

            AddCommand("SetBlendModeLighten", "Set blending mode: Lighten", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.SetBlendMode(args.Editor, BlendMode.Lighten);
            });

            AddCommand("SetTextureDoubleSided", "Set double-sided attribute", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.ToggleDoubleSided(args.Editor);
            });

            AddCommand("SetTextureInvisible", "Set invisibility attribute", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.SelectInvisible(args.Editor);
            });

            AddCommand("ChangeTextureSelectionTileSize", "Change texture selection tile size", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.ChangeTileSelectionSize(args.Editor);
            });

            // The Rooms family declares its entries itself; the two that open a window of a feature slice get their bodies from here.
            RoomLegacyCommands.AddTo(
                table,
                editAmbientLight: args => AmbientLightEditor.Edit(args.Editor),
                // Surface the existing window if one is already open instead of stacking duplicates.
                applyRoomProperties: args => DialogHost.Current.ShowOrActivateTool(() => new TombEditor.Features.Dialogs.RoomProperties.RoomPropertiesWindowViewModel(), System.Windows.Application.Current.MainWindow));

            AddCommand("RotateTexture", "Rotate selected texture", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.RotateSelected(args.Editor);
            });

            AddCommand("MirrorTexture", "Mirror selected texture", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.MirrorSelected(args.Editor);
            });

            LevelFileLegacyCommands.AddTo(table);

            // The Edit family declares its entries itself; the search opens a window of a feature slice and gets its body from here.
            EditLegacyCommands.AddTo(
                table,
                search: args => DialogHost.Current.ShowOrActivateTool(() => new TombEditor.Features.Dialogs.Search.SearchWindowViewModel(args.Editor), System.Windows.Application.Current.MainWindow));

            WindowLegacyCommands.AddTo(table);

            AddCommand("AddTexture", "Add texture...", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.Add(args.Editor, args.Window);
            });

            AddCommand("RemoveTextures", "Remove all textures", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.RemoveAll(args.Editor, args.Window);
            });

            AddCommand("UnloadTextures", "Unload all textures", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.UnloadAll(args.Editor, args.Window);
            });

            AddCommand("ReloadTextures", "Reload all textures", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.ReloadAll(args.Editor);
            });

            AddCommand("ConvertTexturesToPNG", "Convert all textures to PNG", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.ConvertAllToPng(args.Editor, args.Window);
            });

            AddCommand("RemapTexture", "Remap texture...", CommandType.Textures, delegate (CommandArgs args)
            {
                {
                    var vm = new TombEditor.Features.Dialogs.TextureRemap.TextureRemapWindowViewModel(args.Editor);
                    DialogHost.Show(vm, args.Window);
                }
            });

            AddCommand("SearchTextures", "Search textures...", CommandType.Textures, delegate (CommandArgs args)
            {
                DialogHost.Current.ShowOrActivateTool(() => new TombEditor.Features.Dialogs.FindTextures.FindTexturesWindowViewModel(args.Editor), args.Window);
            });

            AddCommand("TextureFloor", "Texture floor", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.TextureSelection(args.Editor, SectorFaceType.Floor);
            });

            AddCommand("TextureCeiling", "Texture ceiling", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.TextureSelection(args.Editor, SectorFaceType.Ceiling);
            });

            AddCommand("TextureWalls", "Texture walls", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.TextureSelection(args.Editor, SectorFaceType.Wall);
            });

            AddCommand("ClearAllTexturesInRoom", "Clear all textures in room", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.ClearSelection(args.Editor);
            });

            AddCommand("ClearAllTexturesInLevel", "Clear all textures in level", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.ClearLevel(args.Editor);
            });

            AddCommand("EditAnimationRanges", "Edit animation ranges...", CommandType.Textures, delegate (CommandArgs args)
            {
                TexturingLegacyCommands.EditAnimationRanges(args.Editor);
            });

            // The level settings and the editor options open windows of feature slices, so their bodies are given here.
            SettingsLegacyCommands.AddTo(
                table,
                editLevelSettings: args => DialogHost.Show(new TombEditor.Features.Dialogs.LevelSettings.LevelSettingsWindowViewModel(args.Editor), args.Window),
                editOptions: args => DialogHost.Show(new TombEditor.Features.Dialogs.Options.OptionsWindowViewModel(args.Editor), args.Window));

            AddCommand("ToggleNoOpacity", "Toggle no opacity", CommandType.Textures, delegate (CommandArgs args)
            {
                EditorActions.SetPortalOpacity(PortalOpacity.None, args.Window);
            });

            AddCommand("ToggleOpacity", "Textured and solid ('Toggle Opacity 1')", CommandType.Textures, delegate (CommandArgs args)
            {
                EditorActions.SetPortalOpacity(PortalOpacity.SolidFaces, args.Window);
            });

            AddCommand("ToggleOpacity2", "Textured and traversable ('Toggle Opacity 2')", CommandType.Textures, delegate (CommandArgs args)
            {
                EditorActions.SetPortalOpacity(PortalOpacity.TraversableFaces, args.Window);
            });

            LightLegacyCommands.AddTo(table);

            SectorLegacyCommands.AddTo(table);

            _commands = _commands.OrderBy(o => o.Type).ToList();
        }
    }
}
