#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>What the 3D view of the animation editor draws and how the playback moves it. The configuration of the program keeps the switches.</summary>
public sealed partial class AnimationEditorViewOptions : ObservableObject
{
    private readonly AnimationEditorContext _context;

    [ObservableProperty] private bool _scrollGrid;
    [ObservableProperty] private bool _restoreGridHeight;
    [ObservableProperty] private bool _smoothAnimation;
    [ObservableProperty] private bool _showGizmo;
    [ObservableProperty] private bool _arrowsFollowObject;
    [ObservableProperty] private bool _showGrid;
    [ObservableProperty] private bool _showCollisionBox;
    [ObservableProperty] private bool _showSkin;

    /// <summary>Initializes the view options of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    internal AnimationEditorViewOptions(AnimationEditorContext context)
        => _context = context;

    private Configuration Configuration => _context.Configuration;

    /// <summary>Reads the switches from the configuration.</summary>
    public void Read()
    {
        ScrollGrid = Configuration.AnimationEditor_ScrollGrid;
        RestoreGridHeight = Configuration.AnimationEditor_RecoverGridAfterPositionChange;
        SmoothAnimation = Configuration.AnimationEditor_SmoothAnimation;
        ShowGizmo = Configuration.AnimationEditor_ShowGizmo;
        ArrowsFollowObject = Configuration.Gizmo_ArrowsFollowObject;
        ShowGrid = Configuration.AnimationEditor_ShowGrid;
        ShowCollisionBox = Configuration.AnimationEditor_ShowCollisionBox;
        ShowSkin = Configuration.AnimationEditor_ShowSkin;
    }

    partial void OnScrollGridChanged(bool value) => Configuration.AnimationEditor_ScrollGrid = value;
    partial void OnRestoreGridHeightChanged(bool value) => Configuration.AnimationEditor_RecoverGridAfterPositionChange = value;
    partial void OnSmoothAnimationChanged(bool value) => Configuration.AnimationEditor_SmoothAnimation = value;

    partial void OnShowGizmoChanged(bool value)
    {
        Configuration.AnimationEditor_ShowGizmo = value;
        _context.Panel?.Invalidate();
    }

    partial void OnArrowsFollowObjectChanged(bool value)
    {
        Configuration.Gizmo_ArrowsFollowObject = value;
        _context.Panel?.Invalidate();
    }

    partial void OnShowGridChanged(bool value)
    {
        Configuration.AnimationEditor_ShowGrid = value;
        _context.Panel?.Invalidate();
    }

    partial void OnShowCollisionBoxChanged(bool value)
    {
        Configuration.AnimationEditor_ShowCollisionBox = value;
        _context.Panel?.Invalidate();
    }

    partial void OnShowSkinChanged(bool value)
    {
        Configuration.AnimationEditor_ShowSkin = value;
        _context.Panel?.Invalidate();
    }

    [RelayCommand]
    private void ResetCamera() => _context.Panel?.ResetCamera();
}
