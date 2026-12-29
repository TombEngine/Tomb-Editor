#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using TombEditor.Events;
using TombEditor.Modes;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.Utils;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Panel3D.ToolPalette;

/// <summary>
/// ViewModel for the Toolbox panel.
/// Manages tool selection state, mode-based visibility, and brush/texture settings.
/// Icon assignment and DPI measurement remain in code-behind.
/// </summary>
internal partial class ToolboxViewModel : ObservableObject
{
    private readonly IModeService _modes;
    private readonly ICurrent<IPickService> _picks;
    private readonly ISettings _settings;
    private readonly ISettingsAnnouncer _announcer;
    private readonly ViewMessages _messages;
    private readonly ILocalizationService _localizationService;

    private static readonly System.Windows.Media.ImageSource GridPaintIcon2x2 = TombLib.Icons.IconSources.LoadLive("Toolbox/GridPaint2x2");
    private static readonly System.Windows.Media.ImageSource GridPaintIcon3x3 = TombLib.Icons.IconSources.LoadLive("Toolbox/GridPaint3x3");
    private static readonly System.Windows.Media.ImageSource GridPaintIcon4x4 = TombLib.Icons.IconSources.LoadLive("Toolbox/GridPaint4x4");

    /// <summary>Initializes a new instance of the <see cref="ToolboxViewModel"/> class.</summary>
    /// <param name="modes">The mode, the tool and the action of the editor.</param>
    /// <param name="picks">What the user picked in the open level: the texture.</param>
    /// <param name="settings">The settings of the editor.</param>
    /// <param name="announcer">Announces the settings of the object brush.</param>
    /// <param name="messages">The messages of the services.</param>
    /// <param name="localizationService">The texts.</param>
    public ToolboxViewModel(
        IModeService modes,
        ICurrent<IPickService> picks,
        ISettings settings,
        ISettingsAnnouncer announcer,
        ViewMessages messages,
        ILocalizationService localizationService)
    {
        _modes = modes;
        _picks = picks;
        _settings = settings;
        _announcer = announcer;
        _messages = messages;
        _localizationService = localizationService.WithKeysFor(this);

        messages.For(this)
            .On<ToolChangedMessage>(static (palette, _) => palette.UpdateToolCheckedState())
            .On<ObjectBrushSettingsChangedMessage>(static (palette, _) => palette.UpdateBrushSettings())
            .On<SettingsAppliedMessage>(static (palette, _) => palette.UpdateBrushSettings())
            .On<SelectedTextureChangedMessage>(static (palette, _) => palette.UpdateTextureState())
            .On<ModeChangedMessage>(static (palette, _) => palette.UpdateModeVisibility());

        Refresh();
    }

    public void Cleanup()
    {
        _messages.Stop(this);
    }

    #region Tool Checked States

    [ObservableProperty] private bool _isSelectionChecked;
    [ObservableProperty] private bool _isObjectSelectionChecked;
    [ObservableProperty] private bool _isBrushChecked;
    [ObservableProperty] private bool _isPencilChecked;
    [ObservableProperty] private bool _isLineChecked;
    [ObservableProperty] private bool _isObjectDeselectionChecked;
    [ObservableProperty] private bool _isFillChecked;
    [ObservableProperty] private bool _isGroupChecked;
    [ObservableProperty] private bool _isGridPaintChecked;
    [ObservableProperty] private bool _isShovelChecked;
    [ObservableProperty] private bool _isFlattenChecked;
    [ObservableProperty] private bool _isSmoothChecked;
    [ObservableProperty] private bool _isDragChecked;
    [ObservableProperty] private bool _isRampChecked;
    [ObservableProperty] private bool _isQuarterPipeChecked;
    [ObservableProperty] private bool _isHalfPipeChecked;
    [ObservableProperty] private bool _isBowlChecked;
    [ObservableProperty] private bool _isPyramidChecked;
    [ObservableProperty] private bool _isTerrainChecked;
    [ObservableProperty] private bool _isPortalDiggerChecked;
    [ObservableProperty] private bool _isObjectEraserChecked;

    // Object brush shapes
    [ObservableProperty] private bool _isBrushShapeCircleChecked;
    [ObservableProperty] private bool _isBrushShapeSquareChecked;

    // Special checked states (not derived from current tool type)
    [ObservableProperty] private bool _isUVFixerChecked;
    [ObservableProperty] private bool _isTextureEraserChecked;
    [ObservableProperty] private bool _isTextureInvisibleChecked;
    [ObservableProperty] private bool _isShowTexturesChecked;

    #endregion Tool Checked States

    #region Grid Size

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GridPaintTooltip))]
    [NotifyPropertyChangedFor(nameof(GridPaintIconSource))]
    private PaintGridSize _gridSize = PaintGridSize.Grid2x2;

    public string GridPaintTooltip => GridSize switch
    {
        PaintGridSize.Grid2x2 => _localizationService.Format("GridPaint", "2x2"),
        PaintGridSize.Grid3x3 => _localizationService.Format("GridPaint", "3x3"),
        PaintGridSize.Grid4x4 => _localizationService.Format("GridPaint", "4x4"),
        _ => _localizationService["GridPaint"]
    };

    public System.Windows.Media.ImageSource GridPaintIconSource => GridSize switch
    {
        PaintGridSize.Grid2x2 => GridPaintIcon2x2,
        PaintGridSize.Grid3x3 => GridPaintIcon3x3,
        PaintGridSize.Grid4x4 => GridPaintIcon4x4,
        _ => GridPaintIcon2x2
    };

    #endregion Grid Size

    #region Mode Visibility

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGeometryToolsVisible))]
    [NotifyPropertyChangedFor(nameof(IsFaceEditToolsVisible))]
    [NotifyPropertyChangedFor(nameof(IsObjectPlacementToolsVisible))]
    [NotifyPropertyChangedFor(nameof(IsFillVisible))]
    [NotifyPropertyChangedFor(nameof(IsSeparator2Visible))]
    [NotifyPropertyChangedFor(nameof(IsToolboxVisible))]
    private EditorMode _currentMode;

    public bool IsGeometryToolsVisible => CurrentMode == EditorMode.Geometry;

    public bool IsFaceEditToolsVisible => CurrentMode
        is EditorMode.FaceEdit
        or EditorMode.Lighting;

    public bool IsObjectPlacementToolsVisible => CurrentMode == EditorMode.ObjectPlacement;

    public bool IsFillVisible => IsFaceEditToolsVisible || IsObjectPlacementToolsVisible;

    public bool IsSeparator2Visible => !IsObjectPlacementToolsVisible;

    public bool IsToolboxVisible => CurrentMode
        is EditorMode.FaceEdit
        or EditorMode.Lighting
        or EditorMode.Geometry
        or EditorMode.ObjectPlacement;

    #endregion Mode Visibility

    #region Commands

    [RelayCommand]
    private void SwitchTool(string toolName)
    {
        if (Enum.TryParse<EditorToolType>(toolName, out var toolType))
            _modes.SelectTool(CreateEditorTool(toolType));
    }

    [RelayCommand]
    private void SwitchToGridPaint()
    {
        _modes.SelectTool(CreateEditorTool(EditorToolType.GridPaint));
    }

    [RelayCommand]
    private void SetBrushShapeCircle()
    {
        _ = _settings.SetAsync(UiStateSettings.ObjectBrushShape, ObjectBrushShape.Circle);
        _announcer.AnnounceObjectBrush();
    }

    [RelayCommand]
    private void SetBrushShapeSquare()
    {
        _ = _settings.SetAsync(UiStateSettings.ObjectBrushShape, ObjectBrushShape.Square);
        _announcer.AnnounceObjectBrush();
    }

    [RelayCommand]
    private void ToggleShowTextures()
    {
        _ = _settings.SetAsync(UiStateSettings.ObjectBrushShowTextures, !_settings.Get(UiStateSettings.ObjectBrushShowTextures));
        _announcer.AnnounceObjectBrush();
    }

    [RelayCommand]
    private void SetTextureEraser()
    {
        if (IsTextureEraserChecked)
        {
            OnPropertyChanged(nameof(IsTextureEraserChecked));
            return;
        }

        _picks.Value.SelectTexture(TextureArea.None);
    }

    [RelayCommand]
    private void SetTextureInvisible()
    {
        if (IsTextureInvisibleChecked)
        {
            OnPropertyChanged(nameof(IsTextureInvisibleChecked));
            return;
        }

        _picks.Value.SelectTexture(TextureArea.Invisible);
    }

    [RelayCommand]
    private void ToggleUVFixer()
    {
        _modes.SelectTool(CreateEditorTool(uvFixer: !_modes.Tool.TextureUVFixer));
    }

    private EditorTool CreateEditorTool(EditorToolType? tool = null, bool? uvFixer = null)
    {
        var current = _modes.Tool;

        return new EditorTool
        {
            Tool = tool ?? current.Tool,
            TextureUVFixer = uvFixer ?? current.TextureUVFixer,
            GridSize = current.GridSize,
            ExtensionTool = tool is null ? current.ExtensionTool : null
        };
    }

    #endregion Commands

    #region State Updates

    private void Refresh()
    {
        UpdateToolCheckedState();
        UpdateBrushSettings();
        UpdateTextureState();
        UpdateModeVisibility();
    }

    private void UpdateToolCheckedState()
    {
        var tool = _modes.Tool;

        IsSelectionChecked = tool is { Tool: EditorToolType.Selection, ExtensionTool: null };
        IsObjectSelectionChecked = tool.Tool == EditorToolType.ObjectSelection;
        IsObjectDeselectionChecked = tool.Tool == EditorToolType.ObjectDeselection;
        IsBrushChecked = tool.Tool == EditorToolType.Brush;
        IsPencilChecked = tool.Tool == EditorToolType.Pencil;
        IsLineChecked = tool.Tool == EditorToolType.Line;
        IsFillChecked = tool.Tool == EditorToolType.Fill;
        IsGroupChecked = tool.Tool == EditorToolType.Group;
        IsGridPaintChecked = tool.Tool == EditorToolType.GridPaint;
        IsShovelChecked = tool.Tool == EditorToolType.Shovel;
        IsFlattenChecked = tool.Tool == EditorToolType.Flatten;
        IsSmoothChecked = tool.Tool == EditorToolType.Smooth;
        IsDragChecked = tool.Tool == EditorToolType.Drag;
        IsRampChecked = tool.Tool == EditorToolType.Ramp;
        IsQuarterPipeChecked = tool.Tool == EditorToolType.QuarterPipe;
        IsHalfPipeChecked = tool.Tool == EditorToolType.HalfPipe;
        IsBowlChecked = tool.Tool == EditorToolType.Bowl;
        IsPyramidChecked = tool.Tool == EditorToolType.Pyramid;
        IsTerrainChecked = tool.Tool == EditorToolType.Terrain;
        IsPortalDiggerChecked = tool.Tool == EditorToolType.PortalDigger;
        IsObjectEraserChecked = tool.Tool == EditorToolType.Eraser;
        IsUVFixerChecked = tool.TextureUVFixer;
        GridSize = tool.GridSize;
    }

    private void UpdateBrushSettings()
    {
        IsBrushShapeCircleChecked = _settings.Get(UiStateSettings.ObjectBrushShape) == ObjectBrushShape.Circle;
        IsBrushShapeSquareChecked = _settings.Get(UiStateSettings.ObjectBrushShape) == ObjectBrushShape.Square;
        IsShowTexturesChecked = _settings.Get(UiStateSettings.ObjectBrushShowTextures);
    }

    private void UpdateTextureState()
    {
        IsTextureEraserChecked = _picks.Value.Texture.Texture is null;
        IsTextureInvisibleChecked = _picks.Value.Texture.Texture is TextureInvisible;
    }

    private void UpdateModeVisibility()
    {
        CurrentMode = _modes.Mode;
    }

    #endregion State Updates
}
