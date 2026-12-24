#nullable enable

using System;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.CustomControls;
using WadTool.Controls;
using WadTool.Notifications;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>
/// What the parts of one animation editor share: the animations that it edits, whether they are saved, its popup, and the 3D view and the timeline once its window attached them.
/// </summary>
internal sealed class AnimationEditorContext
{
    private readonly PopUpInfo _popup = new();
    private bool _isSaved = true;

    /// <summary>Initializes a new instance of the <see cref="AnimationEditorContext"/> class.</summary>
    /// <param name="editor">The animations of the edited moveable, with their undo stack.</param>
    /// <param name="notifications">The notifications of the editor window.</param>
    public AnimationEditorContext(AnimationEditor editor, NotificationService notifications)
    {
        Editor = editor;
        Notifications = notifications;
    }

    /// <summary>Raised after the animations were saved, or changed for the first time since then.</summary>
    public event Action? SavedChanged;

    /// <summary>Gets the animations of the edited moveable.</summary>
    public AnimationEditor Editor { get; }

    /// <summary>Gets the application configuration.</summary>
    public Configuration Configuration => Editor.Configuration;

    /// <summary>Gets the notifications of the editor window.</summary>
    public NotificationService Notifications { get; }

    /// <summary>Gets the 3D view, or <see langword="null"/> until the window attached it.</summary>
    public PanelRenderingAnimationEditor? Panel { get; private set; }

    /// <summary>Gets the track bar of the timeline, or <see langword="null"/> until the window attached it.</summary>
    public AnimationTrackBar? TrackBar { get; private set; }

    /// <summary>Gets the active window, which owns the dialogs and message boxes of the editor.</summary>
    public IWindowOwner Owner => WPFUtils.GetWindowOwner();

    /// <summary>Gets or sets a value indicating whether the wad has every change of the animations.</summary>
    public bool IsSaved
    {
        get => _isSaved;
        set
        {
            if (_isSaved == value)
                return;

            _isSaved = value;
            SavedChanged?.Invoke();
        }
    }

    /// <summary>Gets a text of the animation editor in the language of the program.</summary>
    /// <param name="key">The key of the text.</param>
    /// <returns>The text.</returns>
    public static string Localize(string key)
        => AppLocalization.Instance["WadTool.AnimationEditor." + key];

    /// <summary>Gets a text of the animation editor in the language of the program and fills it in.</summary>
    /// <param name="key">The key of the text.</param>
    /// <param name="args">The arguments of the text.</param>
    /// <returns>The text.</returns>
    public static string Localize(string key, params object[] args)
        => string.Format(Localize(key), args);

    /// <summary>Attaches the controls of the window.</summary>
    /// <param name="panel">The 3D view.</param>
    /// <param name="trackBar">The track bar of the timeline.</param>
    public void Attach(PanelRenderingAnimationEditor panel, AnimationTrackBar trackBar)
    {
        Panel = panel;
        TrackBar = trackBar;
    }

    /// <summary>Draws the 3D view and the timeline again after the animation changed.</summary>
    public void Redraw()
    {
        TrackBar?.Invalidate();
        Panel?.Invalidate();
    }

    /// <summary>Shows a message over the 3D view.</summary>
    /// <param name="message">The message.</param>
    /// <param name="type">The type of the message.</param>
    public void ShowPopup(string message, PopupType type)
    {
        if (Panel is not null)
            PopUpInfo.Show(_popup, null, Panel, message, type);
    }

    /// <summary>Takes the popup away for good, when the window closes.</summary>
    public void ClosePopup()
        => _popup.Dispose();
}
