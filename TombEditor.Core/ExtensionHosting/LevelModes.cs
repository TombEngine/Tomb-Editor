using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Modes;
using TombEditor.Settings;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells the extensions which mode and which tool the user works with.
/// </summary>
public sealed class LevelModes : ILevelModes, IDisposable
{
    // The tool that fills has a small mark instead of the brush.
    private const float FillRadius = Level.SectorSizeUnit * 0.2f;

    private readonly IModeService _modes;
    private readonly ISettings _settings;
    private readonly IMessenger _messenger;
    private readonly NoticeQueue<int> _queue;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelModes"/> class and starts listening.
    /// </summary>
    /// <param name="modes">The mode and the tool of the editor.</param>
    /// <param name="settings">Has the brush for objects.</param>
    /// <param name="messenger">The messenger of the program.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public LevelModes(IModeService modes, ISettings settings, IMessenger messenger, ExtensionNotices notices, IUiDispatcher? dispatcher = null)
    {
        _modes = modes;
        _settings = settings;
        _messenger = messenger;
        _queue = new NoticeQueue<int>(dispatcher, (_, _) => notices.Raise(Changed, Current));

        messenger.Register<LevelModes, ModeChangedMessage>(this, static (levelModes, _) => levelModes._queue.Add(0));
        messenger.Register<LevelModes, ToolChangedMessage>(this, static (levelModes, _) => levelModes._queue.Add(0));
        messenger.Register<LevelModes, ObjectBrushSettingsChangedMessage>(this, static (levelModes, _) => levelModes._queue.Add(0));
    }

    /// <inheritdoc />
    public event Func<LevelMode, Task>? Changed;

    /// <inheritdoc />
    public LevelMode Current
    {
        get
        {
            (EditorMode mode, EditorTool tool) = (_modes.Mode, _modes.Tool);
            LevelModeKind kind = GetKind(mode);

            return tool.ExtensionTool is { } added
                ? new LevelMode(kind, added.Tool.Name) { Extension = added.Extension, Shape = added.Shape }
                : new LevelMode(kind, tool.Tool.ToString()) { Shape = GetShape(mode, tool) };
        }
    }

    /// <summary>Stops listening.</summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    private static LevelModeKind GetKind(EditorMode mode) => mode switch
    {
        EditorMode.Geometry => LevelModeKind.Geometry,
        EditorMode.Map2D => LevelModeKind.Map,
        EditorMode.FaceEdit => LevelModeKind.FaceTexturing,
        EditorMode.Lighting => LevelModeKind.Lighting,
        EditorMode.ObjectPlacement => LevelModeKind.ObjectPlacement,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null)
    };

    private ToolShape? GetShape(EditorMode mode, EditorTool tool)
    {
        if (tool.Tool == EditorToolType.GridPaint)
        {
            int size = (int)tool.GridSize + 2;

            return new SectorPatch(size, size);
        }

        if (mode != EditorMode.ObjectPlacement || tool.Tool is EditorToolType.None or EditorToolType.Selection)
            return null;

        return tool.Tool == EditorToolType.Fill
            ? new FloorBrush(FillRadius)
            : new FloorBrush(_settings.Get(UiStateSettings.ObjectBrushRadius)) { IsSquare = _settings.Get(UiStateSettings.ObjectBrushShape) == ObjectBrushShape.Square };
    }
}
