#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Theming.Wpf;
using TombLib.Utils;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF;
using TombLib.WPF.Controls.FileTypes;
using TombLib.WPF.Controls.Rendering;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;
using WpfColor = System.Windows.Media.Color;

namespace TombEditor.Features.Dialogs.Options
{
    /// <summary>
    /// The dialog is data-driven: a schema of
    /// tabs -> groups -> <see cref="OptionItem"/>s is rendered by the view, and values are read from /
    /// written to the settings of the editor (<see cref="OptionItem.Setting"/>). A color of the view (<see cref="ThemeSettings.ViewColors"/>) is stored as text and
    /// shown as a color.
    /// </summary>
    public partial class OptionsWindowViewModel : DialogViewModel, IDisposable
    {
        // The field of the color scheme that each color of the view fills, which a preset is read from.
        private static readonly Dictionary<SettingDescriptor, string> s_viewColorFields = ThemeSettings.ViewColors.ToDictionary(static color => (SettingDescriptor)color.Descriptor, static color => color.FieldName);

        private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

        private bool _isApplyingPreset;

        private readonly Editor _editor;
        private readonly ISettings _settings;
        private readonly IColorPickerService _colorPickerService;
        private readonly ILocalizationService _localizationService;

        public ObservableCollection<OptionTab> Tabs { get; } = new();

        /// <summary>Gets the settings that the window shows and writes, which keep the place of the window too.</summary>
        internal ISettings Settings => _settings;

        /// <summary>Gets the theme picker of the "User interface" tab: selecting a theme previews it, OK and Apply store it, Cancel and closing show the stored one again.</summary>
        public ThemePickerViewModel ThemePicker { get; }

        /// <summary>Gets the page of the "File types" tab: the program that opens each file type of the suite, and the action that gives them to this copy at once.</summary>
        public FileTypesViewModel FileTypes { get; }

        /// <summary>
        /// Gets the page of the "Agents" tab: the switch, the mode and Advanced of Tomb Editor, which Apply and OK write to the agent settings of the suite, or
        /// <see langword="null"/> when the program runs no agent bridge (the tab is left out).
        /// </summary>
        public AgentToolOptionsViewModel? Agents { get; }

        [ObservableProperty] private OptionTab? _selectedTab;
        [ObservableProperty] private string _searchText = string.Empty;

        public OptionsWindowViewModel(
            Editor editor,
            IColorPickerService? colorPickerService = null,
            ILocalizationService? localizationService = null,
            AppThemeService? themes = null,
            IFileTypesService? fileTypes = null,
            AgentToolOptionsViewModel? agents = null)
        {
            _editor = editor;
            _settings = editor.Settings;
            _colorPickerService = ServiceLocator.ResolveService(colorPickerService);

            _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

            // The service keeps the keys of the view model that asked last, so the picker gets a service of its own.
            ThemePicker = new ThemePickerViewModel(ServiceLocator.ResolveService(themes), ServiceLocator.GetService<ILocalizationService>() ?? new LocalizationService());
            FileTypes = new FileTypesViewModel(fileTypes ?? new SuiteFileTypesService(), ServiceLocator.GetService<ILocalizationService>() ?? new LocalizationService());
            Agents = agents ?? CreateAgentsFromServices();

            BuildSchema();
            ReadSettingsIntoItems(_settings.GetValue);
            SelectedTab = Tabs.FirstOrDefault();

            _editor.EditorEventRaised += OnEditorEventRaised;
        }

        /// <summary>Stops listening for configuration changes made elsewhere while the dialog is open, and shows the stored theme again when the window closes without a commit.</summary>
        public void Dispose()
        {
            _editor.EditorEventRaised -= OnEditorEventRaised;

            ThemePicker.Revert();
            ThemePicker.Dispose();
        }

        // Keeps the displayed values in sync when the settings change from outside (Apply, other windows).
        private void OnEditorEventRaised(IEditorEvent editorEvent)
        {
            if (editorEvent is Editor.ConfigurationChangedEvent)
                ReadSettingsIntoItems(_settings.GetValue);
        }

        // Commands.

        [RelayCommand]
        private async Task ApplyAsync()
            => await CommitAsync();

        [RelayCommand]
        private async Task OkAsync()
        {
            await CommitAsync();
            RequestClose(true);
        }

        [RelayCommand]
        private void Cancel()
        {
            ThemePicker.Revert();
            RequestClose(false);
        }

        // The theme is stored first (through the store of the application), then the other options are written.
        private async Task CommitAsync()
        {
            await ThemePicker.CommitAsync();
            SettingsCommitResult commit = await SettingsCommit.WriteAsync(_settings, CollectValues());

            _editor.ConfigurationChange();

            // The agent settings live in the file of the suite. The user is told why a write of the settings or of the agents failed.
            string[] failures = [.. new[] { ReportCommit(commit), Agents?.Apply() }.OfType<string>()];

            if (failures.Length > 0)
                ServiceLocator.GetService<IMessageService>()?.ShowError(string.Join(Environment.NewLine, failures), "Tomb Editor");
        }

        // The page of the agents follows the bridge that the program runs; a window that is made without the services of the program (a test) has no such page.
        private static AgentToolOptionsViewModel? CreateAgentsFromServices()
        {
            if (ServiceLocator.GetService<AgentToolController>() is not { } controller)
                return null;

            // The service keeps the keys of the view model that asked last, so the page gets a service of its own.
            return new AgentToolOptionsViewModel(controller.Settings, controller.Tool, controller.Permissions, new LocalizationService(), ServiceLocator.GetService<AgentBridgeUserRequest>());
        }

        [RelayCommand]
        private void PickColor(OptionItem item)
        {
            var current = item.Value is WpfColor c ? c : WpfColor.FromRgb(0, 0, 0);

            Vector3? picked = _colorPickerService.PickColor(current.ToFloat3Color());
            if (picked.HasValue)
                item.Value = picked.Value.ToWPFColor();
        }

        [RelayCommand]
        private void PageDefaults()
        {
            if (SelectedTab is null)
                return;

            if (SelectedTab.AllItems.Any(i => i.Kind == OptionKind.ThemePicker))
                ThemePicker.SelectDefault();

            if (SelectedTab.AllItems.Any(i => i.Kind == OptionKind.Agents))
                Agents?.ResetToDefaults();

            ReadSettingsIntoItems(static descriptor => descriptor.DefaultValue, SelectedTab);
        }

        // A value that the commit did not write is logged; a write of the settings that failed is logged and returned, so the user is told.
        private static string? ReportCommit(SettingsCommitResult commit)
        {
            foreach (string skipped in commit.Skipped)
                s_logger.Warn("An option was not saved: {0}", skipped);

            if (commit.Result.Succeeded)
                return null;

            s_logger.Warn("The options were not saved ({0}): {1}", commit.Result.Outcome, commit.Result.Reason);

            return "The options could not be saved: " + commit.Result.Reason;
        }

        // The value of an option, in the type the options have always had: a color of the view is a Vector4, every other value is the value of its setting.
        private static object? GetOption(SettingDescriptor setting, Func<SettingDescriptor, object?> read)
        {
            object? value = read(setting);

            if (!s_viewColorFields.ContainsKey(setting))
                return value;

            return ColorText.TryParse(value as string, out Vector4 color) || ColorText.TryParse(setting.DefaultValue as string, out color) ? color : Vector4.Zero;
        }

        private void ReadSettingsIntoItems(Func<SettingDescriptor, object?> read, OptionTab? onlyTab = null)
        {
            var items = (onlyTab?.AllItems ?? Tabs.SelectMany(t => t.AllItems));

            foreach (var item in items)
            {
                if (item.Setting is not { } setting)
                    continue;

                switch (GetOption(setting, read))
                {
                    case bool b:
                        item.Value = b;
                        break;
                    case string backend when setting == ViewportSettings.Backend:
                        item.Value = ViewportDevice.ResolvePreference(backend);
                        break;
                    case string s:
                        item.Value = s;
                        break;
                    case TRVersion.Game game:
                        item.Value = game;
                        break;
                    case Map2DColors map2DColors:
                        item.Value = ItemAt(item, (int)map2DColors);
                        break;
                    case int i:
                        item.Value = item.Kind == OptionKind.Combo ? ItemAt(item, i) : (object)(double)i;
                        break;
                    case float f:
                        item.Value = (double)f;
                        break;
                    case Vector4 v:
                        item.Value = v.ToWPFColor();
                        break;
                }
            }
        }

        private List<SettingValue> CollectValues()
        {
            var values = new List<SettingValue>();

            foreach (var item in Tabs.SelectMany(t => t.AllItems))
            {
                if (item.Setting is not { } setting)
                    continue;

                object? value = GetOption(setting, _settings.GetValue) switch
                {
                    bool when item.Value is bool b => b,
                    string when item.Value is string s => s,
                    TRVersion.Game when item.Value is TRVersion.Game game => game,
                    Map2DColors => (Map2DColors)IndexOf(item, item.Value),
                    int when item.Kind == OptionKind.Combo => IndexOf(item, item.Value),
                    int when item.Value is double d => (int)d,
                    float when item.Value is double d => (float)d,
                    Vector4 original when item.Value is WpfColor color => ColorText.Format(new Vector4(color.R / 255.0f, color.G / 255.0f, color.B / 255.0f, original.W)),
                    _ => null
                };

                if (value != null)
                    values.Add(new SettingValue(setting, value));
            }

            return values;
        }

        // Color scheme presets.

        private void ApplyColorSchemePreset(string presetName)
        {
            var presetField = typeof(ColorScheme).GetField(presetName, BindingFlags.Public | BindingFlags.Static);
            if (presetField is null || presetField.FieldType != typeof(ColorScheme) || presetField.GetValue(null) is not ColorScheme preset)
                return;

            _isApplyingPreset = true;

            foreach (var item in Tabs.SelectMany(t => t.AllItems))
            {
                if (item.Setting is { } setting && s_viewColorFields.TryGetValue(setting, out string? fieldName))
                    item.Value = ColorSchemeFields.Get(preset, fieldName).ToWPFColor();
            }

            _isApplyingPreset = false;
        }

        // Search filtering.

        partial void OnSearchTextChanged(string value) => ApplyFilter();

        private void ApplyFilter()
        {
            string query = SearchText.Trim();

            foreach (var tab in Tabs)
            {
                bool anyTab = false;
                foreach (var group in tab.Groups)
                {
                    bool anyGroup = false;
                    foreach (var item in group.Items)
                    {
                        bool match = item.MatchesQuery(query);
                        item.IsVisible = match;
                        anyGroup |= match;
                    }
                    group.IsVisible = anyGroup;
                    anyTab |= anyGroup;
                }
                tab.IsVisible = anyTab;
            }
        }

        private static object? ItemAt(OptionItem item, int index)
            => item.Items != null && index >= 0 && index < item.Items.Count ? item.Items[index] : null;

        private static int IndexOf(OptionItem item, object? value)
        {
            if (item.Items == null || value == null)
                return 0;
            int index = item.Items.ToList().IndexOf(value);
            return index < 0 ? 0 : index;
        }

        // Schema.

        private void BuildSchema()
        {
            var gameVersions = TRVersion.AllVersions.Cast<object>().ToList();
            var fonts = System.Drawing.FontFamily.Families.Select(f => (object)f.Name).ToList();
            var objectQuality = new List<object> { _localizationService["ComboHigh"], _localizationService["ComboMedium"], _localizationService["ComboLow"] };
            var globalEvents = Event.GlobalEventTypes.Select(e => (object)e.ToString().SplitCamelcase()).ToList();
            var volumeEvents = Event.VolumeEventTypes.Select(e => (object)e.ToString().SplitCamelcase()).ToList();
            // In the order of the values of Map2DColors.
            var map2DColors = new List<object> { _localizationService["ComboMap2DMatchTheme"], _localizationService["ComboMap2DClassic"] };
            var eventMode = new List<object> { _localizationService["ComboLevelScriptFunctions"], _localizationService["ComboNodeEditor"] };

            var presetNames = GetColorSchemePresetNames();

            // General
            Tabs.Add(Tab(Loc("Tab_General"),
                Group(Loc("Group_Autosave"),
                    Bool("Opt_AutoSave_Enable", GeneralSettings.AutoSaveEnabled),
                    Num("Opt_AutoSave_TimeInSeconds", GeneralSettings.AutoSaveIntervalSeconds, 0, 10000),
                    Text("Opt_AutoSave_DateTimeFormat", GeneralSettings.AutoSaveDateTimeFormat),
                    Bool("Opt_AutoSave_NamePutDateFirst", GeneralSettings.AutoSaveNamePutDateFirst),
                    BoolWithNumber("Opt_AutoSave_CleanupEnable", GeneralSettings.AutoSaveCleanupEnabled, GeneralSettings.AutoSaveCleanupMaxCount)),
                Group(Loc("Group_System"),
                    Bool("Opt_Editor_AllowMultipleInstances", GeneralSettings.AllowMultipleInstances),
                    Bool("Opt_Editor_OpenLastProjectOnStartup", GeneralSettings.OpenLastProjectOnStartup),
                    Bool("Opt_Editor_ReloadFilesAutomaticallyWhenChanged", GeneralSettings.ReloadFilesAutomaticallyWhenChanged),
                    Num("Opt_Editor_UndoDepth", GeneralSettings.UndoDepth, 1, 1000)),
                Group(Loc("Group_Defaults"),
                    Combo("Opt_Editor_DefaultProjectGameVersion", GeneralSettings.DefaultGameVersion, gameVersions),
                    Num("Opt_Editor_DefaultNewRoomSize", GeneralSettings.DefaultNewRoomSize, 3, 32),
                    Bool("Opt_Editor_GridNewRoom", GeneralSettings.GridNewRoom),
                    Bool("Opt_Editor_RespectFlybyPatchOnPrjImport", GeneralSettings.RespectFlybyPatchOnPrjImport),
                    Bool("Opt_Editor_UseHalfPixelCorrectionOnPrjImport", GeneralSettings.UseHalfPixelCorrectionOnPrjImport)),
                Group(Loc("Group_Misc"),
                    Bool("Opt_Log_WriteToFile", GeneralSettings.LogWriteToFile),
                    Num("Opt_Log_ArchiveN", GeneralSettings.LogArchiveCount),
                    Bool("Opt_Editor_EnableStepHeightControlsForUnsupportedEngines", GeneralSettings.EnableStepHeightControlsForUnsupportedEngines))));

            // User interface
            Tabs.Add(Tab(Loc("Tab_UserInterface"),
                Group(Loc("Group_Theme"),
                    ThemePickerRow("Opt_ColorTheme")),
                Group(Loc("Group_General"),
                    Bool("Opt_UI_WarnBeforeDeletingObjects", InterfaceSettings.WarnBeforeDeletingObjects),
                    Bool("Opt_UI_OnlyShowSmallMessageWhenRoomIsLocked", InterfaceSettings.OnlyShowSmallMessageWhenRoomIsLocked),
                    Bool("Opt_UI_DiscardSelectionOnModeSwitch", InterfaceSettings.DiscardSelectionOnModeSwitch),
                    Bool("Opt_UI_AutoSwitchSectorColoringInfo", InterfaceSettings.AutoSwitchSectorColoringInfo),
                    Bool("Opt_UI_ProbeAttributesThroughPortals", InterfaceSettings.ProbeAttributesThroughPortals),
                    Bool("Opt_UI_SetAttributesAtOnce", InterfaceSettings.SetAttributesAtOnce),
                    Bool("Opt_UI_AutoFillTriggerTypesForSwitchAndKey", InterfaceSettings.AutoFillTriggerTypesForSwitchAndKey),
                    Bool("Opt_UI_AutoSwitchRoomToOutsideOnAppliedInvisibleTexture", InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture),
                    Bool("Opt_UI_GenerateRoomDescriptions", InterfaceSettings.GenerateRoomDescriptions),
                    Bool("Opt_Palette_PickColorFromSelectedObject", InterfaceSettings.PickColorFromSelectedObject))));

            // View colors: the color scheme of the 3D view, the 2D map and the sector grid, which no theme changes. A tab of its own, so its page defaults leave the theme alone.
            Tabs.Add(Tab(Loc("Tab_ViewColors"),
                Group(Loc("Group_ColorScheme"),
                    Preset("Opt_ColorSchemePreset", presetNames),
                    Color("Opt_ColorSelection", ThemeSettings.Selection),
                    Color("Opt_Color3DBackground", ThemeSettings.Background3D),
                    Combo("Opt_Map2DColors", ThemeSettings.Map2D, map2DColors),
                    Color("Opt_Color2DBackground", ThemeSettings.Background2D),
                    Color("Opt_ColorFlipRoom", ThemeSettings.FlipRoom),
                    Color("Opt_ColorPortal", ThemeSettings.Portal),
                    Color("Opt_ColorPortalEffect", ThemeSettings.PortalEffect),
                    Color("Opt_ColorPortalFace", ThemeSettings.PortalFace),
                    Color("Opt_ColorFloor", ThemeSettings.Floor),
                    Color("Opt_ColorBorderWall", ThemeSettings.BorderWall),
                    Color("Opt_ColorWall", ThemeSettings.Wall),
                    Color("Opt_ColorWallLower", ThemeSettings.WallLower),
                    Color("Opt_ColorWallUpper", ThemeSettings.WallUpper),
                    Color("Opt_ColorTrigger", ThemeSettings.Trigger),
                    Color("Opt_ColorMonkey", ThemeSettings.Monkey),
                    Color("Opt_ColorClimb", ThemeSettings.Climb),
                    Color("Opt_ColorBox", ThemeSettings.Box),
                    Color("Opt_ColorDeath", ThemeSettings.Death),
                    Color("Opt_ColorNotWalkable", ThemeSettings.NotWalkable),
                    Color("Opt_ColorBeetle", ThemeSettings.Beetle),
                    Color("Opt_ColorTriggerTriggerer", ThemeSettings.TriggerTriggerer),
                    Color("Opt_ColorForceSolidFloor", ThemeSettings.ForceSolidFloor),
                    Color("Opt_ColorIllegalSlope", ThemeSettings.IllegalSlope),
                    Color("Opt_ColorSeamCrack", ThemeSettings.SeamCrack),
                    Color("Opt_ColorSlideDirection", ThemeSettings.SlideDirection),
                    Color("Opt_Color2DRoomsAbove", ThemeSettings.RoomsAbove2D),
                    Color("Opt_Color2DRoomsBelow", ThemeSettings.RoomsBelow2D),
                    Color("Opt_Color2DRoomsMoved", ThemeSettings.RoomsMoved2D))));

            // 3D window
            Tabs.Add(Tab(Loc("Tab_3DWindow"),
                Group(Loc("Group_Rendering"),
                    Combo("Opt_Rendering3D_Backend", ViewportSettings.Backend, ViewportDevice.Options),
                    Bool("Opt_Rendering3D_Antialias", ViewportSettings.Antialias),
                    Bool("Opt_Rendering3D_HighQualityLightPreview", ViewportSettings.HighQualityLightPreview),
                    Bool("Opt_Rendering3D_AllowTexturingInLightingMode", ViewportSettings.AllowTexturingInLightingMode),
                    Bool("Opt_Rendering3D_AlwaysShowCurrentRoomBounds", ViewportSettings.AlwaysShowCurrentRoomBounds),
                    Bool("Opt_Rendering3D_SelectObjectsInAnyRoom", ViewportSettings.SelectObjectsInAnyRoom),
                    Bool("Opt_Rendering3D_AutoswitchCurrentRoom", ViewportSettings.AutoswitchCurrentRoom),
                    Bool("Opt_Rendering3D_SelectSplitSectorHalves", ViewportSettings.SelectSplitSectorHalves),
                    Bool("Opt_Editor_RaiseConnectedDiagonalHalves", ViewportSettings.RaiseConnectedDiagonalHalves),
                    Bool("Opt_Rendering3D_AutoBookmarkSelectedObject", ViewportSettings.AutoBookmarkSelectedObject),
                    Bool("Opt_Rendering3D_UseRoomEditorDirections", ViewportSettings.UseRoomEditorDirections),
                    Bool("Opt_Rendering3D_UseSpritesForServiceObjects", ViewportSettings.UseSpritesForServiceObjects),
                    Bool("Opt_Rendering3D_ShowFPS", ViewportSettings.ShowFps),
                    Bool("Opt_Rendering3D_ResetCameraOnRoomSwitch", ViewportSettings.ResetCameraOnRoomSwitch),
                    Bool("Opt_Rendering3D_AnimateGhostBlockUnfolding", ViewportSettings.AnimateGhostBlockUnfolding),
                    BoolRow("Opt_Rendering3D_AnimateCameraOn",
                        ("Opt_Rendering3D_AnimateCameraOnDoubleClickRoomSwitch", ViewportSettings.AnimateCameraOnDoubleClickRoomSwitch),
                        ("Opt_Rendering3D_AnimateCameraOnRelocation", ViewportSettings.AnimateCameraOnRelocation),
                        ("Opt_Rendering3D_AnimateCameraOnReset", ViewportSettings.AnimateCameraOnReset)),
                    Num("Opt_Rendering3D_FieldOfView", ViewportSettings.FieldOfView, 10, 179),
                    Num("Opt_Rendering3D_DrawRoomsMaxDepth", ViewportSettings.DrawRoomsMaxDepth),
                    Num("Opt_Rendering3D_LineWidth", ViewportSettings.LineWidth),
                    Combo("Opt_Rendering3D_ObjectQuality", ViewportSettings.ObjectQuality, objectQuality),
                    Bool("Opt_Rendering3D_SafeMode", ViewportSettings.SafeMode)),
                Group(Loc("Group_Text"),
                    ComboWithBool("Opt_Rendering3D_FontName", ViewportSettings.FontName, fonts, "Opt_Rendering3D_FontIsBold", ViewportSettings.FontIsBold),
                    Num("Opt_Rendering3D_FontSize", ViewportSettings.FontSize, 0, 1000, 1, 2),
                    Bool("Opt_Rendering3D_DrawFontOverlays", ViewportSettings.DrawFontOverlays))));

            // 3D controls
            Tabs.Add(Tab(Loc("Tab_3DControls"),
                Group(Loc("Group_KeyboardControls"),
                    Num("Opt_Rendering3D_NavigationSpeedKeyZoom", ViewportSettings.NavigationSpeedKeyZoom, 0, 10000),
                    Num("Opt_Rendering3D_NavigationSpeedKeyRotate", ViewportSettings.NavigationSpeedKeyRotate, 0, 10, 0.1, 2)),
                Group(Loc("Group_MouseControls"),
                    Num("Opt_Rendering3D_NavigationSpeedMouseWheelZoom", ViewportSettings.NavigationSpeedMouseWheelZoom),
                    Num("Opt_Rendering3D_NavigationSpeedMouseZoom", ViewportSettings.NavigationSpeedMouseZoom, 0, 500000),
                    Num("Opt_Rendering3D_NavigationSpeedMouseTranslate", ViewportSettings.NavigationSpeedMouseTranslate, 0, 500000),
                    Num("Opt_Rendering3D_NavigationSpeedMouseRotate", ViewportSettings.NavigationSpeedMouseRotate),
                    Num("Opt_Rendering3D_DragMouseSensitivity", ViewportSettings.DragMouseSensitivity, 0, 1, 0.01, 2),
                    Bool("Opt_Rendering3D_InvertMouseZoom", ViewportSettings.InvertMouseZoom),
                    Bool("Opt_Rendering3D_CursorWarping", ViewportSettings.CursorWarping)),
                Group(Loc("Group_Other"),
                    Num("Opt_Rendering3D_FlyModeMoveSpeed", ViewportSettings.FlyModeMoveSpeed),
                    Bool("Opt_Rendering3D_ShowFlyModeCrosshair", ViewportSettings.ShowFlyModeCrosshair))));

            // Gizmo
            Tabs.Add(Tab(Loc("Tab_Gizmo"),
                Group(string.Empty,
                    Num("Opt_Gizmo_Size", GizmoSettings.Size, 0, 10000),
                    Num("Opt_Gizmo_TranslationConeSize", GizmoSettings.TranslationConeSize, 0, 1000),
                    Num("Opt_Gizmo_CenterCubeSize", GizmoSettings.CenterCubeSize, 0, 1000),
                    Num("Opt_Gizmo_ScaleCubeSize", GizmoSettings.ScaleCubeSize, 0, 1000),
                    Num("Opt_Gizmo_LineThickness", GizmoSettings.LineThickness, 0, 1000))));

            // Item browser
            Tabs.Add(Tab(Loc("Tab_ItemBrowser"),
                Group(string.Empty,
                    Num("Opt_RenderingItem_NavigationSpeedMouseWheelZoom", ItemPreviewSettings.NavigationSpeedMouseWheelZoom),
                    Num("Opt_RenderingItem_NavigationSpeedMouseZoom", ItemPreviewSettings.NavigationSpeedMouseZoom, 0, 2000),
                    Num("Opt_RenderingItem_NavigationSpeedMouseTranslate", ItemPreviewSettings.NavigationSpeedMouseTranslate, 0, 2000),
                    Num("Opt_RenderingItem_NavigationSpeedMouseRotate", ItemPreviewSettings.NavigationSpeedMouseRotate),
                    Num("Opt_RenderingItem_FieldOfView", ItemPreviewSettings.FieldOfView, 10, 179),
                    Bool("Opt_RenderingItem_Antialias", ItemPreviewSettings.Antialias),
                    Bool("Opt_RenderingItem_HideInternalObjects", ItemPreviewSettings.HideInternalObjects),
                    Bool("Opt_RenderingItem_ShowMultipleWadsPrompt", ItemPreviewSettings.ShowMultipleWadsPrompt),
                    Bool("Opt_RenderingItem_Animate", ItemPreviewSettings.Animate))));

            // 2D window
            Tabs.Add(Tab(Loc("Tab_2DWindow"),
                Group(string.Empty,
                    Num("Opt_Map2D_NavigationMinZoom", Map2DSettings.NavigationMinZoom, 0.01, 1_000_000, 0.05, 2),
                    Num("Opt_Map2D_NavigationMaxZoom", Map2DSettings.NavigationMaxZoom, 0, 5000),
                    Num("Opt_Map2D_NavigationSpeedMouseWheelZoom", Map2DSettings.NavigationSpeedMouseWheelZoom, 0.001, 1, 0.001, 4),
                    Num("Opt_Map2D_NavigationSpeedMouseZoom", Map2DSettings.NavigationSpeedMouseZoom, 0, 1_000_000, 0.5, 2),
                    Num("Opt_Map2D_NavigationSpeedKeyZoom", Map2DSettings.NavigationSpeedKeyZoom, 0.01, 10, 0.05, 2),
                    Num("Opt_Map2D_NavigationSpeedKeyMove", Map2DSettings.NavigationSpeedKeyMove, 0, 500))));

            // Texture map
            Tabs.Add(Tab(Loc("Tab_TextureMap"),
                Group(string.Empty,
                    Num("Opt_TextureMap_NavigationMinZoom", TextureMapSettings.NavigationMinZoom, 0.01, 1_000_000, 0.05, 2),
                    Num("Opt_TextureMap_NavigationMaxZoom", TextureMapSettings.NavigationMaxZoom, 0, 5000),
                    Num("Opt_TextureMap_NavigationSpeedMouseWheelZoom", TextureMapSettings.NavigationSpeedMouseWheelZoom, 0, 1_000_000, 0.0005, 4),
                    Num("Opt_TextureMap_NavigationSpeedMouseZoom", TextureMapSettings.NavigationSpeedMouseZoom, 0, 1_000_000, 0.5, 2),
                    Num("Opt_TextureMap_NavigationSpeedKeyZoom", TextureMapSettings.NavigationSpeedKeyZoom, 0, 1_000_000, 0.05, 2),
                    Num("Opt_TextureMap_NavigationSpeedKeyMove", TextureMapSettings.NavigationSpeedKeyMove, 0, 500),
                    Bool("Opt_TextureMap_DrawSelectionDirectionIndicators", TextureMapSettings.DrawSelectionDirectionIndicators),
                    Bool("Opt_TextureMap_MouseWheelMovesTheTextureInsteadOfZooming", TextureMapSettings.MouseWheelMovesTheTextureInsteadOfZooming),
                    Bool("Opt_TextureMap_PickTextureWithoutAttributes", TextureMapSettings.PickTextureWithoutAttributes),
                    Bool("Opt_TextureMap_ResetAttributesOnNewSelection", TextureMapSettings.ResetAttributesOnNewSelection),
                    Bool("Opt_TextureMap_WarnAboutIncorrectAttributes", TextureMapSettings.WarnAboutIncorrectAttributes))));

            // Node editor
            Tabs.Add(Tab(Loc("Tab_NodeEditor"),
                Group(string.Empty,
                    Num("Opt_NodeEditor_Size", NodeEditorSettings.Size, 1, 1024, 0.05, 0),
                    Num("Opt_NodeEditor_GridStep", NodeEditorSettings.GridStep, 1, 64, 0.0005, 0),
                    Num("Opt_NodeEditor_DefaultNodeWidth", NodeEditorSettings.DefaultNodeWidth, 128, 1024),
                    Combo("Opt_NodeEditor_DefaultEventMode", NodeEditorSettings.DefaultEventMode, eventMode),
                    Combo("Opt_NodeEditor_DefaultEventToEdit", NodeEditorSettings.DefaultEventToEdit, volumeEvents),
                    Combo("Opt_NodeEditor_DefaultGlobalEventToEdit", NodeEditorSettings.DefaultGlobalEventToEdit, globalEvents),
                    Bool("Opt_NodeEditor_LinksAsRopes", NodeEditorSettings.LinksAsRopes),
                    Bool("Opt_NodeEditor_ShowGrips", NodeEditorSettings.ShowGrips))));

            // File types: the program that opens each file type of the suite. The action of the page registers this copy at once, so no setting backs it.
            Tabs.Add(Tab(Loc("Tab_FileTypes"),
                Group(string.Empty,
                    FileTypesRow("Opt_FileTypes"))));

            // Agents: the switch, the mode and Advanced of Tomb Editor in the agent settings of the suite, which the other tools and TombIDE share.
            if (Agents is not null)
            {
                Tabs.Add(Tab(Loc("Tab_Agents"),
                    Group(Loc("Group_Agents"),
                        new OptionItem { Kind = OptionKind.Agents, Label = Loc("Opt_Agents") })));
            }

            // Apply the preset as soon as one is picked (the view binds the combo's SelectedItem to Value).
            foreach (var item in Tabs.SelectMany(t => t.AllItems).Where(i => i.Kind == OptionKind.ColorSchemePreset))
                item.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(OptionItem.Value) && item.Value is string presetName)
                        ApplyColorSchemePreset(presetName);
                };

            // Changing any color by hand means the colors no longer match the picked preset.
            foreach (var item in Tabs.SelectMany(t => t.AllItems).Where(i => i.Kind == OptionKind.Color))
                item.PropertyChanged += (_, e) =>
                {
                    if (!_isApplyingPreset && e.PropertyName == nameof(OptionItem.Value))
                        ClearColorSchemePreset();
                };
        }

        private void ClearColorSchemePreset()
        {
            foreach (var preset in Tabs.SelectMany(t => t.AllItems).Where(i => i.Kind == OptionKind.ColorSchemePreset))
                preset.Value = null;
        }

        private List<object> GetColorSchemePresetNames()
        {
            return typeof(ColorScheme).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.FieldType == typeof(ColorScheme))
                .Select(f => (object)f.Name)
                .ToList();
        }

        // Schema helpers.

        private string Loc(string key) => _localizationService[key];

        private static OptionTab Tab(string header, params OptionGroup[] groups)
        {
            var tab = new OptionTab { Header = header };
            tab.Groups.AddRange(groups);
            return tab;
        }

        private static OptionGroup Group(string header, params OptionItem[] items)
        {
            var group = new OptionGroup { Header = header };
            group.Items.AddRange(items);
            return group;
        }

        private OptionItem Bool(string labelKey, SettingDescriptor setting)
            => new() { Kind = OptionKind.Bool, Label = Loc(labelKey), Setting = setting };

        private OptionItem Num(string labelKey, SettingDescriptor setting, double min = 0, double max = 100, double inc = 1, int dec = 0, string? suffix = null)
            => new() { Kind = OptionKind.Number, Label = Loc(labelKey), Setting = setting, Minimum = min, Maximum = max, Increment = inc, DecimalPlaces = dec, Suffix = suffix };

        private OptionItem Text(string labelKey, SettingDescriptor setting)
            => new() { Kind = OptionKind.Text, Label = Loc(labelKey), Setting = setting };

        private OptionItem Combo(string labelKey, SettingDescriptor setting, IReadOnlyList<object> items)
            => new() { Kind = OptionKind.Combo, Label = Loc(labelKey), Setting = setting, Items = items };

        private OptionItem Color(string labelKey, SettingDescriptor setting)
            => new() { Kind = OptionKind.Color, Label = Loc(labelKey), Setting = setting };

        private OptionItem Preset(string labelKey, IReadOnlyList<object> items)
            => new() { Kind = OptionKind.ColorSchemePreset, Label = Loc(labelKey), Items = items };

        // The shared theme picker; it has no setting, the picker view model stores its own choice.
        private OptionItem ThemePickerRow(string labelKey)
            => new() { Kind = OptionKind.ThemePicker, Label = Loc(labelKey) };

        // The page of the file types; its model keeps its own state and has no setting.
        private OptionItem FileTypesRow(string labelKey)
            => new() { Kind = OptionKind.FileTypes, Label = Loc(labelKey) };

        // A checkbox followed by a numeric box on the same row.
        private OptionItem BoolWithNumber(string labelKey, SettingDescriptor boolSetting, SettingDescriptor numberSetting)
        {
            var item = new OptionItem { Kind = OptionKind.BoolWithNumber, Label = Loc(labelKey), Setting = boolSetting };
            item.Children.Add(new OptionItem { Kind = OptionKind.Number, Setting = numberSetting });
            return item;
        }

        // A combo box followed by a checkbox on the same row.
        private OptionItem ComboWithBool(string labelKey, SettingDescriptor comboSetting, IReadOnlyList<object> items, string boolLabelKey, SettingDescriptor boolSetting)
        {
            var item = new OptionItem { Kind = OptionKind.ComboWithBool, Label = Loc(labelKey), Setting = comboSetting, Items = items };
            item.Children.Add(new OptionItem { Kind = OptionKind.Bool, Label = Loc(boolLabelKey), Setting = boolSetting });
            return item;
        }

        // A caption followed by several checkboxes on the same row.
        private OptionItem BoolRow(string labelKey, params (string LabelKey, SettingDescriptor Setting)[] checkboxes)
        {
            var item = new OptionItem { Kind = OptionKind.BoolRow, Label = Loc(labelKey) };
            item.Children.AddRange(checkboxes.Select(c => new OptionItem { Kind = OptionKind.Bool, Label = Loc(c.LabelKey), Setting = c.Setting }));
            return item;
        }
    }
}
