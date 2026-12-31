using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Settings;
using TombLib.Extensions.Hosting;
using TombLib.Rendering;
using TombLib.Workbench.Settings;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells the extensions the colors of the views.
/// </summary>
public sealed class LevelViewColors : ILevelColors, IDisposable
{
    private static readonly HashSet<string> s_colorIds = [.. ThemeSettings.ViewColors.Select(static color => color.Descriptor.Id)];

    private readonly ISettings _settings;
    private readonly IUiDispatcher? _dispatcher;
    private readonly NoticeQueue<int> _queue;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelViewColors"/> class and starts listening.
    /// </summary>
    /// <param name="settings">Has the colors.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public LevelViewColors(ISettings settings, ExtensionNotices notices, IUiDispatcher? dispatcher = null)
    {
        _settings = settings;
        _dispatcher = dispatcher;
        _queue = new NoticeQueue<int>(dispatcher, (_, _) => notices.Raise(Changed, Current));
        settings.SettingChanged += OnSettingChanged;
    }

    /// <inheritdoc />
    public event Func<LevelColors, Task>? Changed;

    /// <inheritdoc />
    public LevelColors Current
    {
        get
        {
            ColorScheme scheme = ViewColorScheme.Read(_settings);

            return new LevelColors
            {
                Selection = Read(scheme.ColorSelection),
                Floor = Read(scheme.ColorFloor),
                Wall = Read(scheme.ColorWall),
                BorderWall = Read(scheme.ColorBorderWall),
                Portal = Read(scheme.ColorPortal),
                Trigger = Read(scheme.ColorTrigger),
                Death = Read(scheme.ColorDeath),
                Climb = Read(scheme.ColorClimb),
                Monkey = Read(scheme.ColorMonkey),
                Box = Read(scheme.ColorBox),
                NotWalkable = Read(scheme.ColorNotWalkable),
                Background3D = Read(scheme.Color3DBackground),
                BackgroundMap = Read(scheme.Color2DBackground)
            };
        }
    }

    /// <summary>Stops listening.</summary>
    public void Dispose()
        => _settings.SettingChanged -= OnSettingChanged;

    private static Vector3 Read(Vector4 color)
        => Vector3.Clamp(new Vector3(color.X, color.Y, color.Z), Vector3.Zero, Vector3.One);

    // The settings can tell it on any thread.
    private void OnSettingChanged(object? sender, SettingChangedEventArgs e)
    {
        if (!s_colorIds.Contains(e.Id))
            return;

        if (_dispatcher is null || _dispatcher.CheckAccess())
            _queue.Add(0);
        else
            _dispatcher.Post(() => _queue.Add(0));
    }
}
