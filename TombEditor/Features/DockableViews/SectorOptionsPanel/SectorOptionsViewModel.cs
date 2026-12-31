#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Numerics;
using System.Windows.Input;
using System.Windows.Media;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib.Icons;
using TombLib.LevelData.Engines;
using TombLib.Rendering;
using TombLib.Workbench.Settings;
using TombLib.WPF;

namespace TombEditor.Features.DockableViews.SectorOptionsPanel;

internal partial class SectorOptionsViewModel : ObservableObject
{
    private const float IconSwitchBrightnessThreshold = 0.8f;

    private static readonly ImageSource FloorIcon = IconSources.LoadUninverted("Sectortype/Floor_1");
    private static readonly ImageSource FloorIconNegative = IconSources.LoadInverted("Sectortype/Floor_1");
    private static readonly ImageSource CeilingIcon = IconSources.LoadUninverted("Sectortype/Roof");
    private static readonly ImageSource CeilingIconNegative = IconSources.LoadInverted("Sectortype/Roof");
    private static readonly ImageSource BoxIcon = IconSources.LoadUninverted("Sectortype/Box");
    private static readonly ImageSource BoxIconNegative = IconSources.LoadInverted("Sectortype/Box");
    private static readonly ImageSource NotWalkableIcon = IconSources.LoadUninverted("Sectortype/NotWalkable");
    private static readonly ImageSource NotWalkableIconNegative = IconSources.LoadInverted("Sectortype/NotWalkable");
    private static readonly ImageSource MonkeyIcon = IconSources.LoadUninverted("Sectortype/Monkey");
    private static readonly ImageSource MonkeyIconNegative = IconSources.LoadInverted("Sectortype/Monkey");
    private static readonly ImageSource DeathIcon = IconSources.LoadUninverted("Sectortype/Death");
    private static readonly ImageSource DeathIconNegative = IconSources.LoadInverted("Sectortype/Death");
    private static readonly ImageSource PortalIcon = IconSources.LoadUninverted("Sectortype/Portal");
    private static readonly ImageSource PortalIconNegative = IconSources.LoadInverted("Sectortype/Portal");
    private static readonly ImageSource WallIcon = IconSources.LoadUninverted("Sectortype/Wall_1");
    private static readonly ImageSource WallIconNegative = IconSources.LoadInverted("Sectortype/Wall_1");

    private static ImageSource TriggerTriggererIconTR4 => IconSources.LoadLive("Sectortype/TriggerTriggerer");
    private static ImageSource TriggerTriggererIconTR3 => IconSources.LoadLive("Sectortype/MinecartLeft");
    private static ImageSource BeetleIconTR4 => IconSources.LoadLive("Sectortype/Beetle");
    private static ImageSource BeetleIconTR3 => IconSources.LoadLive("Sectortype/MinecartRight");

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

    /// <summary>Whether the diagonal buttons and the plain ones for the floor and the ceiling act on the selected ghost block instead of the selected sectors; their tooltips say so.</summary>
    [ObservableProperty] private bool actsOnGhostBlock;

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

    private readonly ViewMessages _messages;
    private readonly ILevelSessionHost _sessions;
    private readonly ISettings _settings;
    private readonly ISectorColoring _coloring;
    private readonly ICurrent<GhostBlockDiagonalCommands> _ghostBlocks;

    /// <summary>Initializes a new instance of the <see cref="SectorOptionsViewModel"/> class, which fits its buttons to the engine of the open level until <see cref="Cleanup"/>.</summary>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="sessions">Holds the open level.</param>
    /// <param name="settings">The settings, with the colors of the kinds of sector.</param>
    /// <param name="coloring">Brings the color of a kind of sector forward.</param>
    /// <param name="ghostBlocks">Tells whether the diagonal buttons act on ghost blocks.</param>
    /// <param name="actions">The interactive commands.</param>
    public SectorOptionsViewModel(
        ViewMessages messages,
        ILevelSessionHost sessions,
        ISettings settings,
        ISectorColoring coloring,
        ICurrent<GhostBlockDiagonalCommands> ghostBlocks,
        IPanelActions actions)
    {
        _messages = messages;
        _sessions = sessions;
        _settings = settings;
        _coloring = coloring;
        _ghostBlocks = ghostBlocks;

        messages.For(this)
            .On<SettingsAppliedMessage>(static (panel, _) => panel.SetButtonColors())
            .On<GameVersionChangedMessage>(static (panel, _) => panel.UpdateVersionSpecificControls())
            .On<LevelOpenedMessage>(static (panel, _) => panel.UpdateVersionSpecificControls());

        SetFloorCommand = actions.GetCommand("SetFloor");
        SetCeilingCommand = actions.GetCommand("SetCeiling");
        SetBoxCommand = actions.GetCommand("SetBox");
        SetNotWalkableCommand = actions.GetCommand("SetNotWalkable");
        SetMonkeyswingCommand = actions.GetCommand("SetMonkeyswing");
        SetDeathCommand = actions.GetCommand("SetDeath");
        AddPortalCommand = actions.GetCommand("AddPortal");
        SetWallCommand = actions.GetCommand("SetWall");
        SetTriggerTriggererCommand = actions.GetCommand("SetTriggerTriggerer");
        SetBeetleCheckpointCommand = actions.GetCommand("SetBeetleCheckpoint");
        SetClimbPositiveZCommand = actions.GetCommand("SetClimbPositiveZ");
        SetClimbPositiveXCommand = actions.GetCommand("SetClimbPositiveX");
        SetClimbNegativeZCommand = actions.GetCommand("SetClimbNegativeZ");
        SetClimbNegativeXCommand = actions.GetCommand("SetClimbNegativeX");
        AddGhostBlocksToSelectionCommand = actions.GetCommand("AddGhostBlocksToSelection");
        ToggleForceFloorSolidCommand = actions.GetCommand("ToggleForceFloorSolid");
        FloorStepCommand = actions.GetCommand("SetDiagonalFloorStep");
        CeilingStepCommand = actions.GetCommand("SetDiagonalCeilingStep");
        DiagonalWallCommand = actions.GetCommand("SetDiagonalWall");

        SetButtonColors();
        UpdateVersionSpecificControls();
    }

    public void Cleanup()
        => _messages.Stop(this);

    private void SetButtonColors()
    {
        FloorColor = ViewColorScheme.Get(_settings, ThemeSettings.Floor);
        BoxColor = ViewColorScheme.Get(_settings, ThemeSettings.Box);
        NotWalkableColor = ViewColorScheme.Get(_settings, ThemeSettings.NotWalkable);
        MonkeyswingColor = ViewColorScheme.Get(_settings, ThemeSettings.Monkey);
        DeathColor = ViewColorScheme.Get(_settings, ThemeSettings.Death);
        PortalColor = ViewColorScheme.Get(_settings, ThemeSettings.Portal);
        WallColor = ViewColorScheme.Get(_settings, ThemeSettings.Wall);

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
        SectorRules rules = _sessions.Current!.Level.Settings.Engine.Sectors;

        SupportsClimbing = rules.HasClimbing;
        SupportsMonkeySwing = rules.HasMonkeySwing;
        SupportsBeetleCheckpoint = rules.HasBeetle;
        SupportsTriggerTriggerer = rules.HasTriggerTriggerer;

        if (rules.HasMechanicalBeetle)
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

    // A click that selects the sectors or the ghost block that are selected already changes the target without an event, so the buttons ask when the mouse comes to them.
    [RelayCommand]
    private void UpdateGhostBlockTarget()
        => ActsOnGhostBlock = _ghostBlocks.Value.IsTarget();

    [RelayCommand]
    private void SetSectorColoringInfoPriority(SectorColoringType type)
    {
        if (!_settings.Get(InterfaceSettings.AutoSwitchSectorColoringInfo))
            return;

        _coloring.SetPriority(type);
    }
}
