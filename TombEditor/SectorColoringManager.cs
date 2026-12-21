#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using TombEditor.Settings;
using TombLib.Rendering;
using TombLib.Workbench.Settings;

namespace TombEditor;

/// <summary>Animates transitions between sector color priorities on the editor dispatcher.</summary>
public class SectorColoringManager : IDisposable
{
    private const float TransitionSpeed = 0.335f;
    private static readonly HashSet<string> s_colorIds = [.. ThemeSettings.ViewColors.Select(static color => color.Descriptor.Id)];

    private readonly Editor _editor;
    private readonly DispatcherTimer _transitionAnimator = new() { Interval = TimeSpan.FromMilliseconds(50) };

    public class ChangeSectorColoringInfoEvent : IEditorEvent { }

    public SectorColoringInfo ColoringInfo;

    public SectorColoringManager(Editor editor)
    {
        _editor = editor;
        _transitionAnimator.Tick += UpdateTransitionAnimation;
        ColoringInfo = new SectorColoringInfo(ViewColorScheme.Read(_editor.Settings));
        _editor.Settings.SettingChanged += OnSettingChanged;
    }

    /// <summary>Stops transition updates and releases the timer callback.</summary>
    public void Dispose()
    {
        _transitionAnimator.Stop();
        _transitionAnimator.Tick -= UpdateTransitionAnimation;
        _editor.Settings.SettingChanged -= OnSettingChanged;
    }

    // The sectors take a changed color of the view at once; the views draw it at the next change of the configuration.
    private void OnSettingChanged(object? sender, SettingChangedEventArgs e)
    {
        if (s_colorIds.Contains(e.Id))
            ColoringInfo.SectorColorScheme = ViewColorScheme.Read(_editor.Settings);
    }

    /// <summary>Animates a change to the dominant sector coloring type.</summary>
    public void SetPriority(SectorColoringType type)
    {
        if (ColoringInfo.SetPriority(type, false))
            _transitionAnimator.Start();
    }

    private void UpdateTransitionAnimation(object? sender, EventArgs e)
    {
        ColoringInfo.TransitionValue += TransitionSpeed;

        if (ColoringInfo.TransitionValue >= 1.0f)
        {
            ColoringInfo.TransitionValue = 1.0f;
            _transitionAnimator.Stop();
        }

        _editor.RaiseEvent(new ChangeSectorColoringInfoEvent());
    }
}
