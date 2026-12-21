#nullable enable

using Keys = TombLib.Input.EditorKey;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.Lights;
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

            AddCommand("CancelAnyAction", "Cancel any action", CommandType.General, delegate (CommandArgs args)
            {
                if (args.Editor.Action != null)
                    args.Editor.Action = null;
                else
                {
                    args.Editor.SelectedSectors = SectorSelection.None;
                    args.Editor.SelectedObject = null;
                    args.Editor.SelectedRooms = new[] { args.Editor.SelectedRoom };
                    args.Editor.HighlightedSplit = 0;
                }
            });

            AddCommand("Switch2DMode", "Switch to 2D map", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.Mode = EditorMode.Map2D;
            });

            AddCommand("SwitchGeometryMode", "Switch to Geometry mode", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.Mode = EditorMode.Geometry;
            });

            AddCommand("SwitchFaceEditMode", "Switch to Face Edit mode", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.Mode = EditorMode.FaceEdit;
            });

            AddCommand("SwitchLightingMode", "Switch to Lighting mode", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.Mode = EditorMode.Lighting;
            });

            AddCommand("SwitchObjectPlacementMode", "Switch to Object Placement mode", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.Mode = EditorMode.ObjectPlacement;
            });

            ViewLegacyCommands.AddTo(table);

            // The Objects family declares its entries itself; the transform opens a window of a feature slice and gets its body from here.
            ObjectLegacyCommands.AddTo(table, editObjectTransform: EditObjectTransform);

            AddCommand("AddPortal", "Add portal", CommandType.Geometry, args => GeometryLegacyCommands.AddPortal(args));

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

            AddCommand("RaiseQA1Click", "Raise selected floor or item (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.QA, 1, false, false));
            AddCommand("RaiseQA4Click", "Raise selected floor or item (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.QA, 4, false, false));
            AddCommand("LowerQA1Click", "Lower selected floor or item (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.QA, -1, false, false));
            AddCommand("LowerQA4Click", "Lower selected floor or item (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.QA, -4, false, false));
            AddCommand("RaiseWS1Click", "Raise selected ceiling (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.WS, 1, false, false));
            AddCommand("RaiseWS4Click", "Raise selected ceiling (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.WS, 4, false, false));
            AddCommand("LowerWS1Click", "Lower selected ceiling (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.WS, -1, false, false));
            AddCommand("LowerWS4Click", "Lower selected ceiling (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.WS, -4, false, false));
            AddCommand("RaiseED1Click", "Raise selected floor split (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Floor2, 1, false, false));
            AddCommand("RaiseED4Click", "Raise selected floor split (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Floor2, 4, false, false));
            AddCommand("LowerED1Click", "Lower selected floor split (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Floor2, -1, false, false));
            AddCommand("LowerED4Click", "Lower selected floor split (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Floor2, -4, false, false));
            AddCommand("RaiseRF1Click", "Raise selected ceiling split (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Ceiling2, 1, false, false));
            AddCommand("RaiseRF4Click", "Raise selected ceiling split (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Ceiling2, 4, false, false));
            AddCommand("LowerRF1Click", "Lower selected ceiling split (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Ceiling2, -1, false, false));
            AddCommand("LowerRF4Click", "Lower selected ceiling split (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Ceiling2, -4, false, false));
            AddCommand("RaiseQA1ClickSmooth", "Smoothly raise selected floor (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.QA, 1, true, false));
            AddCommand("RaiseQA4ClickSmooth", "Smoothly raise selected floor (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.QA, 4, true, false));
            AddCommand("LowerQA1ClickSmooth", "Smoothly lower selected floor (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.QA, -1, true, false));
            AddCommand("LowerQA4ClickSmooth", "Smoothly lower selected floor (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.QA, -4, true, false));
            AddCommand("RaiseWS1ClickSmooth", "Smoothly raise selected ceiling (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.WS, 1, true, false));
            AddCommand("RaiseWS4ClickSmooth", "Smoothly raise selected ceiling (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.WS, 4, true, false));
            AddCommand("LowerWS1ClickSmooth", "Smoothly lower selected ceiling (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.WS, -1, true, false));
            AddCommand("LowerWS4ClickSmooth", "Smoothly lower selected ceiling (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.WS, -4, true, false));
            AddCommand("RaiseED1ClickSmooth", "Smoothly raise selected floor split (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Floor2, 1, true, false));
            AddCommand("RaiseED4ClickSmooth", "Smoothly raise selected floor split (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Floor2, 4, true, false));
            AddCommand("LowerED1ClickSmooth", "Smoothly lower selected floor split (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Floor2, -1, true, false));
            AddCommand("LowerED4ClickSmooth", "Smoothly lower selected floor split (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Floor2, -4, true, false));
            AddCommand("RaiseRF1ClickSmooth", "Smoothly raise selected ceiling split (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Ceiling2, 1, true, false));
            AddCommand("RaiseRF4ClickSmooth", "Smoothly raise selected ceiling split (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Ceiling2, 4, true, false));
            AddCommand("LowerRF1ClickSmooth", "Smoothly lower selected ceiling split (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Ceiling2, -1, true, false));
            AddCommand("LowerRF4ClickSmooth", "Smoothly lower selected ceiling split (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.Ceiling2, -4, true, false));
            AddCommand("RaiseYH1Click", "Raise selected floor diagonal step (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.QA, 1, false, true));
            AddCommand("RaiseYH4Click", "Raise selected floor diagonal step (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.QA, 4, false, true));
            AddCommand("LowerYH1Click", "Lower selected floor diagonal step (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.QA, -1, false, true));
            AddCommand("LowerYH4Click", "Lower selected floor diagonal step (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.QA, -4, false, true));
            AddCommand("RaiseUJ1Click", "Raise selected ceiling diagonal step (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.WS, 1, false, true));
            AddCommand("RaiseUJ4Click", "Raise selected ceiling diagonal step (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.WS, 4, false, true));
            AddCommand("LowerUJ1Click", "Lower selected ceiling diagonal step (1 click)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.WS, -1, false, true));
            AddCommand("LowerUJ4Click", "Lower selected ceiling diagonal step (4 clicks)", CommandType.Geometry, args => GeometryLegacyCommands.Raise(args, SectorVerticalPart.WS, -4, false, true));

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

            AddCommand("Redo", "Redo", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.UndoManager.Redo();
            });

            AddCommand("Undo", "Undo", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.UndoManager.Undo();
            });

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

            AddCommand("SmoothRandomFloorUp", "Smooth random floor up", CommandType.Geometry, args => GeometryLegacyCommands.Randomize(args, SectorLayer.Floor, VerticalDirection.Up, false));
            AddCommand("SmoothRandomFloorDown", "Smooth random floor down", CommandType.Geometry, args => GeometryLegacyCommands.Randomize(args, SectorLayer.Floor, VerticalDirection.Down, false));
            AddCommand("SmoothRandomCeilingUp", "Smooth random ceiling up", CommandType.Geometry, args => GeometryLegacyCommands.Randomize(args, SectorLayer.Ceiling, VerticalDirection.Up, false));
            AddCommand("SmoothRandomCeilingDown", "Smooth random ceiling down", CommandType.Geometry, args => GeometryLegacyCommands.Randomize(args, SectorLayer.Ceiling, VerticalDirection.Down, false));
            AddCommand("SharpRandomFloorUp", "Sharp random floor up", CommandType.Geometry, args => GeometryLegacyCommands.Randomize(args, SectorLayer.Floor, VerticalDirection.Up, true));
            AddCommand("SharpRandomFloorDown", "Sharp random floor down", CommandType.Geometry, args => GeometryLegacyCommands.Randomize(args, SectorLayer.Floor, VerticalDirection.Down, true));
            AddCommand("SharpRandomCeilingUp", "Sharp random ceiling up", CommandType.Geometry, args => GeometryLegacyCommands.Randomize(args, SectorLayer.Ceiling, VerticalDirection.Up, true));
            AddCommand("SharpRandomCeilingDown", "Sharp random ceiling down", CommandType.Geometry, args => GeometryLegacyCommands.Randomize(args, SectorLayer.Ceiling, VerticalDirection.Down, true));
            AddCommand("RealignFloorToStepHeight", "Re-align floor to step height", CommandType.Geometry, args => GeometryLegacyCommands.Realign(args, SectorLayer.Floor));
            AddCommand("RealignCeilingToStepHeight", "Re-align ceiling to step height", CommandType.Geometry, args => GeometryLegacyCommands.Realign(args, SectorLayer.Ceiling));
            AddCommand("ConvertFloorToQuads", "Convert floor to quads", CommandType.Geometry, args => GeometryLegacyCommands.ConvertToQuads(args, SectorLayer.Floor));
            AddCommand("ConvertCeilingToQuads", "Convert ceiling to quads", CommandType.Geometry, args => GeometryLegacyCommands.ConvertToQuads(args, SectorLayer.Ceiling));
            AddCommand("SmoothFloor", "Smooth floor", CommandType.Geometry, args => GeometryLegacyCommands.Smooth(args, SectorLayer.Floor));
            AddCommand("SmoothCeiling", "Smooth ceiling", CommandType.Geometry, args => GeometryLegacyCommands.Smooth(args, SectorLayer.Ceiling));
            AddCommand("AverageFloor", "Average floor", CommandType.Geometry, args => GeometryLegacyCommands.Average(args, SectorLayer.Floor));
            AddCommand("AverageCeiling", "Average ceiling", CommandType.Geometry, args => GeometryLegacyCommands.Average(args, SectorLayer.Ceiling));
            AddCommand("FlipFloorSplit", "Flip floor split in selected area", CommandType.Geometry, args => GeometryLegacyCommands.FlipSplit(args, SectorLayer.Floor));
            AddCommand("FlipCeilingSplit", "Flip ceiling split in selected area", CommandType.Geometry, args => GeometryLegacyCommands.FlipSplit(args, SectorLayer.Ceiling));
            AddCommand("DetachFloorHalves", "Detach diagonal floor halves in selected area", CommandType.Geometry, args => GeometryLegacyCommands.DetachHalves(args, SectorLayer.Floor));
            AddCommand("DetachCeilingHalves", "Detach diagonal ceiling halves in selected area", CommandType.Geometry, args => GeometryLegacyCommands.DetachHalves(args, SectorLayer.Ceiling));
            AddCommand("JoinFloorHalves", "Join diagonal floor halves in selected area", CommandType.Geometry, args => GeometryLegacyCommands.JoinHalves(args, SectorLayer.Floor));
            AddCommand("JoinCeilingHalves", "Join diagonal ceiling halves in selected area", CommandType.Geometry, args => GeometryLegacyCommands.JoinHalves(args, SectorLayer.Ceiling));
            AddCommand("GridWallsIn3", "Grid walls in 3", CommandType.Geometry, args => GeometryLegacyCommands.GridWalls(args, false, false));
            AddCommand("GridWallsIn5", "Grid walls in 5", CommandType.Geometry, args => GeometryLegacyCommands.GridWalls(args, true, false));
            AddCommand("GridWallsIn3Squares", "Grid walls in 3 (squares)", CommandType.Geometry, args => GeometryLegacyCommands.GridWalls(args, false, true));
            AddCommand("GridWallsIn5Squares", "Grid walls in 5 (squares)", CommandType.Geometry, args => GeometryLegacyCommands.GridWalls(args, true, true));

            // The level settings and the editor options open windows of feature slices, so their bodies are given here.
            SettingsLegacyCommands.AddTo(
                table,
                editLevelSettings: args => DialogHost.Show(new TombEditor.Features.Dialogs.LevelSettings.LevelSettingsWindowViewModel(args.Editor), args.Window),
                editOptions: args => DialogHost.Show(new TombEditor.Features.Dialogs.Options.OptionsWindowViewModel(args.Editor), args.Window));

            AddCommand("SwitchTool1", "Switch tool 1", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(0);
            });

            AddCommand("SwitchTool2", "Switch tool 2", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(1);
            });

            AddCommand("SwitchTool3", "Switch tool 3", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(2);
            });

            AddCommand("SwitchTool4", "Switch tool 4", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(3);
            });

            AddCommand("SwitchTool5", "Switch tool 5", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(4);
            });

            AddCommand("SwitchTool6", "Switch tool 6", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(5);
            });

            AddCommand("SwitchTool7", "Switch tool 7", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(6);
            });

            AddCommand("SwitchTool8", "Switch tool 8", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(7);
            });

            AddCommand("SwitchTool9", "Switch tool 9", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(8);
            });

            AddCommand("SwitchTool10", "Switch tool 10", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(9);
            });

            AddCommand("SwitchTool11", "Switch tool 11", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(10);
            });

            AddCommand("SwitchTool12", "Switch tool 12", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(11);
            });

            AddCommand("SwitchTool13", "Switch tool 13", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(12);
            });

            AddCommand("SwitchTool14", "Switch tool 14", CommandType.General, delegate (CommandArgs args)
            {
                EditorActions.SwitchToolOrdered(13);
            });

            AddCommand("QuitEditor", "Quit editor", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.Quit();
            });


            AddCommand("SamplePaletteFromTextures", "Sample palette from textures", CommandType.General, delegate (CommandArgs args)
            {
                _ = args.Editor.Settings.SetAsync(Settings.UiStateSettings.PaletteTextureSamplingMode, !args.Editor.Settings.Get(Settings.UiStateSettings.PaletteTextureSamplingMode));
                args.Editor.ConfigurationChange();
            });

            AddCommand("ResetPalette", "Reset palette to defaults", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.RaiseEvent(new Editor.ResetPaletteEvent());
            });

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

            AddCommand("SetFloor", "Set floor", CommandType.Sectors, args => SectorLegacyCommands.SetKind(args, SectorKind.Floor));
            AddCommand("SetCeiling", "Set ceiling", CommandType.Sectors, args => SectorLegacyCommands.SetKind(args, SectorKind.Ceiling));
            AddCommand("SetWall", "Set wall", CommandType.Sectors, args => SectorLegacyCommands.SetKind(args, SectorKind.Wall));
            AddCommand("SetBox", "Set box sector property", CommandType.Sectors, args => SectorLegacyCommands.SetFlag(args, SectorFlag.Box));
            AddCommand("SetDeath", "Set death sector property", CommandType.Sectors, args => SectorLegacyCommands.SetFlag(args, SectorFlag.Death));
            AddCommand("SetMonkeyswing", "Set monkeyswing sector property", CommandType.Sectors, args => SectorLegacyCommands.SetFlag(args, SectorFlag.Monkeyswing));
            AddCommand("SetClimbPositiveZ", "Climb on North sector side", CommandType.Sectors, args => SectorLegacyCommands.SetFlag(args, SectorFlag.ClimbNorth));
            AddCommand("SetClimbPositiveX", "Climb on East sector side", CommandType.Sectors, args => SectorLegacyCommands.SetFlag(args, SectorFlag.ClimbEast));
            AddCommand("SetClimbNegativeZ", "Climb on South sector side", CommandType.Sectors, args => SectorLegacyCommands.SetFlag(args, SectorFlag.ClimbSouth));
            AddCommand("SetClimbNegativeX", "Climb on West sector side", CommandType.Sectors, args => SectorLegacyCommands.SetFlag(args, SectorFlag.ClimbWest));
            AddCommand("SetNotWalkable", "Set non-walkable floor", CommandType.Sectors, args => SectorLegacyCommands.SetFlag(args, SectorFlag.NotWalkable));
            AddCommand("SetDiagonalFloorStep", "Set or rotate diagonal floor step", CommandType.Sectors, args => SectorLegacyCommands.SetDiagonal(args, DiagonalTarget.FloorStep));
            AddCommand("SetDiagonalCeilingStep", "Set or rotate diagonal ceiling step", CommandType.Sectors, args => SectorLegacyCommands.SetDiagonal(args, DiagonalTarget.CeilingStep));
            AddCommand("SetDiagonalWall", "Set or rotate diagonal wall", CommandType.Sectors, args => SectorLegacyCommands.SetDiagonal(args, DiagonalTarget.Wall));
            AddCommand("SetBeetleCheckpoint", "Set beetle checkpoint / minecart right (TR3/TRX)", CommandType.Sectors, args => SectorLegacyCommands.SetFlag(args, SectorFlag.Beetle));
            AddCommand("SetTriggerTriggerer", "Set trigger triggerer / minecart left (TR3/TRX)", CommandType.Sectors, args => SectorLegacyCommands.SetFlag(args, SectorFlag.TriggerTriggerer));
            AddCommand("ToggleForceFloorSolid", "Force solid floor", CommandType.Sectors, args => SectorLegacyCommands.ToggleForceFloorSolid(args));

            AddCommand("FlattenFloor", "Flatten floor", CommandType.Geometry, args => GeometryLegacyCommands.Flatten(args, SectorLayer.Floor));
            AddCommand("FlattenCeiling", "Flatten ceiling", CommandType.Geometry, args => GeometryLegacyCommands.Flatten(args, SectorLayer.Ceiling));
            AddCommand("ResetGeometry", "Reset all geometry", CommandType.Geometry, args => GeometryLegacyCommands.Reset(args));

            AddCommand("ToggleFlyMode", "Toggle fly mode", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.SendMessage("Push WASD keys to move around.\nPush ESC to exit fly mode.", PopupType.Info);
                args.Editor.ToggleFlyMode(!args.Editor.FlyMode);
            });

            AddCommand("InPlaceSearchRooms", "Room in-place search", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.ActivateDefaultControl("RoomOptions");
            });

            AddCommand("InPlaceSearchItems", "Item in-place search", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.ActivateDefaultControl("ItemBrowser");
            });

            AddCommand("InPlaceSearchTextures", "Texture in-place search", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.ActivateDefaultControl("TexturePanel");
            });

            AddCommand("InPlaceSearchImportedGeometry", "Imported geometry in-place search", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.ActivateDefaultControl("ImportedGeometryBrowser");
            });

            AddCommand(CommandPaletteCommand.Name, "Command palette...", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.RequestCommandPalette();
            });

            AddCommand("IncreaseStepHeight", "Increase step height", CommandType.General, delegate (CommandArgs args)
            {
                int previous = args.Editor.Settings.Get(Settings.GeneralSettings.StepHeight);

                _ = args.Editor.Settings.SetAsync(Settings.GeneralSettings.StepHeight, args.Editor.Settings.Get(Settings.GeneralSettings.StepHeight) switch
                {
                    32 => 64,
                    64 => 128,
                    _ => 256
                });

                args.Editor.RaiseEvent(new Editor.StepHeightChangedEvent { Previous = previous, Current = args.Editor.Settings.Get(Settings.GeneralSettings.StepHeight) });
            });

            AddCommand("DecreaseStepHeight", "Decrease step height", CommandType.General, delegate (CommandArgs args)
            {
                int previous = args.Editor.Settings.Get(Settings.GeneralSettings.StepHeight);

                _ = args.Editor.Settings.SetAsync(Settings.GeneralSettings.StepHeight, args.Editor.Settings.Get(Settings.GeneralSettings.StepHeight) switch
                {
                    256 => 128,
                    128 => 64,
                    _ => 32
                });

                args.Editor.RaiseEvent(new Editor.StepHeightChangedEvent { Previous = previous, Current = args.Editor.Settings.Get(Settings.GeneralSettings.StepHeight) });
            });

            AddCommand("HighlightSplit1", "Highlight split 1", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.HighlightedSplit = 1;
            });

            AddCommand("HighlightSplit2", "Highlight split 2", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.HighlightedSplit = 2;
            });

            AddCommand("HighlightSplit3", "Highlight split 3", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.HighlightedSplit = 3;
            });

            AddCommand("HighlightSplit4", "Highlight split 4", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.HighlightedSplit = 4;
            });

            AddCommand("HighlightSplit5", "Highlight split 5", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.HighlightedSplit = 5;
            });

            AddCommand("HighlightSplit6", "Highlight split 6", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.HighlightedSplit = 6;
            });

            AddCommand("HighlightSplit7", "Highlight split 7", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.HighlightedSplit = 7;
            });

            AddCommand("HighlightSplit8", "Highlight split 8", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.HighlightedSplit = 8;
            });

            AddCommand("HighlightSplit9", "Highlight split 9", CommandType.General, delegate (CommandArgs args)
            {
                args.Editor.HighlightedSplit = 9;
            });

            _commands = _commands.OrderBy(o => o.Type).ToList();
        }
    }
}
