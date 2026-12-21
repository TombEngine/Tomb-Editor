#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombLib.Theming.Wpf;
using TombLib.WPF;
using TombLib.WPF.Controls.FileTypes;
using TombLib.WPF.Controls.Rendering;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;
using WadTool.Agent;
using WadTool.Settings;
using WpfColor = System.Windows.Media.Color;

namespace WadTool.Features.Dialogs.Options
{
    /// <summary>
    /// View model of the Options dialog. The dialog is data-driven: a schema of
    /// tabs -> groups -> <see cref="OptionItem"/>s is rendered by the view, and values are
    /// read from / written to <see cref="Configuration"/> by reflection on each option's
    /// <see cref="OptionItem.ConfigName"/>.
    /// </summary>
    public partial class OptionsWindowViewModel : DialogViewModel
    {
        private readonly Configuration _config;
        private readonly WadToolSettingsSession _settings;
        private readonly IColorPickerService _colorPickerService;
        private readonly ILocalizationService _localizationService;
        private readonly AgentBridgeUserRequest? _agentRequest;
        private readonly IMessageService? _messages;

        // What each row showed when the dialog opened, and after each write. Only a row that differs from it is the user's change: the configuration changes under an open dialog (the save of
        // the theme takes back what another window wrote, and so does the watcher of the agent bridge), and a stale row must never write its old value back.
        private readonly Dictionary<OptionItem, object?> _shown = [];

        public ObservableCollection<OptionTab> Tabs { get; } = new();

        /// <summary>The theme picker that the General tab shows; Apply and OK store its selection, and closing the dialog shows the stored theme again.</summary>
        public ThemePickerViewModel ThemePicker { get; }

        /// <summary>The page of the "File types" tab: the program that opens each file type of the suite, and the action that gives them to this copy at once.</summary>
        public FileTypesViewModel FileTypes { get; }

        [ObservableProperty] private OptionTab? _selectedTab;
        [ObservableProperty] private string _searchText = string.Empty;

        public OptionsWindowViewModel(
            WadToolClass tool,
            IColorPickerService? colorPickerService = null,
            ILocalizationService? localizationService = null,
            AppThemeService? themes = null,
            AgentBridgeUserRequest? agentRequest = null,
            IMessageService? messages = null,
            IFileTypesService? fileTypes = null)
        {
            _messages = messages;
            _config = tool.Configuration;
            _settings = tool.Settings;
            _agentRequest = agentRequest;
            _colorPickerService = colorPickerService ?? new ColorPickerService();

            _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

            // WithKeysFor scopes the service it is called on, so the picker gets a service of its own.
            ThemePicker = new ThemePickerViewModel(ServiceLocator.ResolveService(themes), ServiceLocator.GetService<ILocalizationService>() ?? new LocalizationService());
            FileTypes = new FileTypesViewModel(fileTypes ?? new SuiteFileTypesService(), ServiceLocator.GetService<ILocalizationService>() ?? new LocalizationService());

            BuildSchema();
            ReadConfigIntoItems(_config);
            RememberShownValues();
            SelectedTab = Tabs.FirstOrDefault();
        }

        /// <summary>
        /// Ends the preview: the stored theme is shown again (a theme that was only previewed is dropped, which is what Cancel and the close button
        /// do) and the picker stops following the theme service. After Apply or OK the stored theme is the chosen one.
        /// </summary>
        public override void OnClosed()
        {
            ThemePicker.Revert();
            ThemePicker.Dispose();

            base.OnClosed();
        }

        // Commands.

        [RelayCommand]
        private Task ApplyAsync() => WriteAsync();

        [RelayCommand]
        private async Task OkAsync()
        {
            await WriteAsync();
            RequestClose(true);
        }

        [RelayCommand]
        private void Cancel() => RequestClose(false);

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

            var defaults = Activator.CreateInstance(_config.GetType())!;
            ReadConfigIntoItems(defaults, SelectedTab);

            if (SelectedTab.AllItems.Any(item => item.Kind == OptionKind.ThemePicker))
                ThemePicker.SelectDefault();
        }

        private async Task WriteAsync()
        {
            await ThemePicker.CommitAsync();

            WriteConfigFromItems();
        }

        // Reflection get / set.

        private static object? GetOption(object config, string name)
            => config.GetType().GetProperty(name)?.GetValue(config);

        private void SetOption(string name, object? value)
            => _config.GetType().GetProperty(name)?.SetValue(_config, value);

        // The picker keeps its own state and stores through the theme service, and the page of the file types acts on the registry of the user when its button is pressed, so the
        // reflection pass leaves their rows alone.
        private static bool IsConfigless(OptionItem item)
            => item.Kind is OptionKind.ThemePicker or OptionKind.FileTypes;

        private IEnumerable<OptionItem> ConfigItems(OptionTab? onlyTab = null)
            => (onlyTab?.AllItems ?? Tabs.SelectMany(t => t.AllItems)).Where(item => !IsConfigless(item));

        private void ReadConfigIntoItems(object config, OptionTab? onlyTab = null)
        {
            foreach (var item in ConfigItems(onlyTab))
            {
                var option = GetOption(config, item.ConfigName);
                if (option is null)
                    continue;

                switch (option)
                {
                    case bool b:
                        item.Value = b;
                        break;
                    case string backend when item.ConfigName == nameof(Configuration.Rendering3D_Backend):
                        item.Value = ViewportDevice.ResolvePreference(backend);
                        break;
                    case string s:
                        item.Value = s;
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

        // The file is read back after a change of the bridge row. A choice to turn the bridge on counts only when the file says on: it stays off, and the user is told why (a
        // session that cannot write needs a restart, a write that failed needs the file freed, and a write that went through but cannot be read back needs a moment). A choice to turn it off that the
        // file does not clearly show leaves another window that is on serving, so the user is warned.
        private void CheckBridgeWrite()
        {
            var persisted = _settings.Store.ReadAgentBridge();

            if (_config.Tool_AgentBridgeEnabled)
            {
                if (persisted is PersistedSwitch.On)
                    return;

                // The reason is read before the revert below, which writes again.
                string message = _settings.Store.IsReadOnly
                    ? _localizationService["~WadToolCommands.AgentToggleReadOnly"]
                    : _settings.Store.HasUnwrittenChanges
                        ? _localizationService["~WadToolCommands.AgentToggleNotSaved"]
                        : _localizationService["~WadToolCommands.AgentToggleNotRead"];

                _config.Tool_AgentBridgeEnabled = false;
                _settings.Save();
                ShowBridgeMessage(message);
            }
            else if (persisted is not PersistedSwitch.Off)
            {
                ShowBridgeMessage(_localizationService["~WadToolCommands.AgentToggleOffNotSaved"]);
            }
        }

        private void ShowBridgeMessage(string message)
            => _messages?.ShowError(message, "WadTool");

        private void RememberShownValues()
        {
            _shown.Clear();

            foreach (var item in ConfigItems())
                _shown[item] = item.Value;
        }

        private bool IsChanged(OptionItem item)
            => !_shown.TryGetValue(item, out var shown) || !Equals(shown, item.Value);

        private void WriteConfigFromItems()
        {
            bool bridgeChanged = false;

            foreach (var item in ConfigItems().Where(IsChanged))
            {
                var option = GetOption(_config, item.ConfigName);
                if (option is null)
                    continue;

                bridgeChanged |= item.ConfigName == nameof(Configuration.Tool_AgentBridgeEnabled);

                switch (option)
                {
                    case bool when item.Value is bool b:
                        SetOption(item.ConfigName, b);
                        break;
                    case string when item.Value is string s:
                        SetOption(item.ConfigName, s);
                        break;
                    case int when item.Kind == OptionKind.Combo:
                        SetOption(item.ConfigName, IndexOf(item, item.Value));
                        break;
                    case int when item.Value is double d:
                        SetOption(item.ConfigName, (int)d);
                        break;
                    case float when item.Value is double d:
                        SetOption(item.ConfigName, (float)d);
                        break;
                    case Vector4 original when item.Value is WpfColor color:
                        SetOption(item.ConfigName, new Vector4(color.R / 255.0f, color.G / 255.0f, color.B / 255.0f, original.W));
                        break;
                }
            }

            // Writes the rows that the user changed. Only a write in which the user changed the check box of the agent bridge is the user's
            // request, which tells the bridge that a start that fails is shown; a value that the save merged in from another window is not.
            using (bridgeChanged ? _agentRequest?.Begin() : null)
                _settings.Save();

            if (bridgeChanged)
                CheckBridgeWrite();

            // The save takes back what the store holds, which may differ from the rows that the user left alone (another window changed them); the dialog shows what is in effect.
            ReadConfigIntoItems(_config);
            RememberShownValues();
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
                        bool match = query.Length == 0 || item.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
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
            => item.Items is not null && index >= 0 && index < item.Items.Count ? item.Items[index] : null;

        private static int IndexOf(OptionItem item, object? value)
        {
            if (item.Items is null || value is null)
                return 0;
            int index = item.Items.ToList().IndexOf(value);
            return index < 0 ? 0 : index;
        }

        // Schema. Tabs / groups / options in their visual order; each option names the Configuration property it edits.

        private void BuildSchema()
        {
            // General
            Tabs.Add(Tab(_localizationService["Tab_General"],
                Group(_localizationService["Group_Editing"],
                    Bool(_localizationService["Opt_MeshEditor_MouseWheelMovesTheTextureInsteadOfZooming"], "MeshEditor_MouseWheelMovesTheTextureInsteadOfZooming"),
                    Bool(_localizationService["Opt_AnimationEditor_RewindAfterChainPlayback"], "AnimationEditor_RewindAfterChainPlayback"),
                    Bool(_localizationService["Opt_AnimationEditor_ClampStateChangeValues"], "AnimationEditor_ClampStateChangeValues"),
                    Bool(_localizationService["Opt_Tool_AutoConsolidateTexturesOnCopy"], "Tool_AutoConsolidateTexturesOnCopy"),
                    Num(_localizationService["Opt_AnimationEditor_UndoDepth"], "AnimationEditor_UndoDepth", 1, 1000)),
                Group(_localizationService["Group_UserInterface"],
                    new OptionItem
                    {
                        Kind = OptionKind.Combo,
                        Label = _localizationService["Opt_Rendering3D_Backend"],
                        ConfigName = nameof(Configuration.Rendering3D_Backend),
                        Items = ViewportDevice.Options
                    },
                    Bool(_localizationService["Opt_RenderingItem_Antialias"], "RenderingItem_Antialias"),
                    Bool(_localizationService["Opt_RenderingItem_ShowDebugInfo"], "RenderingItem_ShowDebugInfo"),
                    Bool(_localizationService["Opt_RenderingItem_Animate"], "RenderingItem_Animate"),
                    ThemePickerRow(_localizationService["Opt_UI_ColorTheme"], ThemePicker),
                    Color(_localizationService["Opt_RenderingItem_BackgroundColor"], "RenderingItem_BackgroundColor"),
                    Num(_localizationService["Opt_RenderingItem_FieldOfView"], "RenderingItem_FieldOfView", 10, 179),
                    Num(_localizationService["Opt_RenderingItem_NavigationSpeedMouseWheelZoom"], "RenderingItem_NavigationSpeedMouseWheelZoom", 0, 10000),
                    Num(_localizationService["Opt_RenderingItem_NavigationSpeedMouseZoom"], "RenderingItem_NavigationSpeedMouseZoom", 0, 10000),
                    Num(_localizationService["Opt_RenderingItem_NavigationSpeedMouseTranslate"], "RenderingItem_NavigationSpeedMouseTranslate", 0, 10000),
                    Num(_localizationService["Opt_RenderingItem_NavigationSpeedMouseRotate"], "RenderingItem_NavigationSpeedMouseRotate", 0, 10000)),
                Group(_localizationService["Group_System"],
                    Bool(_localizationService["Opt_Tool_MakeEmptyWadAtStartup"], "Tool_MakeEmptyWadAtStartup"),
                    Bool(_localizationService["Opt_Tool_AgentBridgeEnabled"], "Tool_AgentBridgeEnabled"),
                    Bool(_localizationService["Opt_Log_WriteToFile"], "Log_WriteToFile"),
                    Num(_localizationService["Opt_Log_ArchiveN"], "Log_ArchiveN", 0, 100))));

            // Gizmo
            Tabs.Add(Tab(_localizationService["Tab_Gizmo"],
                Group(_localizationService["Group_AnimationEditor"],
                    Num(_localizationService["Opt_Gizmo_Size"], "GizmoAnimationEditor_Size", 0, 10000),
                    Num(_localizationService["Opt_Gizmo_TranslationConeSize"], "GizmoAnimationEditor_TranslationConeSize", 0, 1000),
                    Num(_localizationService["Opt_Gizmo_CenterCubeSize"], "GizmoAnimationEditor_CenterCubeSize", 0, 1000),
                    Num(_localizationService["Opt_Gizmo_ScaleCubeSize"], "GizmoAnimationEditor_ScaleCubeSize", 0, 1000),
                    Num(_localizationService["Opt_Gizmo_LineThickness"], "GizmoAnimationEditor_LineThickness", 0, 1000)),
                Group(_localizationService["Group_SkeletonEditor"],
                    Num(_localizationService["Opt_Gizmo_Size"], "GizmoSkeleton_Size", 0, 10000),
                    Num(_localizationService["Opt_Gizmo_TranslationConeSize"], "GizmoSkeleton_TranslationConeSize", 0, 1000),
                    Num(_localizationService["Opt_Gizmo_CenterCubeSize"], "GizmoSkeleton_CenterCubeSize", 0, 1000),
                    Num(_localizationService["Opt_Gizmo_ScaleCubeSize"], "GizmoSkeleton_ScaleCubeSize", 0, 1000),
                    Num(_localizationService["Opt_Gizmo_LineThickness"], "GizmoSkeleton_LineThickness", 0, 1000)),
                Group(_localizationService["Group_StaticEditor"],
                    Num(_localizationService["Opt_Gizmo_Size"], "GizmoStatic_Size", 0, 10000),
                    Num(_localizationService["Opt_Gizmo_TranslationConeSize"], "GizmoStatic_TranslationConeSize", 0, 1000),
                    Num(_localizationService["Opt_Gizmo_CenterCubeSize"], "GizmoStatic_CenterCubeSize", 0, 1000),
                    Num(_localizationService["Opt_Gizmo_ScaleCubeSize"], "GizmoStatic_ScaleCubeSize", 0, 1000),
                    Num(_localizationService["Opt_Gizmo_LineThickness"], "GizmoStatic_LineThickness", 0, 1000))));

            // File types: the program that opens each file type of the suite. The action of the page registers this copy at once, so no configuration property backs it.
            Tabs.Add(Tab(_localizationService["Tab_FileTypes"],
                Group(_localizationService["Group_FileTypes"],
                    FileTypesRow(_localizationService["Opt_FileTypes"], FileTypes))));

            // Only keep options that actually exist on the configuration so reflection
            // read / write stays correct.
            foreach (var tab in Tabs)
                foreach (var group in tab.Groups)
                    group.Items.RemoveAll(o => !IsConfigless(o) && GetOption(_config, o.ConfigName) is null);
        }

        // Schema helpers.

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

        private static OptionItem Bool(string label, string cfg)
            => new() { Kind = OptionKind.Bool, Label = label, ConfigName = cfg };

        private static OptionItem Num(string label, string cfg, double min = 0, double max = 1_000_000, double inc = 1, int dec = 0, string? suffix = null)
            => new() { Kind = OptionKind.Number, Label = label, ConfigName = cfg, Minimum = min, Maximum = max, Increment = inc, DecimalPlaces = dec, Suffix = suffix };

        private static OptionItem ThemePickerRow(string label, ThemePickerViewModel picker)
            => new() { Kind = OptionKind.ThemePicker, Label = label, ConfigName = nameof(Configuration.UI_ColorTheme), Picker = picker };

        private static OptionItem FileTypesRow(string label, FileTypesViewModel fileTypes)
            => new() { Kind = OptionKind.FileTypes, Label = label, FileTypes = fileTypes };

        private static OptionItem Color(string label, string cfg)
            => new() { Kind = OptionKind.Color, Label = label, ConfigName = cfg };
    }
}
