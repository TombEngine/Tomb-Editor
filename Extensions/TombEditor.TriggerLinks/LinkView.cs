using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;

namespace TombEditor.TriggerLinks;

/// <summary>
/// Shows the links of what is selected, as long as they are turned on.
/// </summary>
/// <remarks>
/// All of it runs on the UI thread except for finding the links. A drag tells of a change with each step. The editor moves the lines along with their objects meanwhile, so the level is read
/// only when it has been quiet for a moment.
/// </remarks>
/// <param name="level">The open level.</param>
/// <param name="follower">Has the copy of the level.</param>
/// <param name="selection">What is selected.</param>
/// <param name="modes">The mode of the 3D view.</param>
/// <param name="colors">The colors of the 3D view.</param>
/// <param name="marks">Shows the lines.</param>
/// <param name="options">The options of the user.</param>
/// <param name="ending">Ends all work, because the program ends.</param>
internal sealed class LinkView(
    IOpenLevel level, LevelFollower follower, ILevelSelection selection, ILevelModes modes, ILevelColors colors, ILevelMarks marks, LinkOptions options, CancellationToken ending)
{
    // The most that the program takes.
    private const int MaxLines = 5000;

    private static readonly TimeSpan s_quietTime = TimeSpan.FromMilliseconds(150);

    private CancellationTokenSource? _update;
    private bool _hasLines;

    /// <summary>Gets a value indicating whether other lines are on their way.</summary>
    public bool IsBusy => _update is not null;

    /// <summary>
    /// Begins to follow the user.
    /// </summary>
    /// <returns>A task that ends when the first links are shown.</returns>
    public async Task StartAsync()
    {
        level.Opened += _ =>
        {
            follower.Forget();

            return ShowAsync();
        };

        level.Changed += _ => ShowAsync(s_quietTime);
        selection.Changed += _ => ShowAsync();
        modes.Changed += _ => ShowAsync();
        colors.Changed += _ => FollowColorAsync();
        options.Follow(FollowColorAsync);

        await FollowColorAsync();
    }

    private async Task FollowColorAsync()
    {
        await options.FollowSchemeAsync(colors.Current.Trigger);
        await ShowAsync();
    }

    private async Task ShowAsync(TimeSpan wait = default)
    {
        // Whatever is still on its way is outdated.
        _update?.Cancel();

        if (!options.IsOn)
        {
            follower.Forget();
            Clear();

            return;
        }

        LinkSettings settings = options.Read(colors.Current.Trigger);

        if (!IsShownIn(modes.Current.Kind, settings) || SelectedPart.Read(selection) is not { } selected)
        {
            Clear();

            return;
        }

        using var update = CancellationTokenSource.CreateLinkedTokenSource(ending);
        _update = update;

        try
        {
            await ShowAsync(selected, settings, wait, update.Token);
        }
        finally
        {
            if (_update == update)
                _update = null;
        }
    }

    private async Task ShowAsync(SelectedPart selected, LinkSettings settings, TimeSpan wait, CancellationToken cancellationToken)
    {
        // Without an exception, because each step of a drag cancels the one before.
        if (wait > TimeSpan.Zero)
            await Task.Delay(wait, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);

        if (cancellationToken.IsCancellationRequested)
            return;

        IReadOnlyList<LevelLine> lines = await FindLinesAsync(selected, settings, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        if (lines.Count == 0)
            Clear();
        else
            marks.ShowLines(lines);

        _hasLines = lines.Count > 0;
    }

    private static bool IsShownIn(LevelModeKind mode, LinkSettings settings)
        => mode == LevelModeKind.Geometry || (settings.InAllModes && mode != LevelModeKind.Map);

    private void Clear()
    {
        if (_hasLines)
            marks.Clear();

        _hasLines = false;
    }

    private async Task<IReadOnlyList<LevelLine>> FindLinesAsync(SelectedPart selected, LinkSettings settings, CancellationToken cancellationToken)
    {
        if (await follower.GetAsync(cancellationToken) is not { } copy)
            return [];

        IReadOnlyList<TriggerLink> links = await Task.Run(() => selected.FindLinks(copy, settings), cancellationToken);
        var line = new LevelLine(selected.Room) { Color = settings.Color, Views = LevelMarkViews.View3D, Style = new LevelLineStyle() };
        LevelLineStyle style = new() { HasArrow = settings.HasArrow };
        List<LevelLine> lines = [.. links.Select(link => line with { FromObject = link.From, ToObject = link.To, Style = style })];

        // The lines belong to the selected room, so they are there also when the view does not show the room of the trigger.
        foreach ((RoomId room, SectorArea area) in links.Select(link => copy.Objects[link.From]).Where(static source => source.Kind == LevelObjectKind.Trigger).Select(static trigger => (trigger.Room, trigger.Area ?? default)).Distinct())
        {
            if (await follower.GetSectorsAsync(room, cancellationToken) is not { } sectors)
                continue;

            Vector3 offset = copy.Rooms.GetValueOrDefault(room) - copy.Rooms.GetValueOrDefault(selected.Room);

            lines.AddRange(AreaOutline.Create(sectors, area).Select(side => line with { From = side.From + offset, To = side.To + offset }));
        }

        return lines.Count > MaxLines ? lines[..MaxLines] : lines;
    }
}
