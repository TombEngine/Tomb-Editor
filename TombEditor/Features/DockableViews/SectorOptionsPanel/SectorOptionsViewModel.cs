#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Numerics;
using System.Windows.Input;
using System.Windows.Media;
using TombEditor.Commands;
using TombEditor.Settings;
using TombLib.Icons;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.WPF;

namespace TombEditor.Features.DockableViews.SectorOptionsPanel;

public partial class SectorOptionsViewModel : ObservableObject
{
    private const float IconSwitchBrightnessThreshold = 0.8f;

    private static readonly ImageSource FloorIcon = IconSources.LoadUninverted("Sectortype/Floor_1");
    private static readonly ImageSource FloorIconNegative = IconSources.LoadUninverted("Sectortype/Floor_neg");
    private static readonly ImageSource CeilingIcon = IconSources.LoadUninverted("Sectortype/Roof");
    private static readonly ImageSource CeilingIconNegative = IconSources.LoadUninverted("Sectortype/Roof_neg");
    private static readonly ImageSource BoxIcon = IconSources.LoadUninverted("Sectortype/Box");
    private static readonly ImageSource BoxIconNegative = IconSources.LoadUninverted("Sectortype/Box_neg");
    private static readonly ImageSource NotWalkableIcon = IconSources.LoadUninverted("Sectortype/NotWalkable");
    private static readonly ImageSource NotWalkableIconNegative = IconSources.LoadUninverted("Sectortype/NotWalkable_neg");
    private static readonly ImageSource MonkeyIcon = IconSources.LoadUninverted("Sectortype/Monkey");
    private static readonly ImageSource MonkeyIconNegative = IconSources.LoadUninverted("Sectortype/Monkey_neg");
    private static readonly ImageSource DeathIcon = IconSources.LoadUninverted("Sectortype/Death");
    private static readonly ImageSource DeathIconNegative = IconSources.LoadUninverted("Sectortype/Death_neg");
    private static readonly ImageSource PortalIcon = IconSources.LoadUninverted("Sectortype/Portal");
    private static readonly ImageSource PortalIconNegative = IconSources.LoadUninverted("Sectortype/Portal_neg");
    private static readonly ImageSource WallIcon = IconSources.LoadUninverted("Sectortype/Wall_1");
    private static readonly ImageSource WallIconNegative = IconSources.LoadUninverted("Sectortype/Wall_neg");

    private static readonly ImageSource TriggerTriggererIconTR4 = IconSources.LoadUninverted("Sectortype/TriggerTriggerer");
    private static readonly ImageSource TriggerTriggererIconTR3 = IconSources.LoadUninverted("Sectortype/MinecartLeft");
    private static readonly ImageSource BeetleIconTR4 = IconSources.LoadUninverted("Sectortype/Beetle");
    private static readonly ImageSource BeetleIconTR3 = IconSources.LoadUninverted("Sectortype/MinecartRight");

    [ObservableProperty] private Vector4 floorColor;
    [ObservableProperty] private Vector4 boxColor;
    [ObservableProperty] private Vector4 notWalkableColor;
    [ObservableProperty] private Vector4 monkeyswingColor;
    [ObservableProperty] private Vector4 deathColor;
    [ObservableProperty] private Vector4 portalColor;
    [ObservableProperty] private Vector4 wallColor;

    [ObservableProperty] private ImageSource floorIconSource = FloorIcon;
    [ObservableProperty] private ImageSource ceilingIconSource = CeilingIcon;
    [ObservableProperty] private ImageSource boxIconSource = BoxIcon;
    [ObservableProperty] private ImageSource notWalkableIconSource = NotWalkableIcon;
    [ObservableProperty] private ImageSource monkeyIconSource = MonkeyIcon;
    [ObservableProperty] private ImageSource deathIconSource = DeathIcon;
    [ObservableProperty] private ImageSource portalIconSource = PortalIcon;
    [ObservableProperty] private ImageSource wallIconSource = WallIcon;

    [ObservableProperty] private bool supportsClimbing;
    [ObservableProperty] private bool supportsMonkeySwing;
    [ObservableProperty] private bool supportsBeetleCheckpoint;
    [ObservableProperty] private bool supportsTriggerTriggerer;

    [ObservableProperty] private ImageSource triggerTriggererIcon = TriggerTriggererIconTR4;
    [ObservableProperty] private ImageSource beetleIcon = BeetleIconTR4;

    public ICommand SetFloorCommand { get; }
    public ICommand SetCeilingCommand { get; }
    public ICommand SetBoxCommand { get; }
    public ICommand SetNotWalkableCommand { get; }
    public ICommand SetMonkeyswingCommand { get; }
    public ICommand SetDeathCommand { get; }
    public ICommand AddPortalCommand { get; }
    public ICommand SetWallCommand { get; }
    public ICommand SetTriggerTriggererCommand { get; }
    public ICommand SetBeetleCheckpointCommand { get; }
    public ICommand SetClimbPositiveZCommand { get; }
    public ICommand SetClimbPositiveXCommand { get; }
    public ICommand SetClimbNegativeZCommand { get; }
    public ICommand SetClimbNegativeXCommand { get; }
    public ICommand AddGhostBlocksToSelectionCommand { get; }
    public ICommand ToggleForceFloorSolidCommand { get; }
    public ICommand FloorStepCommand { get; }
    public ICommand CeilingStepCommand { get; }
    public ICommand DiagonalWallCommand { get; }

    private readonly Editor _editor;

    public SectorOptionsViewModel(Editor editor)
    {
        _editor = editor;
        _editor.EditorEventRaised += EditorEventRaised;

        SetFloorCommand = HostedCommands.GetCommand("SetFloor", _editor);
        SetCeilingCommand = HostedCommands.GetCommand("SetCeiling", _editor);
        SetBoxCommand = HostedCommands.GetCommand("SetBox", _editor);
        SetNotWalkableCommand = HostedCommands.GetCommand("SetNotWalkable", _editor);
        SetMonkeyswingCommand = HostedCommands.GetCommand("SetMonkeyswing", _editor);
        SetDeathCommand = HostedCommands.GetCommand("SetDeath", _editor);
        AddPortalCommand = HostedCommands.GetCommand("AddPortal", _editor);
        SetWallCommand = HostedCommands.GetCommand("SetWall", _editor);
        SetTriggerTriggererCommand = HostedCommands.GetCommand("SetTriggerTriggerer", _editor);
        SetBeetleCheckpointCommand = HostedCommands.GetCommand("SetBeetleCheckpoint", _editor);
        SetClimbPositiveZCommand = HostedCommands.GetCommand("SetClimbPositiveZ", _editor);
        SetClimbPositiveXCommand = HostedCommands.GetCommand("SetClimbPositiveX", _editor);
        SetClimbNegativeZCommand = HostedCommands.GetCommand("SetClimbNegativeZ", _editor);
        SetClimbNegativeXCommand = HostedCommands.GetCommand("SetClimbNegativeX", _editor);
        AddGhostBlocksToSelectionCommand = HostedCommands.GetCommand("AddGhostBlocksToSelection", _editor);
        ToggleForceFloorSolidCommand = HostedCommands.GetCommand("ToggleForceFloorSolid", _editor);
        FloorStepCommand = HostedCommands.GetCommand("SetDiagonalFloorStep", _editor);
        CeilingStepCommand = HostedCommands.GetCommand("SetDiagonalCeilingStep", _editor);
        DiagonalWallCommand = HostedCommands.GetCommand("SetDiagonalWall", _editor);

        SetButtonColors();
        UpdateVersionSpecificControls();
    }

    public void Cleanup()
        => _editor.EditorEventRaised -= EditorEventRaised;

    private void EditorEventRaised(IEditorEvent obj)
    {
        if (obj is Editor.ConfigurationChangedEvent or Editor.InitEvent)
            SetButtonColors();

        if (obj is Editor.InitEvent or Editor.GameVersionChangedEvent or Editor.LevelChangedEvent)
            UpdateVersionSpecificControls();
    }

    private void SetButtonColors()
    {
        FloorColor = ViewColorScheme.Get(_editor.Settings, ThemeSettings.Floor);
        BoxColor = ViewColorScheme.Get(_editor.Settings, ThemeSettings.Box);
        NotWalkableColor = ViewColorScheme.Get(_editor.Settings, ThemeSettings.NotWalkable);
        MonkeyswingColor = ViewColorScheme.Get(_editor.Settings, ThemeSettings.Monkey);
        DeathColor = ViewColorScheme.Get(_editor.Settings, ThemeSettings.Death);
        PortalColor = ViewColorScheme.Get(_editor.Settings, ThemeSettings.Portal);
        WallColor = ViewColorScheme.Get(_editor.Settings, ThemeSettings.Wall);

        FloorIconSource = GetContrastAwareIcon(FloorColor, FloorIcon, FloorIconNegative);
        CeilingIconSource = GetContrastAwareIcon(FloorColor, CeilingIcon, CeilingIconNegative);
        BoxIconSource = GetContrastAwareIcon(BoxColor, BoxIcon, BoxIconNegative);
        NotWalkableIconSource = GetContrastAwareIcon(NotWalkableColor, NotWalkableIcon, NotWalkableIconNegative);
        MonkeyIconSource = GetContrastAwareIcon(MonkeyswingColor, MonkeyIcon, MonkeyIconNegative);
        DeathIconSource = GetContrastAwareIcon(DeathColor, DeathIcon, DeathIconNegative);
        PortalIconSource = GetContrastAwareIcon(PortalColor, PortalIcon, PortalIconNegative);
        WallIconSource = GetContrastAwareIcon(WallColor, WallIcon, WallIconNegative);
    }

    private static ImageSource GetContrastAwareIcon(Vector4 color, ImageSource defaultIcon, ImageSource negativeIcon)
        => color.ToWPFBrush().GetBrightness() > IconSwitchBrightnessThreshold ? negativeIcon : defaultIcon;

    private void UpdateVersionSpecificControls()
    {
        var version = _editor.Level.Settings.GameVersion;
        bool beetleTrigMineSupported = version >= TRVersion.Game.TR3;

        SupportsClimbing = version.SupportsClimbing();
        SupportsMonkeySwing = version.SupportsMonkeySwing();
        SupportsBeetleCheckpoint = beetleTrigMineSupported;
        SupportsTriggerTriggerer = beetleTrigMineSupported;

        if (version.Native() >= TRVersion.Game.TR4)
        {
            TriggerTriggererIcon = TriggerTriggererIconTR4;
            BeetleIcon = BeetleIconTR4;
        }
        else
        {
            TriggerTriggererIcon = TriggerTriggererIconTR3;
            BeetleIcon = BeetleIconTR3;
        }
    }

    [RelayCommand]
    private void SetSectorColoringInfoPriority(SectorColoringType type)
    {
        if (!_editor.Settings.Get(InterfaceSettings.AutoSwitchSectorColoringInfo))
            return;

        _editor.SectorColoringManager.SetPriority(type);
    }
}
