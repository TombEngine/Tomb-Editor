#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib.Rendering;
using TombLib.Workbench.Settings;

namespace TombEditor;

/// <summary>
/// The coloring of the sectors of the program, whose animated changes run on a timer of the UI thread that creates it.
/// </summary>
public sealed class SectorColoringManager : ISectorColoring, IDisposable
{
    private const float TransitionSpeed = 0.335f;
    private static readonly HashSet<string> s_colorIds = [.. ThemeSettings.ViewColors.Select(static color => color.Descriptor.Id)];

    private readonly ISettings _settings;
    private readonly IMessenger _messenger;
    private readonly DispatcherTimer _transitionAnimator = new() { Interval = TimeSpan.FromMilliseconds(50) };

    /// <summary>The legacy event of a step of an animated change, which the editor raises from <see cref="SectorColoringChangedMessage"/> for the views that listen to its events.</summary>
    public sealed class ChangeSectorColoringInfoEvent : IEditorEvent { }

    /// <summary>
    /// Initializes a new instance of the <see cref="SectorColoringManager"/> class with the colors of the settings.
    /// </summary>
    /// <param name="settings">The settings, which hold the colors of the view.</param>
    /// <param name="messenger">The messenger of the editor, on which each step of an animation is announced.</param>
    public SectorColoringManager(ISettings settings, IMessenger messenger)
    {
        _settings = settings;
        _messenger = messenger;
        _transitionAnimator.Tick += UpdateTransitionAnimation;
        Info = new SectorColoringInfo(ViewColorScheme.Read(settings));
        _settings.SettingChanged += OnSettingChanged;
    }

    /// <inheritdoc/>
    public SectorColoringInfo Info { get; }

    /// <summary>Stops transition updates and releases the timer callback.</summary>
    public void Dispose()
    {
        _transitionAnimator.Stop();
        _transitionAnimator.Tick -= UpdateTransitionAnimation;
        _settings.SettingChanged -= OnSettingChanged;
    }

    // The sectors take a changed color of the view at once; the views draw it at the next change of the configuration.
    private void OnSettingChanged(object? sender, SettingChangedEventArgs e)
    {
        if (s_colorIds.Contains(e.Id))
            Info.SectorColorScheme = ViewColorScheme.Read(_settings);
    }

    /// <inheritdoc/>
    public void SetPriority(SectorColoringType type)
    {
        if (Info.SetPriority(type, false))
            _transitionAnimator.Start();
    }

    private void UpdateTransitionAnimation(object? sender, EventArgs e)
    {
        Info.TransitionValue += TransitionSpeed;

        if (Info.TransitionValue >= 1.0f)
        {
            Info.TransitionValue = 1.0f;
            _transitionAnimator.Stop();
        }

        _messenger.Send(new SectorColoringChangedMessage());
    }
}
