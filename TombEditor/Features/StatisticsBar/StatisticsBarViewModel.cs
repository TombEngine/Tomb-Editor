#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using TombEditor.Settings;
using TombEditor.Statistics;
using TombLib.LevelData.Analysis.Statistics;
using TombLib.Wad.Catalog;

namespace TombEditor.Features.StatisticsBar;

/// <summary>A single colored text fragment of the statistics bar (highlighted when a limit is exceeded).</summary>
public sealed record StatRun(string Text, bool Highlight);

/// <summary>
/// The statistics bar.
/// Reads the editor's <see cref="LevelStatistics"/> and rebuilds two colored lines plus a
/// limit-warning tooltip whenever statistics, the level, version or selected room change.
/// </summary>
public partial class StatisticsBarViewModel : ObservableObject
{
    private readonly Editor _editor;
    private bool _disposed;

    public ObservableCollection<StatRun> Runs { get; } = new();

    /// <summary>The step height choices (indices map to 32/64/128/256).</summary>
    public IReadOnlyList<string> StepHeightOptions { get; } = new[] { "32 (Eighth)", "64 (Quarter)", "128 (Half)", "256 (Full)" };

    [ObservableProperty] private string? _limitWarning;
    [ObservableProperty] private bool _isVisible;
    [ObservableProperty] private bool _isStatsVisible;
    [ObservableProperty] private bool _isStepHeightVisible;
    [ObservableProperty] private int _stepHeightIndex;

    public StatisticsBarViewModel(Editor editor)
    {
        _editor = editor;
        _editor.EditorEventRaised += OnEditorEventRaised;

        UpdateVisibility();
        SyncStepHeight();
        Rebuild();
    }

    public void Cleanup()
    {
        if (_disposed)
            return;
        _disposed = true;
        _editor.EditorEventRaised -= OnEditorEventRaised;
    }

    private void OnEditorEventRaised(IEditorEvent obj)
    {
        // IsPreciseGeometryAllowed depends on the game version and a config flag, so visibility
        // must follow level and version changes too.
        if (obj is Editor.ConfigurationChangedEvent
            or Editor.InitEvent
            or Editor.LevelChangedEvent
            or Editor.GameVersionChangedEvent)
        {
            UpdateVisibility();
        }

        if (obj is Editor.StepHeightChangedEvent
            or Editor.InitEvent
            or Editor.LevelChangedEvent)
        {
            SyncStepHeight();
        }

        if (obj is Editor.StatisticsChangedEvent
            or Editor.InitEvent
            or Editor.LevelChangedEvent
            or Editor.GameVersionChangedEvent
            or Editor.SelectedRoomChangedEvent
            or Editor.ConfigurationChangedEvent)
        {
            Rebuild();
        }
    }

    private void UpdateVisibility()
    {
        IsStatsVisible = _editor.Settings.Get(UiStateSettings.CurrentLayout).ShowStats;
        IsStepHeightVisible = _editor.Level is not null && _editor.IsPreciseGeometryAllowed;
        IsVisible = IsStatsVisible || IsStepHeightVisible;
    }

    private void SyncStepHeight()
    {
        StepHeightIndex = _editor.Settings.Get(GeneralSettings.StepHeight) switch
        {
            32 => 0,
            64 => 1,
            128 => 2,
            256 => 3,
            _ => -1
        };
    }

    partial void OnStepHeightIndexChanged(int value)
    {
        // The 3D panel reads IncrementReference live from the settings, so writing the value is enough (no event needed).
        // A non-standard step height maps to -1 and must not overwrite the setting.
        if (value < 0)
            return;

        int height = value switch
        {
            0 => 32,
            1 => 64,
            2 => 128,
            _ => 256
        };

        // Showing the setting (SyncStepHeight) moves the index too; only a choice of another height is written, so the settings file holds no value that the user did not choose.
        if (height == _editor.Settings.Get(GeneralSettings.StepHeight))
            return;

        _ = _editor.Settings.SetAsync(GeneralSettings.StepHeight, height);
    }

    private void Rebuild()
    {
        Runs.Clear();

        if (_editor.Level is null)
        {
            LimitWarning = null;
            return;
        }

        LevelStatistics summary = _editor.Stats;
        var settings = _editor.Level.Settings;
        ObjectCounts lStats = summary.LevelObjects;
        ObjectCounts rStats = summary.RoomObjects;

        string warning = string.Empty;

        void AddWarning(string message)
            => warning = warning.Length == 0 ? message : warning + "\n" + message;

        int Limit(Limit limit) => TrCatalog.GetLimit(settings.GameVersion, limit);

        // Rooms

        bool roomsExceeded = false;
        if (_editor.Level.VerticallyConnectedRooms.Count > Limit(TombLib.Wad.Catalog.Limit.RoomSafeCount))
        {
            roomsExceeded = true;
            AddWarning("Vertically connected room count is exceeded.");
        }
        else if (_editor.Level.ExistingRooms.Count > Limit(TombLib.Wad.Catalog.Limit.RoomMaxCount))
        {
            roomsExceeded = true;
            AddWarning("Maximum room count is exceeded.");
        }

        Runs.Add(new StatRun("Rooms: ", false));
        Runs.Add(new StatRun(summary.RoomCount + "  ", roomsExceeded));

        // Objects

        Runs.Add(new StatRun("Objects: " + rStats.Moveables + " / ", false));

        bool objectsExceeded = false;
        if (lStats.Moveables > Limit(TombLib.Wad.Catalog.Limit.ItemSafeCount))
        {
            objectsExceeded = true;
            AddWarning("Safe object count is exceeded.");
        }
        else if (lStats.Moveables > Limit(TombLib.Wad.Catalog.Limit.ItemMaxCount))
        {
            objectsExceeded = true;
            AddWarning("Maximum object count is exceeded.");
        }

        Runs.Add(new StatRun(lStats.Moveables + "  ", objectsExceeded));

        // Statics / triggers

        Runs.Add(new StatRun("Statics: " + rStats.Statics + " / " + lStats.Statics + "  ", false));
        Runs.Add(new StatRun("Triggers: " + rStats.Triggers + " / " + lStats.Triggers + "  ", false));

        // Lights (dynamic only - static lights are not real lights)

        Runs.Add(new StatRun("Lights: ", false));

        bool lightsExceeded = rStats.DynamicLights > Limit(TombLib.Wad.Catalog.Limit.RoomLightCount);
        if (lightsExceeded)
            AddWarning("Maximum light count in current room is exceeded.");

        Runs.Add(new StatRun(rStats.DynamicLights.ToString(), lightsExceeded));
        Runs.Add(new StatRun(" / " + lStats.DynamicLights + "  ", false));

        // Misc

        Runs.Add(new StatRun("Cameras: " + rStats.Cameras + " / " + lStats.Cameras + "  ", false));
        Runs.Add(new StatRun("Flybys: " + rStats.Flybys + " / " + lStats.Flybys + "  ", false));

        // Room geometry

        Runs.Add(new StatRun("Room vertices / faces: ", false));

        bool verticesExceeded = summary.RoomVertices > Limit(TombLib.Wad.Catalog.Limit.RoomVertexCount);
        if (verticesExceeded)
            AddWarning("Room vertex count is exceeded.");
        Runs.Add(new StatRun(summary.RoomVertices + " / ", verticesExceeded));

        bool facesExceeded = summary.RoomFaces > Limit(TombLib.Wad.Catalog.Limit.RoomFaceCount);
        if (facesExceeded)
            AddWarning("Room face count is exceeded.");
        Runs.Add(new StatRun(summary.RoomFaces + "  ", facesExceeded));

        // Last level output (only known after a compile)

        Runs.Add(new StatRun("Last level output: ", false));

        if (summary.Compiled is { } compiled)
        {
            bool boxesExceeded = compiled.Boxes >= Limit(TombLib.Wad.Catalog.Limit.BoxLimit);
            if (boxesExceeded)
                AddWarning("Box count is exceeded. Reduce level complexity.");
            Runs.Add(new StatRun(compiled.Boxes + " boxes, ", boxesExceeded));

            bool overlapsExceeded = compiled.Overlaps >= Limit(TombLib.Wad.Catalog.Limit.OverlapLimit) - 2;
            if (overlapsExceeded)
                AddWarning("Overlap count is exceeded. Reduce level complexity.");
            Runs.Add(new StatRun(compiled.Overlaps + " overlaps, ", overlapsExceeded));

            bool texInfosExceeded = compiled.TextureInfos > Limit(TombLib.Wad.Catalog.Limit.TexInfos);
            if (texInfosExceeded)
                AddWarning("TexInfo count is exceeded. Simplify level texturing.");
            Runs.Add(new StatRun(compiled.TextureInfos + " texinfos", texInfosExceeded));
        }
        else
            Runs.Add(new StatRun("compile level", false));

        LimitWarning = warning.Length == 0 ? null : warning;
    }
}
